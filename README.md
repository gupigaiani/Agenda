# Elo · Agenda de contatos

Agenda pessoal desenvolvida como desafio técnico com **ASP.NET Core 10, Vue 3, TypeScript, PrimeVue, Entity Framework Core, PostgreSQL e RabbitMQ**.

Permite criar uma conta, entrar, cadastrar, buscar, ordenar, paginar, editar e excluir contatos. Cada usuário tem sua própria agenda. O histórico de alterações é processado de forma assíncrona e pode ser consultado na interface.

## Executar com Docker

Pré-requisitos: Docker com containers Linux e Docker Compose v2. Não é necessário instalar .NET, Node ou PostgreSQL para executar a aplicação dessa forma.

Na raiz do projeto:

```powershell
Copy-Item .env.example .env
docker compose up -d --build
```

No Linux/macOS, substitua o primeiro comando por `cp .env.example .env`.

| Serviço | Endereço |
| --- | --- |
| Aplicação | http://localhost:8080 |
| Swagger | http://localhost:8080/swagger/index.html |
| Saúde da API/banco | http://localhost:8080/health |
| RabbitMQ Management | http://localhost:15673 |
| PostgreSQL | localhost:5433, banco e usuário `agenda` |
| RabbitMQ AMQP | localhost:5673 |

No primeiro acesso, clique em **Criar conta**. A senha deve ter pelo menos 8 caracteres, com letra maiúscula, minúscula, número e símbolo. Não há uma conta compartilhada ou senha de usuário predefinida.

As senhas **locais de demonstração** do PostgreSQL e do RabbitMQ estão em `.env.example`. O login do RabbitMQ é `agenda`; use o valor de `RABBITMQ_PASSWORD` do seu `.env`. O `.env` é ignorado pelo Git. A porta da aplicação pode ser alterada por `APP_PORT`.

O serviço `migrate` aplica as migrations antes da API e do worker. Ele terminar com código **0** é o comportamento esperado. O primeiro build pode demorar pelo download das imagens e dependências.

```powershell
docker compose ps -a
docker compose logs --tail=100 api worker
docker compose down
```

`down` preserva os volumes. `docker compose down -v` remove **todos os dados locais deste projeto**, incluindo usuários, contatos, filas e chaves de sessão.

## Funcionalidades e regras de negócio

- Nome obrigatório, com 2 a 100 caracteres após remover espaços das extremidades.
- E-mail obrigatório, válido e com até 254 caracteres; armazenado sem espaços nas extremidades e em minúsculas.
- E-mail do contato único **por usuário**, também protegido por índice único no PostgreSQL. O mesmo e-mail pode existir em agendas de usuários diferentes.
- Telefone brasileiro obrigatório, com DDD válido, sem `+55`: fixo com 10 dígitos e prefixo de 2 a 5, ou celular com 11 dígitos iniciado em 9 após o DDD.
- Máscara opcional na entrada; somente dígitos são armazenados. Telefones podem se repetir.
- Datas em UTC, apresentadas no fuso do navegador.
- Exclusão definitiva, com confirmação na interface.
- Busca por nome, e-mail ou telefone, sem diferenciar maiúsculas e minúsculas; telefone pode ser buscado com máscara.
- Paginação no servidor, de 1 a 100 itens por página; ordenação por nome, e-mail ou criação, com desempate por identificador.
- Histórico assíncrono de criação, atualização e exclusão. Não armazena cópias de nome, e-mail ou telefone.

O histórico pode levar alguns segundos para aparecer. O painel oferece **Atualizar histórico**. O endpoint continua disponível para o proprietário após a exclusão; para outro usuário ou um identificador sem eventos, retorna uma lista vazia.

## Arquitetura

```text
agenda/
├── backend/
│   ├── src/
│   │   ├── Agenda.Api/              # Controllers, autenticação, CSRF, erros e Swagger
│   │   ├── Agenda.Application/      # Commands, queries, handlers, interfaces e validações
│   │   ├── Agenda.Domain/           # Contato e contratos de eventos
│   │   ├── Agenda.Infrastructure/   # EF Core, Identity, repositório, migrations e mensageria
│   │   └── Agenda.Worker/           # Publicador da outbox e consumidor de histórico
│   └── tests/
│       ├── Agenda.UnitTests/
│       └── Agenda.IntegrationTests/
├── frontend/
│   └── src/
│       ├── components/             # Formulário, tabela, confirmação e histórico
│       ├── composables/            # Consulta, debounce, cancelamento e paginação
│       ├── services/               # Cliente HTTP e contratos da API
│       ├── types/
│       ├── utils/
│       ├── views/                  # Autenticação e agenda
│       └── test/
├── scripts/smoke.ps1
├── .github/workflows/ci.yml
├── compose.yaml
└── README.md
```

**CQRS:** comandos de criação, edição e exclusão têm handlers separados das queries de busca, consulta individual e histórico. A separação é lógica; leitura e escrita usam o mesmo banco e EF Core. Os contratos de handlers são implementados diretamente, sem dependência de um mediador. Controllers cuidam de HTTP; handlers coordenam os casos de uso; o repositório específico de contatos cuida da persistência. Services como `ICurrentUser` e `AuditConsumer` têm responsabilidades próprias, sem duplicar a coordenação dos handlers.

**Dependências:** Domain não depende das outras camadas; Application depende de Domain; Infrastructure implementa os contratos de Application. API e Worker são os pontos de composição da injeção de dependência.

**Bibliotecas acessórias:** FluentValidation para validação, ASP.NET Core Identity para usuários, RabbitMQ.Client para mensageria, Swashbuckle para Swagger, xUnit e NSubstitute para testes unitários, Testcontainers e WebApplicationFactory para integração. DTOs pequenos usam mapeamento manual. Não foi necessário adicionar Dapper ou AutoMapper.

**Frontend:** componentes com propriedades e eventos tipados, formulário compartilhado entre criação e edição, tratamento de erros por campo, carregamento, lista vazia, busca sem resultados, confirmação e mensagens de sucesso. Busca com debounce de 300 ms e cancelamento de consultas anteriores. Telas carregadas sob demanda, layout responsivo, labels e ações acessíveis por teclado. O estado da sessão controla as duas telas, sem necessidade de roteamento adicional.

## Mensageria e consistência

```mermaid
sequenceDiagram
    participant UI as Vue
    participant API as API / Handler
    participant DB as PostgreSQL
    participant Pub as Worker / Outbox
    participant MQ as RabbitMQ
    participant Audit as Worker / Consumidor
    UI->>API: Criar, editar ou excluir contato
    API->>DB: Contato + evento na outbox, mesma transação
    API-->>UI: Resposta HTTP
    Pub->>DB: Buscar eventos pendentes com SKIP LOCKED
    Pub->>MQ: Publicar mensagem persistente
    MQ-->>Pub: Publisher confirm
    Pub->>DB: Marcar evento como publicado
    MQ->>Audit: Entregar evento
    Audit->>DB: Registrar histórico com ON CONFLICT DO NOTHING
    Audit-->>MQ: Acknowledge após persistir
```

- **Outbox transacional:** a alteração e seu evento são persistidos pelo mesmo `SaveChanges`, sem janela entre salvar e registrar a intenção de publicar.
- **Entrega pelo menos uma vez:** eventos podem ser reenviados se houver falha após a confirmação do broker e antes de confirmar a transação da outbox.
- **Consumidor idempotente:** `EventId` é a chave primária do histórico. `ON CONFLICT DO NOTHING` evita duplicidade inclusive com entregas concorrentes.
- Exchange e filas duráveis, mensagens persistentes, confirmação do publicador e acknowledgment manual no consumidor.
- Falhas transitórias são tentadas novamente. JSON/eventos inválidos seguem para `agenda.audit.dead` pelo dead-letter exchange.
- O histórico é ordenado pelo instante da alteração. Não se depende da ordem de entrega entre múltiplos workers.
- Neste desafio, histórico, outbox e contatos usam o mesmo PostgreSQL, mantendo a execução simples. Isso não é event sourcing.

## Autenticação e segurança

ASP.NET Core Identity gerencia senhas e bloqueio temporário após 5 falhas de login. O login gera cookie `HttpOnly`, `SameSite=Strict`, com expiração deslizante de 2 horas. O servidor obtém o usuário da sessão; a API não aceita um `ownerId` enviado pelo cliente.

Operações de escrita exigem token CSRF no header `X-CSRF-TOKEN`, obtido em `GET /api/auth/csrf`. O frontend renova esse token antes de cada mutação, inclusive cadastro, login e logout. Nenhum token de sessão é armazenado em `localStorage`. Há limite padrão de 20 requisições de autenticação por minuto por IP e erros inesperados não expõem detalhes internos ao cliente.

O Nginx entrega frontend e API na mesma origem. O Compose é um ambiente **local de demonstração**: a API usa `Development` para permitir cookies em HTTP e disponibilizar Swagger. Banco, broker e frontend são publicados somente em `127.0.0.1`; a API não é exposta diretamente no host.

Em publicação real, configure HTTPS, ambiente `Production`, segredos próprios e `ReverseProxy:Address` com o IP do proxy confiável, para tratar os headers encaminhados. Em Production os cookies exigem HTTPS e o Swagger fica desativado, salvo configuração explícita `Swagger:Enabled=true`. As chaves de Data Protection são persistidas em volume no Compose; a proteção e o armazenamento dessas chaves devem ser configurados conforme a infraestrutura de produção.

Recuperação de senha, confirmação de e-mail, MFA, gestão de sessões/dispositivos e limpeza automática de outbox/histórico não fazem parte do escopo desta entrega. A retenção dos registros e uma política operacional de dead-letter seriam necessárias em uso prolongado.

## API e Swagger

No Swagger, execute primeiro `POST /api/auth/register` ou `POST /api/auth/login`. O navegador mantém o cookie, e o interceptor do Swagger obtém e envia o token CSRF nas operações de escrita.

| Método | Endpoint | Função |
| --- | --- | --- |
| GET | `/api/auth/csrf` | Obter token CSRF da sessão atual |
| POST | `/api/auth/register` | Criar conta e iniciar sessão |
| POST | `/api/auth/login` | Iniciar sessão |
| GET | `/api/auth/me` | Consultar usuário autenticado |
| POST | `/api/auth/logout` | Encerrar sessão |
| GET | `/api/contacts` | Buscar e paginar |
| GET | `/api/contacts/{id}` | Consultar contato |
| POST | `/api/contacts` | Criar contato |
| PUT | `/api/contacts/{id}` | Atualizar contato |
| DELETE | `/api/contacts/{id}` | Excluir contato |
| GET | `/api/contacts/{id}/history` | Consultar histórico |

Exemplo de contato:

```json
{
  "name": "Ana Silva",
  "email": "ana@example.com",
  "phone": "(11) 99999-1234"
}
```

Exemplo de consulta: `/api/contacts?search=ana&page=1&pageSize=10&sort=name&descending=false`.

Respostas principais: `201` criação com `Location`, `200` consulta/edição, `204` exclusão/logout, `400` validação/CSRF, `401` sem sessão, `404` contato inexistente ou pertencente a outro usuário, `409` e-mail duplicado, `429` limite de autenticação. Erros seguem `ProblemDetails`; validações incluem `errors` por campo.

## Desenvolvimento fora dos containers

Pré-requisitos: SDK .NET 10, Node **24.15 ou superior**, npm e Docker em execução para PostgreSQL, RabbitMQ e testes de integração.

Inicie somente as dependências:

```powershell
Copy-Item .env.example .env
docker compose up -d postgres rabbitmq
cd backend
dotnet tool restore
$env:ConnectionStrings__Database = 'Host=localhost;Port=5433;Database=agenda;Username=agenda;Password=agenda-local-db-2026'
dotnet ef database update --project src/Agenda.Infrastructure --startup-project src/Agenda.Api
dotnet run --project src/Agenda.Api --launch-profile http
```

Use a senha do **seu `.env`** se tiver alterado o valor de demonstração. Em outro terminal, com diretório `backend`:

```powershell
$env:ConnectionStrings__Database = 'Host=localhost;Port=5433;Database=agenda;Username=agenda;Password=agenda-local-db-2026'
$env:RabbitMQ__Host = 'localhost'
$env:RabbitMQ__Port = '5673'
$env:RabbitMQ__Username = 'agenda'
$env:RabbitMQ__Password = 'agenda-local-mq-2026'
dotnet run --project src/Agenda.Worker
```

Em um terceiro terminal:

```powershell
cd frontend
npm ci
npm run dev
```

Abra http://localhost:5173. O Vite encaminha `/api` para http://localhost:5080. O Swagger local da API fica em http://localhost:5080/swagger/index.html. Ao alternar entre execução local e Compose, evite deixar dois workers processando os mesmos dados durante a depuração.

## Testes e cobertura

Os resultados executados, percentuais de cobertura e limites da verificação estão em [docs/VALIDACAO.md](docs/VALIDACAO.md).

```powershell
cd backend
dotnet test --collect:"XPlat Code Coverage" --settings coverage.runsettings --results-directory TestResults
```

São **28 testes unitários e 10 testes de integração**. A integração sobe PostgreSQL e RabbitMQ isolados com Testcontainers e aplica as migrations reais; exige Docker em execução e não usa o banco da aplicação. Verifica CRUD, normalização, validação, unicidade, transação da outbox, autenticação, CSRF, isolamento de usuários, busca, paginação, ordenação, consumo pelo broker e idempotência. Os relatórios Cobertura são gerados em `backend/TestResults`. Migrations geradas são excluídas da medição.

```powershell
cd frontend
npm run test:coverage
npm run build
```

São **43 testes de frontend**, incluindo componentes, coordenação da tela de contatos, sessão, tratamento de erros HTTP e CSRF, cancelamento de consultas e debounce. O HTML da cobertura fica em `frontend/coverage/index.html`. A configuração exige pelo menos 80% de linhas e statements, 75% de branches e 70% de funções, excluindo bootstrap, tipos e arquivos de teste.

As dependências de desenvolvimento `glob` e `minimatch` possuem overrides para versões corrigidas; o lockfile registra a resolução usada. Os testes e a compilação validam essa combinação.

Com a aplicação completa em execução, o teste HTTP de ponta a ponta também pode ser executado na raiz:

```powershell
./scripts/smoke.ps1
```

Ele cria uma conta sintética, testa cadastro, sessão, CRUD, busca e os três eventos do histórico, e remove o contato criado. A conta de teste permanece no banco. É um smoke test HTTP, complementar aos testes de componentes, e não um teste visual de navegador.

Para validar a inicialização do JavaScript efetivamente servido pelo Swagger, incluindo o parser do interceptor e o envio de CSRF, execute `node --test scripts/swagger.test.mjs` na raiz, com o Compose em execução. Esse teste também faz parte do CI.

O GitHub Actions contém jobs de backend, frontend e build das imagens Docker, incluindo o smoke HTTP com a aplicação completa. O frontend também verifica a formatação com Prettier. Os relatórios de cobertura são publicados como artefatos do workflow quando ele é executado no GitHub.

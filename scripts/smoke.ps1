param([string]$BaseUrl = 'http://localhost:8080')
$ErrorActionPreference = 'Stop'
$session = New-Object Microsoft.PowerShell.Commands.WebRequestSession

function Send-Agenda([string]$Method, [string]$Path, $Body = $null) {
    $parameters = @{ Uri = "$BaseUrl$Path"; Method = $Method; WebSession = $session }
    if ($Method -ne 'GET') {
        $csrf = Invoke-RestMethod "$BaseUrl/api/auth/csrf" -WebSession $session
        $parameters.Headers = @{ 'X-CSRF-TOKEN' = $csrf.token }
    }
    if ($null -ne $Body) {
        $parameters.ContentType = 'application/json; charset=utf-8'
        $parameters.Body = [System.Text.Encoding]::UTF8.GetBytes(($Body | ConvertTo-Json))
    }
    Invoke-RestMethod @parameters
}

$email = "smoke-$([Guid]::NewGuid().ToString('N'))@example.com"
$null = Send-Agenda POST /api/auth/register @{ email = $email; password = 'Smoke-Test-123!' }
$contact = Send-Agenda POST /api/contacts @{ name = 'Contato de teste'; email = 'contato@example.com'; phone = '(11) 99999-1234' }
if ($contact.phone -ne '11999991234') { throw 'Falha na normalização do telefone.' }
$id = $contact.id
$updated = Send-Agenda PUT "/api/contacts/$id" @{ name = 'Contato atualizado'; email = 'contato@example.com'; phone = '(21) 3333-4444' }
if ($updated.name -ne 'Contato atualizado') { throw 'Falha na atualização.' }
$page = Send-Agenda GET '/api/contacts?search=atualizado'
if ($page.total -ne 1) { throw 'Falha na busca.' }
$null = Send-Agenda DELETE "/api/contacts/$id"
$deadline = (Get-Date).AddSeconds(45)
do {
    $history = Send-Agenda GET "/api/contacts/$id/history"
    if ($history.Count -eq 3) { break }
    Start-Sleep -Milliseconds 500
} while ((Get-Date) -lt $deadline)
if ($history.Count -ne 3) { throw 'O histórico não recebeu os três eventos. Verifique o worker e o RabbitMQ.' }
$page = Send-Agenda GET /api/contacts
if ($page.total -ne 0) { throw 'O contato não foi excluído.' }
$null = Send-Agenda POST /api/auth/logout
Write-Output 'OK: cadastro, sessão, CSRF, CRUD, busca e histórico via RabbitMQ.'
Write-Output "Conta sintética criada para este teste: $email"

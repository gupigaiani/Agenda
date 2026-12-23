import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import ContactsView from '../views/ContactsView.vue'
import ContactForm from '../components/ContactForm.vue'
import ContactTable from '../components/ContactTable.vue'
import DeleteContactDialog from '../components/DeleteContactDialog.vue'
import ContactHistory from '../components/ContactHistory.vue'
import { authApi, contactsApi } from '../services/api'
import { contact, globalOptions } from './helpers'
vi.mock('../services/api', () => ({
  contactsApi: { search: vi.fn(), remove: vi.fn(), history: vi.fn() },
  authApi: { logout: vi.fn() },
}))
beforeEach(() => {
  vi.clearAllMocks()
  vi.mocked(contactsApi.search).mockResolvedValue({
    items: [contact],
    total: 1,
    pageNumber: 1,
    pageSize: 10,
  })
  vi.mocked(contactsApi.remove).mockResolvedValue(undefined)
  vi.mocked(authApi.logout).mockResolvedValue(undefined)
  vi.mocked(contactsApi.history).mockResolvedValue([])
})
async function create() {
  const wrapper = mount(ContactsView, {
    props: { user: { email: 'owner@example.com' } },
    global: globalOptions,
  })
  await flushPromises()
  return wrapper
}
describe('tela de contatos', () => {
  it('carrega a agenda e abre o formulário para criar e editar', async () => {
    const wrapper = await create()
    expect(wrapper.text()).toContain('Ana Silva')
    expect(wrapper.text()).toContain('owner@example.com')
    await wrapper.get('button[aria-label="Novo contato"]').trigger('click')
    expect(wrapper.findComponent(ContactForm).props('visible')).toBe(true)
    expect(wrapper.findComponent(ContactForm).props('contact')).toBeNull()
    await wrapper.get('[aria-label="Editar Ana Silva"]').trigger('click')
    expect(wrapper.findComponent(ContactForm).props('contact')).toEqual(contact)
    wrapper.findComponent(ContactForm).vm.$emit('saved')
    await flushPromises()
    expect(contactsApi.search).toHaveBeenCalledTimes(2)
  })
  it('só exclui após a confirmação e recarrega os resultados', async () => {
    const wrapper = await create()
    await wrapper.get('[aria-label="Excluir Ana Silva"]').trigger('click')
    expect(contactsApi.remove).not.toHaveBeenCalled()
    wrapper.findComponent(DeleteContactDialog).vm.$emit('confirm')
    await flushPromises()
    expect(contactsApi.remove).toHaveBeenCalledWith(contact.id)
    expect(wrapper.findComponent(DeleteContactDialog).props('contact')).toBeNull()
    expect(contactsApi.search).toHaveBeenCalledTimes(2)
  })
  it('mantém a confirmação aberta quando a exclusão falha', async () => {
    vi.mocked(contactsApi.remove).mockRejectedValueOnce(new Error('Falha ao excluir.'))
    const wrapper = await create()
    await wrapper.get('[aria-label="Excluir Ana Silva"]').trigger('click')
    wrapper.findComponent(DeleteContactDialog).vm.$emit('confirm')
    await flushPromises()
    expect(wrapper.findComponent(DeleteContactDialog).props('error')).toBe('Falha ao excluir.')
    wrapper.findComponent(DeleteContactDialog).vm.$emit('cancel')
    await flushPromises()
    expect(wrapper.findComponent(DeleteContactDialog).props('contact')).toBeNull()
  })
  it('abre e fecha o histórico do contato selecionado', async () => {
    const wrapper = await create()
    await wrapper.get('[aria-label="Histórico de Ana Silva"]').trigger('click')
    await flushPromises()
    expect(wrapper.findComponent(ContactHistory).props('contact')).toEqual(contact)
    wrapper.findComponent(ContactHistory).vm.$emit('close')
    await flushPromises()
    expect(wrapper.findComponent(ContactHistory).props('contact')).toBeNull()
  })
  it('envia paginação e ordenação para o servidor', async () => {
    const wrapper = await create()
    wrapper.findComponent(ContactTable).vm.$emit('pageChange', { rows: 20, page: 1 })
    await flushPromises()
    let params = vi.mocked(contactsApi.search).mock.calls.at(-1)![0]
    expect(params.get('page')).toBe('2')
    expect(params.get('pageSize')).toBe('20')
    wrapper
      .findComponent(ContactTable)
      .vm.$emit('sortChange', { sortField: 'email', sortOrder: -1 })
    await flushPromises()
    params = vi.mocked(contactsApi.search).mock.calls.at(-1)![0]
    expect(params.get('sort')).toBe('email')
    expect(params.get('descending')).toBe('true')
    expect(params.get('page')).toBe('1')
  })
  it('permite tentar novamente após falha na consulta', async () => {
    vi.mocked(contactsApi.search).mockRejectedValueOnce(new Error('Servidor indisponível.'))
    const wrapper = await create()
    expect(wrapper.text()).toContain('Servidor indisponível.')
    await wrapper.get('button[aria-label="Tentar novamente"]').trigger('click')
    await flushPromises()
    expect(wrapper.text()).toContain('Ana Silva')
  })
  it('encerra a sessão e só avisa a aplicação após sucesso', async () => {
    const wrapper = await create()
    vi.mocked(authApi.logout).mockRejectedValueOnce(new Error('Falha de rede.'))
    await wrapper.get('button[aria-label="Sair"]').trigger('click')
    await flushPromises()
    expect(wrapper.emitted('logout')).toBeUndefined()
    await wrapper.get('button[aria-label="Sair"]').trigger('click')
    await flushPromises()
    expect(wrapper.emitted('logout')).toHaveLength(1)
  })
})

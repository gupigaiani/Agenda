import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import ContactForm from '../components/ContactForm.vue'
import { ApiError, contactsApi } from '../services/api'
import { contact, globalOptions } from './helpers'
vi.mock('../services/api', async (importOriginal) => ({
  ...(await importOriginal<typeof import('../services/api')>()),
  contactsApi: { create: vi.fn(), update: vi.fn() },
}))
beforeEach(() => vi.clearAllMocks())
async function form(edit = false) {
  const wrapper = mount(ContactForm, {
    props: { visible: false, contact: edit ? contact : null },
    global: globalOptions,
    attachTo: document.body,
  })
  await wrapper.setProps({ visible: true })
  await flushPromises()
  return wrapper
}
describe('formulário de contato', () => {
  it('mostra validações sem enviar dados inválidos', async () => {
    const wrapper = await form()
    await wrapper.get('form').trigger('submit')
    expect(wrapper.text()).toContain('Informe um nome')
    expect(wrapper.text()).toContain('Informe um e-mail válido')
    expect(contactsApi.create).not.toHaveBeenCalled()
  })
  it('cria contato e avisa a tela para atualizar', async () => {
    vi.mocked(contactsApi.create).mockResolvedValue(contact)
    const wrapper = await form()
    await wrapper.get('#contact-name').setValue(' Ana Silva ')
    await wrapper.get('#contact-email').setValue('ana@example.com')
    await wrapper.get('#contact-phone').setValue('11999991234')
    await wrapper.get('#contact-phone').trigger('blur')
    await wrapper.get('form').trigger('submit')
    await flushPromises()
    expect(contactsApi.create).toHaveBeenCalledWith({
      name: 'Ana Silva',
      email: 'ana@example.com',
      phone: '(11) 99999-1234',
    })
    expect(wrapper.emitted('saved')).toHaveLength(1)
    expect(wrapper.emitted('update:visible')).toContainEqual([false])
  })
  it('preenche os dados e atualiza o contato existente', async () => {
    vi.mocked(contactsApi.update).mockResolvedValue(contact)
    const wrapper = await form(true)
    expect((wrapper.get('#contact-name').element as HTMLInputElement).value).toBe('Ana Silva')
    await wrapper.get('#contact-name').setValue('Ana Souza')
    await wrapper.get('form').trigger('submit')
    await flushPromises()
    expect(contactsApi.update).toHaveBeenCalledWith(
      contact.id,
      expect.objectContaining({ name: 'Ana Souza' }),
    )
    expect(contactsApi.create).not.toHaveBeenCalled()
  })
  it('mostra conflito de e-mail e preserva os dados', async () => {
    vi.mocked(contactsApi.update).mockRejectedValue(
      new ApiError(409, 'Já existe um contato com este e-mail.'),
    )
    const wrapper = await form(true)
    await wrapper.get('form').trigger('submit')
    await flushPromises()
    expect(wrapper.get('#email-error').text()).toContain('Já existe')
    expect(wrapper.emitted('saved')).toBeUndefined()
    expect((wrapper.get('#contact-name').element as HTMLInputElement).value).toBe('Ana Silva')
  })
  it('mostra os erros por campo retornados pelo servidor', async () => {
    vi.mocked(contactsApi.update).mockRejectedValue(
      new ApiError(400, 'Verifique os dados.', { phone: 'Telefone inválido.' }),
    )
    const wrapper = await form(true)
    await wrapper.get('form').trigger('submit')
    await flushPromises()
    expect(wrapper.get('#phone-error').text()).toBe('Telefone inválido.')
  })
  it('bloqueia envio duplicado durante a requisição', async () => {
    let resolve!: (value: typeof contact) => void
    vi.mocked(contactsApi.update).mockReturnValue(
      new Promise((done) => {
        resolve = done
      }),
    )
    const wrapper = await form(true)
    await wrapper.get('form').trigger('submit')
    await wrapper.get('form').trigger('submit')
    expect(contactsApi.update).toHaveBeenCalledTimes(1)
    resolve(contact)
    await flushPromises()
  })
})

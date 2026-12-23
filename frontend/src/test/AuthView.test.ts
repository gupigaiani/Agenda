import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import AuthView from '../views/AuthView.vue'
import { ApiError, authApi } from '../services/api'
import { globalOptions } from './helpers'
vi.mock('../services/api', async (importOriginal) => ({
  ...(await importOriginal<typeof import('../services/api')>()),
  authApi: { login: vi.fn(), register: vi.fn() },
}))
beforeEach(() => vi.clearAllMocks())
const create = () => mount(AuthView, { global: globalOptions })
describe('autenticação', () => {
  it('valida campos antes de chamar a API', async () => {
    const wrapper = create()
    await wrapper.get('form').trigger('submit')
    expect(wrapper.text()).toContain('Informe um e-mail válido')
    expect(authApi.login).not.toHaveBeenCalled()
  })
  it('faz login e emite o usuário autenticado', async () => {
    const user = { email: 'ana@example.com' }
    vi.mocked(authApi.login).mockResolvedValue(user)
    const wrapper = create()
    await wrapper.get('#auth-email').setValue(user.email)
    await wrapper.get('#auth-password').setValue('Strong123!')
    await wrapper.get('form').trigger('submit')
    await flushPromises()
    expect(wrapper.emitted('authenticated')).toEqual([[user]])
  })
  it('alterna para cadastro e mostra as regras de senha', async () => {
    vi.mocked(authApi.register).mockResolvedValue({ email: 'ana@example.com' })
    const wrapper = create()
    await wrapper.get('.auth-switch button').trigger('click')
    expect(wrapper.text()).toContain('Crie sua conta')
    expect(wrapper.text()).toContain('maiúscula, minúscula, número e símbolo')
    await wrapper.get('#auth-email').setValue('ana@example.com')
    await wrapper.get('#auth-password').setValue('Strong123!')
    await wrapper.get('form').trigger('submit')
    await flushPromises()
    expect(authApi.register).toHaveBeenCalledWith('ana@example.com', 'Strong123!')
    expect(authApi.login).not.toHaveBeenCalled()
  })
  it('mostra mensagem e erro de senha sem autenticar', async () => {
    vi.mocked(authApi.login).mockRejectedValue(
      new ApiError(401, 'Credenciais inválidas.', { password: 'Verifique a senha.' }),
    )
    const wrapper = create()
    await wrapper.get('#auth-email').setValue('ana@example.com')
    await wrapper.get('#auth-password').setValue('Strong123!')
    await wrapper.get('form').trigger('submit')
    await flushPromises()
    expect(wrapper.text()).toContain('Credenciais inválidas.')
    expect(wrapper.get('#auth-password-error').text()).toBe('Verifique a senha.')
    expect(wrapper.emitted('authenticated')).toBeUndefined()
  })
})

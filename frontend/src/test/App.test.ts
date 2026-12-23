import { describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import App from '../App.vue'
import { ApiError, authApi } from '../services/api'
import { globalOptions } from './helpers'
vi.mock('../services/api', async (importOriginal) => ({
  ...(await importOriginal<typeof import('../services/api')>()),
  authApi: { me: vi.fn() },
}))
vi.mock('../views/AuthView.vue', () => ({
  __esModule: true,
  default: { name: 'AuthView', emits: ['authenticated'], template: '<div>Página de login</div>' },
}))
vi.mock('../views/ContactsView.vue', () => ({
  __esModule: true,
  default: {
    name: 'ContactsView',
    props: ['user'],
    emits: ['logout'],
    template: '<div>Minha agenda {{ user.email }}</div>',
  },
}))
describe('inicialização e sessão', () => {
  it('mostra login para visitante e alterna após autenticação', async () => {
    vi.mocked(authApi.me).mockRejectedValue(new ApiError(401, 'Unauthorized'))
    const wrapper = mount(App, { global: globalOptions })
    await flushPromises()
    await flushPromises()
    expect(wrapper.text()).toContain('Página de login')
    wrapper
      .findComponent({ name: 'AuthView' })
      .vm.$emit('authenticated', { email: 'ana@example.com' })
    await flushPromises()
    await flushPromises()
    expect(wrapper.text()).toContain('Minha agenda ana@example.com')
    wrapper.findComponent({ name: 'ContactsView' }).vm.$emit('logout')
    await flushPromises()
    expect(wrapper.text()).toContain('Página de login')
  })
  it('restaura a sessão e volta ao login quando ela expira', async () => {
    vi.mocked(authApi.me).mockResolvedValue({ email: 'ana@example.com' })
    const wrapper = mount(App, { global: globalOptions })
    await flushPromises()
    await flushPromises()
    expect(wrapper.text()).toContain('Minha agenda')
    window.dispatchEvent(new Event('session-expired'))
    await flushPromises()
    expect(wrapper.text()).toContain('Página de login')
  })
  it('mostra erro de conexão e permite tentar novamente', async () => {
    vi.mocked(authApi.me)
      .mockRejectedValueOnce(new Error('Sem conexão.'))
      .mockResolvedValueOnce({ email: 'ana@example.com' })
    const wrapper = mount(App, { global: globalOptions })
    await flushPromises()
    expect(wrapper.text()).toContain('Sem conexão.')
    await wrapper.get('button[aria-label="Tentar novamente"]').trigger('click')
    await flushPromises()
    await flushPromises()
    expect(wrapper.text()).toContain('Minha agenda')
  })
})

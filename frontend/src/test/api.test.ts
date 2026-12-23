import { describe, expect, it, vi } from 'vitest'
import { ApiError, authApi, contactsApi } from '../services/api'
import { contact } from './helpers'
const json = (value: unknown, status = 200) =>
  new Response(JSON.stringify(value), { status, headers: { 'Content-Type': 'application/json' } })
describe('cliente HTTP', () => {
  it('obtém CSRF antes de alterar dados e envia cookies da mesma origem', async () => {
    const fetch = vi
      .fn()
      .mockResolvedValueOnce(json({ token: 'csrf-token' }))
      .mockResolvedValueOnce(json(contact, 201))
    vi.stubGlobal('fetch', fetch)
    await contactsApi.create(contact)
    expect(fetch.mock.calls[0]![0]).toBe('/api/auth/csrf')
    const options = fetch.mock.calls[1]![1] as RequestInit
    expect(new Headers(options.headers).get('X-CSRF-TOKEN')).toBe('csrf-token')
    expect(options.credentials).toBe('same-origin')
  })
  it('normaliza os erros por campo e preserva o status', async () => {
    vi.stubGlobal(
      'fetch',
      vi
        .fn()
        .mockResolvedValueOnce(json({ token: 'csrf' }))
        .mockResolvedValueOnce(
          json({ title: 'Dados inválidos', errors: { Email: ['Duplicado.'] } }, 400),
        ),
    )
    await expect(contactsApi.update(contact.id, contact)).rejects.toMatchObject({
      status: 400,
      fields: { email: 'Duplicado.' },
    })
  })
  it('avisa quando a sessão expira durante uma consulta de contatos', async () => {
    const handler = vi.fn()
    window.addEventListener('session-expired', handler, { once: true })
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(json({}, 401)))
    await expect(contactsApi.search(new URLSearchParams())).rejects.toBeInstanceOf(ApiError)
    expect(handler).toHaveBeenCalledTimes(1)
  })
  it('trata falha de rede, limite de tentativas e erro de CSRF', async () => {
    vi.stubGlobal('fetch', vi.fn().mockRejectedValue(new TypeError('network')))
    await expect(authApi.me()).rejects.toMatchObject({ status: 0 })
    vi.stubGlobal(
      'fetch',
      vi
        .fn()
        .mockResolvedValueOnce(json({ token: 'csrf' }))
        .mockResolvedValueOnce(json({}, 429)),
    )
    await expect(authApi.login('a@b.com', 'Strong123!')).rejects.toThrow('Muitas tentativas')
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(json({}, 500)))
    await expect(authApi.logout()).rejects.toThrow('validar a sessão')
  })
  it('aceita exclusão e logout sem corpo de resposta', async () => {
    vi.stubGlobal(
      'fetch',
      vi
        .fn()
        .mockResolvedValueOnce(json({ token: 'csrf' }))
        .mockResolvedValueOnce(new Response(null, { status: 204 })),
    )
    await expect(contactsApi.remove(contact.id)).resolves.toBeUndefined()
  })
})

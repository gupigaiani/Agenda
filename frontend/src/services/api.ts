import type { AuditEntry, Contact, ContactInput, FieldErrors, Page, User } from '../types'

export class ApiError extends Error {
  status: number
  fields: FieldErrors
  constructor(status: number, message: string, fields: FieldErrors = {}) {
    super(message)
    this.status = status
    this.fields = fields
  }
}

async function request<T>(path: string, options: RequestInit = {}): Promise<T> {
  const headers = new Headers(options.headers)
  if (options.body) headers.set('Content-Type', 'application/json')
  try {
    if (options.method && !['GET', 'HEAD'].includes(options.method)) {
      // Fetch for each mutation: authentication changes invalidate the previous user-bound token.
      const csrf = await fetch('/api/auth/csrf', { credentials: 'same-origin', cache: 'no-store' })
      if (!csrf.ok)
        throw new ApiError(csrf.status, 'Não foi possível validar a sessão. Tente novamente.')
      headers.set('X-CSRF-TOKEN', (await csrf.json()).token)
    }
    const response = await fetch(`/api${path}`, { ...options, headers, credentials: 'same-origin' })
    if (!response.ok) {
      const problem = await response.json().catch(() => ({}))
      const fields: FieldErrors = {}
      for (const [key, values] of Object.entries(problem.errors ?? {})) {
        fields[key.toLowerCase()] = Array.isArray(values) ? values.join(' ') : String(values)
      }
      if (response.status === 401 && !path.startsWith('/auth/'))
        window.dispatchEvent(new Event('session-expired'))
      throw new ApiError(
        response.status,
        response.status === 429
          ? 'Muitas tentativas. Aguarde um minuto e tente novamente.'
          : (problem.title ?? 'Não foi possível concluir a operação.'),
        fields,
      )
    }
    return response.status === 204 ? (undefined as T) : response.json()
  } catch (error) {
    if (error instanceof ApiError || (error instanceof DOMException && error.name === 'AbortError'))
      throw error
    throw new ApiError(
      0,
      'Não foi possível conectar ao servidor. Verifique sua conexão e tente novamente.',
    )
  }
}

export const authApi = {
  me: () => request<User>('/auth/me'),
  login: (email: string, password: string) =>
    request<User>('/auth/login', { method: 'POST', body: JSON.stringify({ email, password }) }),
  register: (email: string, password: string) =>
    request<User>('/auth/register', { method: 'POST', body: JSON.stringify({ email, password }) }),
  logout: () => request<void>('/auth/logout', { method: 'POST' }),
}
export const contactsApi = {
  search: (params: URLSearchParams, signal?: AbortSignal) =>
    request<Page<Contact>>(`/contacts?${params}`, { signal }),
  create: (input: ContactInput) =>
    request<Contact>('/contacts', { method: 'POST', body: JSON.stringify(input) }),
  update: (id: string, input: ContactInput) =>
    request<Contact>(`/contacts/${id}`, { method: 'PUT', body: JSON.stringify(input) }),
  remove: (id: string) => request<void>(`/contacts/${id}`, { method: 'DELETE' }),
  history: (id: string) => request<AuditEntry[]>(`/contacts/${id}/history`),
}

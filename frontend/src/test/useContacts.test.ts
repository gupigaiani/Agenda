import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { effectScope, nextTick } from 'vue'
import { flushPromises } from '@vue/test-utils'
import { useContacts } from '../composables/useContacts'
import { contactsApi } from '../services/api'
import { contact } from './helpers'
vi.mock('../services/api', () => ({ contactsApi: { search: vi.fn() } }))
let scope: ReturnType<typeof effectScope>
beforeEach(() => {
  vi.useFakeTimers()
  vi.clearAllMocks()
  scope = effectScope()
})
afterEach(() => {
  scope.stop()
  vi.useRealTimers()
})
describe('consulta de contatos', () => {
  it('aguarda a digitação antes de buscar e volta à primeira página', async () => {
    vi.mocked(contactsApi.search).mockResolvedValue({
      items: [contact],
      total: 1,
      pageNumber: 1,
      pageSize: 10,
    })
    const state = scope.run(useContacts)!
    state.page.value = 2
    await nextTick()
    await flushPromises()
    vi.mocked(contactsApi.search).mockClear()
    state.search.value = 'An'
    await nextTick()
    await vi.advanceTimersByTimeAsync(200)
    state.search.value = 'Ana'
    await nextTick()
    await vi.advanceTimersByTimeAsync(299)
    expect(contactsApi.search).not.toHaveBeenCalled()
    await vi.advanceTimersByTimeAsync(1)
    await nextTick()
    await flushPromises()
    expect(state.page.value).toBe(1)
    expect(contactsApi.search).toHaveBeenCalledTimes(1)
    expect(vi.mocked(contactsApi.search).mock.calls[0]![0].get('search')).toBe('Ana')
    state.search.value = 'Bruno'
    await nextTick()
    await vi.advanceTimersByTimeAsync(300)
    expect(contactsApi.search).toHaveBeenCalledTimes(2)
  })
  it('cancela requisições anteriores e cancela ao desmontar', async () => {
    vi.mocked(contactsApi.search).mockImplementation(
      (_params, signal) =>
        new Promise((_resolve, reject) =>
          signal?.addEventListener('abort', () =>
            reject(new DOMException('aborted', 'AbortError')),
          ),
        ),
    )
    const state = scope.run(useContacts)!
    const first = state.load()
    const firstSignal = vi.mocked(contactsApi.search).mock.calls[0]![1]!
    const second = state.load()
    expect(firstSignal.aborted).toBe(true)
    scope.stop()
    await Promise.all([first, second])
    expect(state.error.value).toBe('')
  })
  it('recua uma página quando a última fica vazia após exclusão', async () => {
    vi.mocked(contactsApi.search)
      .mockResolvedValueOnce({ items: [], total: 10, pageNumber: 2, pageSize: 10 })
      .mockResolvedValueOnce({ items: [contact], total: 10, pageNumber: 1, pageSize: 10 })
    const state = scope.run(useContacts)!
    state.page.value = 2
    await nextTick()
    await flushPromises()
    expect(state.page.value).toBe(1)
    expect(state.items.value).toEqual([contact])
    expect(state.loading.value).toBe(false)
  })
})

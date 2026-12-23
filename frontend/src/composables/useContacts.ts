import { onScopeDispose, ref, watch } from 'vue'
import { contactsApi } from '../services/api'
import type { Contact } from '../types'

export function useContacts() {
  const items = ref<Contact[]>([])
  const total = ref(0)
  const search = ref('')
  const page = ref(1)
  const pageSize = ref(10)
  const sort = ref('name')
  const descending = ref(false)
  const loading = ref(false)
  const error = ref('')
  let controller: AbortController | undefined
  let timer: ReturnType<typeof setTimeout> | undefined
  async function load() {
    controller?.abort()
    const current = new AbortController()
    controller = current
    loading.value = true
    error.value = ''
    try {
      const result = await contactsApi.search(
        new URLSearchParams({
          search: search.value,
          page: String(page.value),
          pageSize: String(pageSize.value),
          sort: sort.value,
          descending: String(descending.value),
        }),
        current.signal,
      )
      items.value = result.items
      total.value = result.total
      if (page.value > 1 && !result.items.length) {
        page.value--
        return
      }
    } catch (e) {
      if (!current.signal.aborted) error.value = (e as Error).message
    } finally {
      if (!current.signal.aborted) loading.value = false
    }
  }
  watch(search, () => {
    clearTimeout(timer)
    controller?.abort()
    timer = setTimeout(() => {
      if (page.value !== 1) page.value = 1
      else void load()
    }, 300)
  })
  watch([page, pageSize, sort, descending], () => {
    void load()
  })
  onScopeDispose(() => {
    clearTimeout(timer)
    controller?.abort()
  })
  return { items, total, search, page, pageSize, sort, descending, loading, error, load }
}

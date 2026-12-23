import PrimeVue from 'primevue/config'
import ToastService from 'primevue/toastservice'
import type { Contact } from '../types'
export const globalOptions = {
  plugins: [
    [PrimeVue, { unstyled: true }] as [typeof PrimeVue, { unstyled: boolean }],
    ToastService,
  ],
  stubs: { teleport: true },
}
export const contact: Contact = {
  id: 'contact-1',
  name: 'Ana Silva',
  email: 'ana@example.com',
  phone: '11999991234',
  createdAt: '2026-12-23T12:00:00Z',
  updatedAt: '2026-12-23T12:00:00Z',
}

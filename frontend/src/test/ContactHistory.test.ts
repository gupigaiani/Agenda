import { describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import ContactHistory from '../components/ContactHistory.vue'
import { contactsApi } from '../services/api'
import { contact, globalOptions } from './helpers'
vi.mock('../services/api', () => ({ contactsApi: { history: vi.fn() } }))
describe('histórico assíncrono', () => {
  it('mostra eventos e permite atualizar', async () => {
    vi.mocked(contactsApi.history).mockResolvedValue([
      { eventId: '1', contactId: contact.id, action: 'created', occurredAt: contact.createdAt },
    ])
    const wrapper = mount(ContactHistory, { props: { contact: null }, global: globalOptions })
    await wrapper.setProps({ contact })
    await flushPromises()
    expect(wrapper.text()).toContain('Contato criado')
    await wrapper.get('button[aria-label="Atualizar histórico"]').trigger('click')
    await flushPromises()
    expect(contactsApi.history).toHaveBeenCalledWith(contact.id)
  })
  it('explica a espera e mostra falhas de carregamento', async () => {
    vi.mocked(contactsApi.history)
      .mockResolvedValueOnce([])
      .mockRejectedValueOnce(new Error('Falha ao carregar.'))
    const wrapper = mount(ContactHistory, { props: { contact: null }, global: globalOptions })
    await wrapper.setProps({ contact })
    await flushPromises()
    expect(wrapper.text()).toContain('Nenhum evento disponível ainda')
    await wrapper.get('button[aria-label="Atualizar histórico"]').trigger('click')
    await flushPromises()
    expect(wrapper.text()).toContain('Falha ao carregar.')
  })
})

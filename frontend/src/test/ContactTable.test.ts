import { describe, expect, it } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import ContactTable from '../components/ContactTable.vue'
import DeleteContactDialog from '../components/DeleteContactDialog.vue'
import { contact, globalOptions } from './helpers'
describe('tabela e confirmação de exclusão', () => {
  const props = {
    contacts: [contact],
    loading: false,
    total: 1,
    page: 1,
    pageSize: 10,
    sort: 'name',
    descending: false,
    filtered: false,
  }
  it('exibe os dados e emite as ações para o contato correto', async () => {
    const wrapper = mount(ContactTable, { props, global: globalOptions })
    expect(wrapper.text()).toContain('Ana Silva')
    expect(wrapper.text()).toContain('(11) 99999-1234')
    await wrapper.get('[aria-label="Editar Ana Silva"]').trigger('click')
    await wrapper.get('[aria-label="Histórico de Ana Silva"]').trigger('click')
    await wrapper.get('[aria-label="Excluir Ana Silva"]').trigger('click')
    expect(wrapper.emitted('edit')).toEqual([[contact]])
    expect(wrapper.emitted('history')).toEqual([[contact]])
    expect(wrapper.emitted('remove')).toEqual([[contact]])
  })
  it('diferencia agenda vazia de busca sem resultados', async () => {
    const wrapper = mount(ContactTable, {
      props: { ...props, contacts: [], total: 0 },
      global: globalOptions,
    })
    expect(wrapper.text()).toContain('Sua agenda começa aqui')
    await wrapper.get('.empty-state button').trigger('click')
    expect(wrapper.emitted('create')).toHaveLength(1)
    await wrapper.setProps({ filtered: true })
    expect(wrapper.text()).toContain('Nenhum contato encontrado')
    expect(wrapper.find('.empty-state button').exists()).toBe(false)
  })
  it('exige confirmação explícita e permite cancelar', async () => {
    const wrapper = mount(DeleteContactDialog, {
      props: { contact, busy: false, error: '' },
      global: globalOptions,
    })
    await flushPromises()
    expect(wrapper.text()).toContain('Ana Silva')
    expect(wrapper.emitted('confirm')).toBeUndefined()
    await wrapper.get('button[aria-label="Cancelar"]').trigger('click')
    expect(wrapper.emitted('cancel')).toHaveLength(1)
    await wrapper.get('button[aria-label="Excluir contato"]').trigger('click')
    expect(wrapper.emitted('confirm')).toHaveLength(1)
    await wrapper.setProps({ error: 'Falha ao excluir.' })
    expect(wrapper.text()).toContain('Falha ao excluir.')
  })
})

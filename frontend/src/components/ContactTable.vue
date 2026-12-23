<script setup lang="ts">
import DataTable, { type DataTablePageEvent, type DataTableSortEvent } from 'primevue/datatable'
import Column from 'primevue/column'
import Button from 'primevue/button'
import type { Contact } from '../types'
import { formatPhone, initials } from '../utils/contacts'
defineProps<{
  contacts: Contact[]
  loading: boolean
  total: number
  page: number
  pageSize: number
  sort: string
  descending: boolean
  filtered: boolean
}>()
const emit = defineEmits<{
  edit: [Contact]
  remove: [Contact]
  history: [Contact]
  pageChange: [DataTablePageEvent]
  sortChange: [DataTableSortEvent]
  create: []
}>()
</script>

<template>
  <DataTable
    :value="contacts"
    data-key="id"
    lazy
    paginator
    :loading="loading"
    :rows="pageSize"
    :first="(page - 1) * pageSize"
    :total-records="total"
    :rows-per-page-options="[10, 20, 50]"
    :sort-field="sort"
    :sort-order="descending ? -1 : 1"
    table-style="min-width: 42rem"
    paginator-template="CurrentPageReport PrevPageLink PageLinks NextPageLink RowsPerPageDropdown"
    current-page-report-template="{first}–{last} de {totalRecords}"
    @page="emit('pageChange', $event)"
    @sort="emit('sortChange', $event)"
  >
    <template #empty>
      <div class="empty-state">
        <span class="empty-icon pi" :class="filtered ? 'pi-search' : 'pi-address-book'"></span>
        <h3>{{ filtered ? 'Nenhum contato encontrado' : 'Sua agenda começa aqui' }}</h3>
        <p>
          {{
            filtered
              ? 'Tente buscar por outro nome, e-mail ou telefone.'
              : 'Adicione seu primeiro contato e mantenha as pessoas por perto.'
          }}
        </p>
        <Button
          v-if="!filtered"
          label="Adicionar primeiro contato"
          icon="pi pi-plus"
          @click="emit('create')"
        />
      </div>
    </template>
    <Column field="name" header="Nome" sortable>
      <template #body="{ data }"
        ><div class="contact-person">
          <span class="avatar">{{ initials(data.name) }}</span><strong>{{ data.name }}</strong>
        </div></template
      >
    </Column>
    <Column field="email" header="E-mail" sortable
      ><template #body="{ data }"
        ><a class="contact-link" :href="`mailto:${data.email}`">{{ data.email }}</a></template
      ></Column
    >
    <Column field="phone" header="Telefone"
      ><template #body="{ data }"
        ><a class="contact-link" :href="`tel:+55${data.phone}`">{{
          formatPhone(data.phone)
        }}</a></template
      ></Column
    >
    <Column header="Ações" style="width: 9rem">
      <template #body="{ data }"
        ><div class="row-actions">
          <Button
            icon="pi pi-pencil"
            text
            rounded
            severity="secondary"
            :aria-label="`Editar ${data.name}`"
            title="Editar contato"
            @click="emit('edit', data)"
          />
          <Button
            icon="pi pi-history"
            text
            rounded
            severity="secondary"
            :aria-label="`Histórico de ${data.name}`"
            title="Ver histórico"
            @click="emit('history', data)"
          />
          <Button
            icon="pi pi-trash"
            text
            rounded
            severity="danger"
            :aria-label="`Excluir ${data.name}`"
            title="Excluir contato"
            @click="emit('remove', data)"
          /></div
      ></template>
    </Column>
  </DataTable>
</template>

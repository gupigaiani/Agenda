<script setup lang="ts">
import { onMounted, ref } from 'vue'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import IconField from 'primevue/iconfield'
import InputIcon from 'primevue/inputicon'
import Message from 'primevue/message'
import { useToast } from 'primevue/usetoast'
import type { DataTablePageEvent, DataTableSortEvent } from 'primevue/datatable'
import ContactForm from '../components/ContactForm.vue'
import ContactTable from '../components/ContactTable.vue'
import ContactHistory from '../components/ContactHistory.vue'
import DeleteContactDialog from '../components/DeleteContactDialog.vue'
import { useContacts } from '../composables/useContacts'
import { authApi, contactsApi } from '../services/api'
import type { Contact, User } from '../types'

defineProps<{ user: User }>()
const emit = defineEmits<{ logout: [] }>()
const toast = useToast()
const { items, total, search, page, pageSize, sort, descending, loading, error, load } =
  useContacts()
const formVisible = ref(false)
const editing = ref<Contact | null>(null)
const deleting = ref<Contact | null>(null)
const history = ref<Contact | null>(null)
const deleteBusy = ref(false)
const deleteError = ref('')
const logoutBusy = ref(false)
onMounted(load)
function openForm(contact: Contact | null = null) {
  editing.value = contact
  formVisible.value = true
}
async function saved() {
  toast.add({
    severity: 'success',
    summary: editing.value ? 'Contato atualizado' : 'Contato adicionado',
    life: 3500,
  })
  await load()
}
function askDelete(contact: Contact) {
  deleting.value = contact
  deleteError.value = ''
}
async function remove() {
  if (!deleting.value || deleteBusy.value) return
  deleteBusy.value = true
  deleteError.value = ''
  try {
    await contactsApi.remove(deleting.value.id)
    deleting.value = null
    toast.add({ severity: 'success', summary: 'Contato excluído', life: 3500 })
    await load()
  } catch (e) {
    deleteError.value = (e as Error).message
  } finally {
    deleteBusy.value = false
  }
}
async function logout() {
  logoutBusy.value = true
  try {
    await authApi.logout()
    emit('logout')
  } catch (e) {
    toast.add({
      severity: 'error',
      summary: 'Não foi possível sair',
      detail: (e as Error).message,
      life: 5000,
    })
  } finally {
    logoutBusy.value = false
  }
}
function changePage(event: DataTablePageEvent) {
  pageSize.value = event.rows
  page.value = event.page + 1
}
function changeSort(event: DataTableSortEvent) {
  sort.value = String(event.sortField)
  descending.value = event.sortOrder === -1
  page.value = 1
}
</script>
<template>
  <div class="workspace">
    <div class="workspace-body">
      <header class="topbar">
        <a href="/" class="brand" aria-label="Elo, página inicial">
          <span class="brand-mark pi pi-address-book" aria-hidden="true"></span>
          elo<span class="brand-dot">.</span>
        </a>
        <div class="user-menu">
          <span class="user-email">{{ user.email }}</span><Button
            label="Sair"
            icon="pi pi-sign-out"
            text
            severity="secondary"
            :loading="logoutBusy"
            @click="logout"
          />
        </div>
      </header>
      <main id="contatos" class="contacts-main">
        <span class="eyebrow">SUA REDE, ORGANIZADA</span>
        <div class="page-heading">
          <div>
            <h1>Meus contatos<span class="heading-dot">.</span></h1>
            <p class="muted">Todas as suas conexões, em um só lugar.</p>
          </div>
          <Button label="Novo contato" icon="pi pi-plus" @click="openForm()" />
        </div>
        <section class="contacts-card" aria-label="Agenda de contatos">
          <div class="table-toolbar">
            <div class="table-title">
              <h2>Agenda de contatos</h2>
              <span class="count-badge" aria-live="polite"
                >{{ total }} {{ total === 1 ? 'contato' : 'contatos' }}</span
              >
            </div>
            <IconField class="search-field"
              ><InputIcon class="pi pi-search" /><InputText
                v-model="search"
                placeholder="Buscar nome, e-mail ou telefone"
                aria-label="Buscar contatos"
                maxlength="100" /><Button
                v-if="search"
                icon="pi pi-times"
                text
                rounded
                severity="secondary"
                class="clear-search"
                aria-label="Limpar busca"
                @click="search = ''"
            /></IconField>
          </div>
          <div v-if="error" class="table-error">
            <Message severity="error" role="alert">{{ error }}</Message><Button
              label="Tentar novamente"
              icon="pi pi-refresh"
              severity="secondary"
              outlined
              @click="load"
            />
          </div>
          <ContactTable
            v-else
            :contacts="items"
            :loading="loading"
            :total="total"
            :page="page"
            :page-size="pageSize"
            :sort="sort"
            :descending="descending"
            :filtered="!!search.trim()"
            @edit="openForm"
            @remove="askDelete"
            @history="history = $event"
            @page-change="changePage"
            @sort-change="changeSort"
            @create="openForm()"
          />
        </section>
        <footer class="page-footer">
          <span><i class="pi pi-shield"></i> Seus contatos são visíveis apenas para você.</span
          ><span>Feito para aproximar.</span>
        </footer>
      </main>
    </div>
    <ContactForm v-model:visible="formVisible" :contact="editing" @saved="saved" />
    <DeleteContactDialog
      :contact="deleting"
      :busy="deleteBusy"
      :error="deleteError"
      @cancel="deleting = null"
      @confirm="remove"
    />
    <ContactHistory :contact="history" @close="history = null" />
  </div>
</template>

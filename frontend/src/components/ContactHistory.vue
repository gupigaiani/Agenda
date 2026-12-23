<script setup lang="ts">
import { ref, watch } from 'vue'
import Drawer from 'primevue/drawer'
import Button from 'primevue/button'
import Message from 'primevue/message'
import ProgressSpinner from 'primevue/progressspinner'
import { contactsApi } from '../services/api'
import { formatDate } from '../utils/contacts'
import type { AuditEntry, Contact } from '../types'
const props = defineProps<{ contact: Contact | null }>()
const emit = defineEmits<{ close: [] }>()
const items = ref<AuditEntry[]>([])
const loading = ref(false)
const error = ref('')
const labels = {
  created: 'Contato criado',
  updated: 'Contato atualizado',
  deleted: 'Contato excluído',
}
async function load() {
  const id = props.contact?.id
  if (!id) return
  loading.value = true
  error.value = ''
  try {
    const result = await contactsApi.history(id)
    if (props.contact?.id === id) items.value = result
  } catch (e) {
    if (props.contact?.id === id) error.value = (e as Error).message
  } finally {
    if (props.contact?.id === id) loading.value = false
  }
}
watch(
  () => props.contact,
  () => {
    items.value = []
    void load()
  },
)
</script>
<template>
  <Drawer
    :visible="!!contact"
    header="Histórico do contato"
    position="right"
    :style="{ width: 'min(26rem, 100vw)' }"
    @update:visible="!$event && emit('close')"
  >
    <h3>{{ contact?.name }}</h3>
    <p class="muted">As alterações podem levar alguns segundos para aparecer.</p>
    <Button
      label="Atualizar histórico"
      icon="pi pi-refresh"
      severity="secondary"
      outlined
      :loading="loading"
      @click="load"
    />
    <Message v-if="error" severity="error" class="spaced" role="alert">{{ error }}</Message>
    <ProgressSpinner
      v-if="loading && !items.length"
      class="history-spinner"
      aria-label="Carregando histórico"
    />
    <p v-else-if="!items.length && !error" class="muted spaced">
      Nenhum evento disponível ainda. Atualize em alguns segundos.
    </p>
    <ol v-else class="timeline">
      <li v-for="item in items" :key="item.eventId">
        <span class="timeline-dot"></span>
        <div>
          <strong>{{ labels[item.action] }}</strong><time :datetime="item.occurredAt">{{
            formatDate(item.occurredAt)
          }}</time>
        </div>
      </li>
    </ol>
  </Drawer>
</template>

<script setup lang="ts">
import Dialog from 'primevue/dialog'
import Button from 'primevue/button'
import Message from 'primevue/message'
import type { Contact } from '../types'
defineProps<{ contact: Contact | null; busy: boolean; error: string }>()
const emit = defineEmits<{ cancel: []; confirm: [] }>()
</script>
<template>
  <Dialog
    :visible="!!contact"
    header="Excluir contato?"
    modal
    :closable="!busy"
    :close-on-escape="!busy"
    :style="{ width: '27rem' }"
    :breakpoints="{ '600px': '94vw' }"
    @update:visible="!$event && emit('cancel')"
  >
    <p class="dialog-description">
      O contato <strong>{{ contact?.name }}</strong> será excluído permanentemente. Essa ação não
      pode ser desfeita.
    </p>
    <Message v-if="error" severity="error" role="alert">{{ error }}</Message>
    <template #footer>
      <Button label="Cancelar" severity="secondary" text :disabled="busy" @click="emit('cancel')" />
      <Button
        label="Excluir contato"
        icon="pi pi-trash"
        severity="danger"
        :loading="busy"
        @click="emit('confirm')"
      />
    </template>
  </Dialog>
</template>

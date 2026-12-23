<script setup lang="ts">
import { reactive, ref, watch } from 'vue'
import Button from 'primevue/button'
import Dialog from 'primevue/dialog'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import { ApiError, contactsApi } from '../services/api'
import { formatPhone, validateContact } from '../utils/contacts'
import type { Contact, ContactInput, FieldErrors } from '../types'

const props = defineProps<{ visible: boolean; contact: Contact | null }>()
const emit = defineEmits<{ 'update:visible': [boolean]; saved: [] }>()
const form = reactive<ContactInput>({ name: '', email: '', phone: '' })
const errors = ref<FieldErrors>({})
const message = ref('')
const busy = ref(false)
watch(
  () => props.visible,
  (open) => {
    if (open) {
      Object.assign(
        form,
        props.contact
          ? {
              name: props.contact.name,
              email: props.contact.email,
              phone: formatPhone(props.contact.phone),
            }
          : { name: '', email: '', phone: '' },
      )
      errors.value = {}
      message.value = ''
    }
  },
)
async function submit() {
  if (busy.value) return
  errors.value = validateContact(form)
  message.value = ''
  if (Object.keys(errors.value).length) return
  busy.value = true
  try {
    const input = { name: form.name.trim(), email: form.email.trim(), phone: form.phone }
    if (props.contact) await contactsApi.update(props.contact.id, input)
    else await contactsApi.create(input)
    emit('saved')
    emit('update:visible', false)
  } catch (e) {
    message.value = (e as Error).message
    if (e instanceof ApiError) {
      errors.value = e.fields
      if (e.status === 409) errors.value.email = e.message
    }
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <Dialog
    :visible="visible"
    :header="contact ? 'Editar contato' : 'Novo contato'"
    modal
    :closable="!busy"
    :close-on-escape="!busy"
    :style="{ width: '30rem' }"
    :breakpoints="{ '600px': '94vw' }"
    @update:visible="emit('update:visible', $event)"
  >
    <p class="dialog-description">
      {{
        contact
          ? 'Mantenha as informações deste contato atualizadas.'
          : 'Adicione alguém à sua agenda. Todos os campos são obrigatórios.'
      }}
    </p>
    <form id="contact-form" class="form-stack" novalidate @submit.prevent="submit">
      <Message v-if="message" severity="error" :closable="false" role="alert">{{
        message
      }}</Message>
      <div class="field">
        <label for="contact-name">Nome completo</label>
        <InputText
          id="contact-name"
          v-model="form.name"
          autofocus
          maxlength="100"
          autocomplete="name"
          :invalid="!!errors.name"
          :aria-invalid="!!errors.name"
          aria-describedby="name-error"
        />
        <small v-if="errors.name" id="name-error" class="field-error">{{ errors.name }}</small>
      </div>
      <div class="field">
        <label for="contact-email">E-mail</label>
        <InputText
          id="contact-email"
          v-model="form.email"
          type="email"
          maxlength="254"
          autocomplete="email"
          placeholder="nome@exemplo.com"
          :invalid="!!errors.email"
          :aria-invalid="!!errors.email"
          aria-describedby="email-error"
        />
        <small v-if="errors.email" id="email-error" class="field-error">{{ errors.email }}</small>
      </div>
      <div class="field">
        <label for="contact-phone">Telefone</label>
        <InputText
          id="contact-phone"
          v-model="form.phone"
          type="tel"
          maxlength="20"
          autocomplete="tel-national"
          placeholder="(11) 99999-9999"
          :invalid="!!errors.phone"
          :aria-invalid="!!errors.phone"
          aria-describedby="phone-help phone-error"
          @blur="form.phone = formatPhone(form.phone)"
        />
        <small id="phone-help">Fixo ou celular com DDD, sem o código +55.</small>
        <small v-if="errors.phone" id="phone-error" class="field-error">{{ errors.phone }}</small>
      </div>
    </form>
    <template #footer>
      <Button
        label="Cancelar"
        severity="secondary"
        text
        :disabled="busy"
        @click="emit('update:visible', false)"
      />
      <Button
        :label="contact ? 'Salvar alterações' : 'Adicionar contato'"
        icon="pi pi-check"
        :loading="busy"
        type="submit"
        form="contact-form"
      />
    </template>
  </Dialog>
</template>

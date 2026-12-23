<script setup lang="ts">
import { defineAsyncComponent, onMounted, onUnmounted, ref } from 'vue'
import Toast from 'primevue/toast'
import Button from 'primevue/button'
import ProgressSpinner from 'primevue/progressspinner'
import { ApiError, authApi } from './services/api'
const AuthView = defineAsyncComponent(() => import('./views/AuthView.vue'))
const ContactsView = defineAsyncComponent(() => import('./views/ContactsView.vue'))
import type { User } from './types'
const user = ref<User | null>(null)
const loading = ref(true)
const error = ref('')
function expired() {
  user.value = null
}
async function initialize() {
  loading.value = true
  error.value = ''
  try {
    user.value = await authApi.me()
  } catch (e) {
    if (!(e instanceof ApiError && e.status === 401)) error.value = (e as Error).message
  } finally {
    loading.value = false
  }
}
onMounted(() => {
  window.addEventListener('session-expired', expired)
  void initialize()
})
onUnmounted(() => window.removeEventListener('session-expired', expired))
</script>
<template>
  <Toast />
  <main v-if="loading" class="boot-state">
    <ProgressSpinner aria-label="Carregando agenda" />
    <p>Preparando sua agenda…</p>
  </main>
  <main v-else-if="error" class="boot-state">
    <h1>Não foi possível abrir a agenda</h1>
    <p role="alert">{{ error }}</p>
    <Button label="Tentar novamente" icon="pi pi-refresh" @click="initialize" />
  </main>
  <ContactsView v-else-if="user" :user="user" @logout="user = null" />
  <AuthView v-else @authenticated="user = $event" />
</template>

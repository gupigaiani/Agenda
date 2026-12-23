<script setup lang="ts">
import { ref } from 'vue'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Password from 'primevue/password'
import Message from 'primevue/message'
import { ApiError, authApi } from '../services/api'
import type { FieldErrors, User } from '../types'
const emit = defineEmits<{ authenticated: [User] }>()
const register = ref(false)
const email = ref('')
const password = ref('')
const error = ref('')
const fields = ref<FieldErrors>({})
const busy = ref(false)
async function submit() {
  if (busy.value) return
  error.value = ''
  fields.value = {}
  if (!/^[^\s@]+@[^\s@]+$/.test(email.value.trim()))
    fields.value.email = 'Informe um e-mail válido.'
  if (password.value.length < 8) fields.value.password = 'A senha deve ter pelo menos 8 caracteres.'
  if (Object.keys(fields.value).length) return
  busy.value = true
  try {
    const user = await authApi[register.value ? 'register' : 'login'](
      email.value.trim(),
      password.value,
    )
    emit('authenticated', user)
  } catch (e) {
    error.value = (e as Error).message
    if (e instanceof ApiError) fields.value = e.fields
  } finally {
    busy.value = false
  }
}
function toggle() {
  register.value = !register.value
  error.value = ''
  fields.value = {}
  password.value = ''
}
</script>
<template>
  <main class="auth-layout">
    <section class="auth-story">
      <a href="/" class="brand"
        ><span class="brand-mark pi pi-address-book"></span> elo<span class="brand-dot">.</span></a
      >
      <div class="auth-story-content">
        <span class="eyebrow">SUA AGENDA, MAIS PRÓXIMA</span>
        <h1>Boas conexões<br />merecem um<br />lugar especial<span>.</span></h1>
        <p>Organize seus contatos em um espaço simples, seguro e feito para o seu dia a dia.</p>
        <div class="story-detail">
          <span class="pi pi-shield"></span
          ><span
            >Seus contatos são privados.<br /><strong
              >Só você tem acesso à sua agenda.</strong
            ></span
          >
        </div>
      </div>
      <span class="story-footer">Pessoas por perto. Informações no lugar.</span>
    </section>
    <section class="auth-panel">
      <form class="auth-form form-stack" novalidate @submit.prevent="submit">
        <div>
          <span class="eyebrow">VAMOS NOS CONECTAR</span>
          <h2>{{ register ? 'Crie sua conta' : 'Bom ter você aqui' }}</h2>
          <p class="muted">
            {{
              register
                ? 'Comece a organizar suas conexões em poucos passos.'
                : 'Entre para acessar sua agenda de contatos.'
            }}
          </p>
        </div>
        <Message v-if="error" severity="error" role="alert">{{ error }}</Message>
        <div class="field">
          <label for="auth-email">E-mail</label
          ><InputText
            id="auth-email"
            v-model="email"
            type="email"
            placeholder="voce@exemplo.com"
            autocomplete="username"
            maxlength="254"
            :invalid="!!fields.email"
            :aria-invalid="!!fields.email"
            aria-describedby="auth-email-error"
          /><small v-if="fields.email" id="auth-email-error" class="field-error">{{
            fields.email
          }}</small>
        </div>
        <div class="field">
          <label for="auth-password">Senha</label
          ><Password
            v-model="password"
            input-id="auth-password"
            :feedback="false"
            toggle-mask
            :input-props="{
              autocomplete: register ? 'new-password' : 'current-password',
              maxlength: 128,
              'aria-describedby': 'auth-password-help auth-password-error',
              'aria-invalid': !!fields.password,
            }"
            :invalid="!!fields.password"
            fluid
          /><small v-if="register" id="auth-password-help"
            >Use pelo menos 8 caracteres, com maiúscula, minúscula, número e símbolo.</small
          ><small v-if="fields.password" id="auth-password-error" class="field-error">{{
            fields.password
          }}</small>
        </div>
        <Button
          :label="register ? 'Criar minha conta' : 'Entrar na agenda'"
          icon="pi pi-arrow-right"
          icon-pos="right"
          type="submit"
          :loading="busy"
          fluid
        />
        <p class="auth-switch">
          {{ register ? 'Já tem uma conta?' : 'Ainda não tem conta?' }}
          <button type="button" :disabled="busy" @click="toggle">
            {{ register ? 'Entrar' : 'Criar conta' }}
          </button>
        </p>
      </form>
    </section>
  </main>
</template>

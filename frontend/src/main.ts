import { createApp } from 'vue'
import PrimeVue from 'primevue/config'
import ToastService from 'primevue/toastservice'
import Aura from '@primeuix/themes/aura'
import { definePreset } from '@primeuix/themes'
import 'primeicons/primeicons.css'
import './style.css'
import App from './App.vue'
const theme = definePreset(Aura, {
  semantic: {
    primary: {
      50: '{blue.50}',
      100: '{blue.100}',
      200: '{blue.200}',
      300: '{blue.300}',
      400: '{blue.400}',
      500: '{blue.500}',
      600: '{blue.600}',
      700: '{blue.700}',
      800: '{blue.800}',
      900: '{blue.900}',
      950: '{blue.950}',
    },
  },
})
createApp(App)
  .use(PrimeVue, {
    theme: { preset: theme, options: { darkModeSelector: '.dark-mode' } },
    locale: {
      emptyMessage: 'Nenhum resultado encontrado',
      startsWith: 'Começa com',
      contains: 'Contém',
      accept: 'Sim',
      reject: 'Não',
      passwordPrompt: 'Digite uma senha',
      weak: 'Fraca',
      medium: 'Média',
      strong: 'Forte',
      aria: {
        firstPageLabel: 'Primeira página',
        lastPageLabel: 'Última página',
        nextPageLabel: 'Próxima página',
        previousPageLabel: 'Página anterior',
        pageLabel: 'Página {page}',
        rowsPerPageLabel: 'Contatos por página',
      },
    },
  })
  .use(ToastService)
  .mount('#app')

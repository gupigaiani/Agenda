import type { ContactInput, FieldErrors } from '../types'

const areaCodes = new Set(
  '11 12 13 14 15 16 17 18 19 21 22 24 27 28 31 32 33 34 35 37 38 41 42 43 44 45 46 47 48 49 51 53 54 55 61 62 63 64 65 66 67 68 69 71 73 74 75 77 79 81 82 83 84 85 86 87 88 89 91 92 93 94 95 96 97 98 99'.split(
    ' ',
  ),
)
export function validateContact(input: ContactInput): FieldErrors {
  const errors: FieldErrors = {}
  if (input.name.trim().length < 2 || input.name.trim().length > 100)
    errors.name = 'Informe um nome com 2 a 100 caracteres.'
  if (!/^[^\s@]+@[^\s@]+$/.test(input.email.trim()) || input.email.trim().length > 254)
    errors.email = 'Informe um e-mail válido.'
  const phone = input.phone.replace(/\D/g, '')
  if (
    /[^0-9 ()\-.]/.test(input.phone) ||
    !areaCodes.has(phone.slice(0, 2)) ||
    !(
      (phone.length === 10 && /^[2-5]/.test(phone.slice(2))) ||
      (phone.length === 11 && phone[2] === '9')
    )
  ) {
    errors.phone = 'Informe um telefone brasileiro válido com DDD.'
  }
  return errors
}
export function formatPhone(value: string): string {
  const digits = value.replace(/\D/g, '')
  return digits.replace(/^(\d{2})(\d{4,5})(\d{4})$/, '($1) $2-$3')
}
export function initials(name: string): string {
  return name
    .trim()
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((part) => part[0])
    .join('')
    .toUpperCase()
}
export const formatDate = (value: string) =>
  new Intl.DateTimeFormat('pt-BR', { dateStyle: 'short', timeStyle: 'short' }).format(
    new Date(value),
  )

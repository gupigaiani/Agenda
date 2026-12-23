export interface ContactInput {
  name: string
  email: string
  phone: string
}
export interface Contact extends ContactInput {
  id: string
  createdAt: string
  updatedAt: string
}
export interface Page<T> {
  items: T[]
  total: number
  pageNumber: number
  pageSize: number
}
export interface AuditEntry {
  eventId: string
  contactId: string
  action: 'created' | 'updated' | 'deleted'
  occurredAt: string
}
export interface User {
  email: string
}
export type FieldErrors = Record<string, string>

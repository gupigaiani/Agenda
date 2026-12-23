import { describe, expect, it } from 'vitest'
import { formatPhone, initials, validateContact } from '../utils/contacts'
const input = { name: 'Ana', email: 'ana@example.com', phone: '(11) 99999-1234' }
describe('regras dos contatos', () => {
  it('aceita dados válidos e telefone fixo', () => {
    expect(validateContact(input)).toEqual({})
    expect(validateContact({ ...input, phone: '(21) 3333-4444' })).toEqual({})
  })
  it.each(['123', '10999991234', '11888881234', '+55 11 99999-1234', 'abc11999991234'])(
    'rejeita telefone inválido: %s',
    (phone) => {
      expect(validateContact({ ...input, phone }).phone).toBeTruthy()
    },
  )
  it('identifica todos os campos inválidos', () => {
    expect(Object.keys(validateContact({ name: 'A', email: 'invalido', phone: '' }))).toEqual([
      'name',
      'email',
      'phone',
    ])
  })
  it('rejeita campos acima do limite', () => {
    expect(validateContact({ ...input, name: 'a'.repeat(101) }).name).toBeTruthy()
    expect(validateContact({ ...input, email: 'a'.repeat(250) + '@a.com' }).email).toBeTruthy()
  })
  it('formata celular e fixo', () => {
    expect(formatPhone('11999991234')).toBe('(11) 99999-1234')
    expect(formatPhone('2133334444')).toBe('(21) 3333-4444')
    expect(formatPhone('123')).toBe('123')
  })
  it('extrai iniciais sem espaços extras', () => {
    expect(initials(' Ana  Silva ')).toBe('AS')
    expect(initials('Ana')).toBe('A')
  })
})

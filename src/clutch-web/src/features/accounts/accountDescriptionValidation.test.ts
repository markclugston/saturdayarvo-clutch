import { describe, expect, it } from 'vitest'
import { validateAccountDescription, validateCurrencyCode } from './accountDescriptionValidation'

describe('validateAccountDescription', () => {
  it.each(['', '   ', '\t\n', '\u0085', ' '])('rejects the blank description %j', (description) => {
    expect(validateAccountDescription(description)).toBe('Enter an account description')
  })

  // As the server, which measures the text as sent.
  it.each(['a'.repeat(201), ` ${'a'.repeat(200)}`])('rejects a description over 200 characters', (description) => {
    expect(validateAccountDescription(description)).toBe('Enter a description of up to 200 characters')
  })

  it.each([
    'Visa 4111 1111 1111 1111',
    'Account number 12345678',
    'BSB 062-000',
  ])('rejects the identifier in %j', (description) => {
    expect(validateAccountDescription(description))
      .toBe('Remove account and card numbers from the description')
  })

  it.each([
    'Everyday spending',
    '  Everyday spending  ',
    'a'.repeat(200),
    'Reference 1234567890123456',
    '﻿',
  ])('accepts %j', (description) => {
    expect(validateAccountDescription(description)).toBeUndefined()
  })
})

describe('validateCurrencyCode', () => {
  it('requires a currency', () => {
    expect(validateCurrencyCode('')).toBe('Select a currency')
    expect(validateCurrencyCode('AUD')).toBeUndefined()
  })
})

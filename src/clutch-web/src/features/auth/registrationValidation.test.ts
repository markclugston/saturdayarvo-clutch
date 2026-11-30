import { describe, expect, it } from 'vitest'
import samples from '@/test/registrationSamples.json'
import { validateEmail, validatePassword } from './registrationValidation'

const emailMessage = 'Enter a valid email address of up to 256 characters'

// The server copy of the rules runs the same samples (RegistrationValidatorTests).
describe('validateEmail', () => {
  it.each(samples.emails)('gives valid $valid for $value', ({ value, valid }) => {
    expect(validateEmail(value)).toBe(valid ? undefined : emailMessage)
  })

  it('accepts 256 characters and rejects 257', () => {
    const longest = `${'a'.repeat(244)}@example.com`

    expect(validateEmail(longest)).toBeUndefined()
    expect(validateEmail(`a${longest}`)).toBe(emailMessage)
  })
})

describe('validatePassword', () => {
  it.each(samples.passwords)('names every rule $value breaks', ({ value, failures }) => {
    expect(validatePassword(value)).toEqual(failures)
  })

  it('accepts 256 characters and rejects 257', () => {
    const longest = `Aa1!${'a'.repeat(252)}`

    expect(validatePassword(longest)).toEqual([])
    expect(validatePassword(`${longest}a`)).toEqual(['Use at most 256 characters'])
  })
})

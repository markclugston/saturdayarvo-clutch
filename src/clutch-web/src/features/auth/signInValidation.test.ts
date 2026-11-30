import { describe, expect, it } from 'vitest'
import samples from '@/test/signInSamples.json'
import { validateSignIn } from './signInValidation'

const emailMessage = 'Enter a valid email address of up to 256 characters'

describe('validateSignIn', () => {
  // The server runs the same samples (SignInValidatorTests.cs).
  it.each(samples)('judges $email with $password as the server does', ({ email, password, errors }) => {
    expect(validateSignIn(email, password)).toEqual(errors)
  })

  it('limits the email and password to 256 characters', () => {
    const longest = `${'a'.repeat(244)}@example.com`

    expect(validateSignIn(longest, 'p'.repeat(256))).toEqual({})
    expect(validateSignIn(`a${longest}`, 'p'.repeat(257))).toEqual({
      email: emailMessage,
      password: 'Use at most 256 characters',
    })
  })
})

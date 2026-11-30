// The browser copy of the sign-in rules (SignInValidator on the server). The server enforces them
// again. A password being tried is not judged by the rules for a new one.
import { trimLikeServer } from '@/lib/serverText'
import { maximumCredentialLength, validateEmail } from './registrationValidation'

export type SignInErrors = { email?: string; password?: string }

/** Each failing field's message; empty when both are well formed. */
export function validateSignIn(email: string, password: string): SignInErrors {
  const errors: SignInErrors = {}
  const emailError = validateEmail(email)
  if (emailError) {
    errors.email = emailError
  }

  if (trimLikeServer(password) === '') {
    errors.password = 'Enter your password'
  } else if (password.length > maximumCredentialLength) {
    errors.password = `Use at most ${maximumCredentialLength} characters`
  }

  return errors
}

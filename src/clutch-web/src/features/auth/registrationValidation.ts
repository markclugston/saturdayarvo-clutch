// The browser copy of the registration rules (RegistrationValidator on the server, which reads
// them from the Identity options). The server enforces them again.
import { trimLikeServer } from '@/lib/serverText'

export const maximumCredentialLength = 256
const minimumPasswordLength = 12
/** Identity's allowed user name characters: the email is also the user name. */
const allowedEmailCharacters = /^[a-zA-Z0-9\-._@+]*$/

export function validateEmail(email: string): string | undefined {
  const at = email.indexOf('@')
  const valid = trimLikeServer(email) !== ''
    && email.length <= maximumCredentialLength
    // One @, with something on each side of it.
    && at > 0 && at !== email.length - 1 && at === email.lastIndexOf('@')
    && allowedEmailCharacters.test(email)
  return valid ? undefined : 'Enter a valid email address of up to 256 characters'
}

/** Every rule the password breaks; empty when it is valid. */
export function validatePassword(password: string): string[] {
  const rules: [boolean, string][] = [
    [password.length >= minimumPasswordLength, 'Use at least 12 characters'],
    [password.length <= maximumCredentialLength, 'Use at most 256 characters'],
    [/[A-Z]/.test(password), 'Include an uppercase letter'],
    [/[a-z]/.test(password), 'Include a lowercase letter'],
    [/[0-9]/.test(password), 'Include a number'],
    [/[^A-Za-z0-9]/.test(password), 'Include a symbol'],
  ]
  return rules.filter(([met]) => !met).map(([, message]) => message)
}

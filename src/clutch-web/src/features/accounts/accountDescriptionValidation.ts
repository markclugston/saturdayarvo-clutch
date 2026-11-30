// The browser copy of the account description rules (AccountDescriptionValidator on the server),
// and the Add an Account form's currency rule. The server enforces them again.
import { containsFinancialIdentifier } from '@/lib/financialIdentifier'
import { trimLikeServer } from '@/lib/serverText'

export const maximumDescriptionLength = 200

export function validateAccountDescription(description: string): string | undefined {
  if (trimLikeServer(description) === '') {
    return 'Enter an account description'
  }

  if (description.length > maximumDescriptionLength) {
    return 'Enter a description of up to 200 characters'
  }

  return containsFinancialIdentifier(description)
    ? 'Remove account and card numbers from the description'
    : undefined
}

export function validateCurrencyCode(currencyCode: string): string | undefined {
  return currencyCode === '' ? 'Select a currency' : undefined
}

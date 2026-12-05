// The browser copy of the income description rules (AssetValidator on the server), with the same
// messages. Both are tested on src/test/assetIncomeDescriptionSamples.json (SEC-004).
import { containsFinancialIdentifier } from '@/lib/financialIdentifier'
import { nameKey } from '@/lib/nameKey'
import { trimLikeServer } from '@/lib/serverText'

const MAX_DESCRIPTIONS = 20
const MAX_LENGTH = 100

/** Messages keyed as the server keys them: `incomeDescriptions` and `incomeDescriptions[i]`. */
export function incomeDescriptionErrors(descriptions: readonly string[]): Record<string, string> {
  if (descriptions.length > MAX_DESCRIPTIONS) {
    return { incomeDescriptions: 'Add up to 20 descriptions' }
  }

  const errors: Record<string, string> = {}
  const keys = new Set<string>()
  descriptions.forEach((description, index) => {
    const trimmed = trimLikeServer(description)
    const message = trimmed === ''
      ? 'Enter a description'
      : trimmed.length > MAX_LENGTH
        ? 'Enter a description of up to 100 characters'
        : containsFinancialIdentifier(trimmed)
          ? 'Remove account and card numbers from the description'
          : keys.has(nameKey(trimmed))
            ? 'This description is already in the list'
            : undefined
    if (message) {
      errors[`incomeDescriptions[${index}]`] = message
    } else {
      keys.add(nameKey(trimmed))
    }
  })
  return errors
}

/** Why a description cannot join the list; undefined when it can. */
export function newDescriptionError(description: string, descriptions: readonly string[]): string | undefined {
  const errors = incomeDescriptionErrors([...descriptions, description])
  return errors.incomeDescriptions ?? errors[`incomeDescriptions[${descriptions.length}]`]
}

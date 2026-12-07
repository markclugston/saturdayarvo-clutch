// The browser copy of the cash flow rules (AssetValidator on the server), with the same messages.
// Both are tested on src/test/assetCashFlowRuleSamples.json (SEC-004). Ownership is server only.
import type { CashFlowRulesInput } from '@/lib/api/schemas'
import { containsFinancialIdentifier } from '@/lib/financialIdentifier'
import { nameKey } from '@/lib/nameKey'
import { trimLikeServer } from '@/lib/serverText'

export const MAX_ACCOUNTS = 5
const MAX_DESCRIPTIONS = 5
const MAX_LENGTH = 100
const ID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i
const EMPTY_ID = '00000000-0000-0000-0000-000000000000'

/** Messages keyed as the server keys them, such as `incomeAccounts[0].descriptions[1]`. */
export function cashFlowRuleErrors({ incomeAccounts, expenseAccounts }: CashFlowRulesInput): Record<string, string> {
  const errors: Record<string, string> = {}
  // A list over its limit is refused whole, before any entry is checked.
  if (incomeAccounts.length > MAX_ACCOUNTS) {
    errors.incomeAccounts = 'Add up to 5 income accounts'
  } else {
    accountErrors(incomeAccounts, 'incomeAccounts', errors)
    incomeAccounts.forEach((entry, index) => {
      // An income account counts only the transactions its descriptions match (058 FR-003).
      const listed = entry.descriptions.length > 0
      Object.assign(
        errors,
        listed
          ? descriptionErrors(entry.descriptions, `incomeAccounts[${index}].descriptions`)
          : { [`incomeAccounts[${index}].descriptions`]: 'Add at least one description' },
      )
    })
  }
  if (expenseAccounts.length > MAX_ACCOUNTS) {
    errors.expenseAccounts = 'Add up to 5 expense accounts'
  } else {
    accountErrors(expenseAccounts, 'expenseAccounts', errors)
    const income = incomeIds(incomeAccounts, errors)
    expenseAccounts.forEach((entry, index) => {
      Object.assign(errors, descriptionErrors(entry.descriptions, `expenseAccounts[${index}].descriptions`))
      // An account on both sides needs descriptions to pick out its expenses (FR-013).
      if (
        entry.descriptions.length === 0
        && errors[`expenseAccounts[${index}].accountId`] === undefined
        && income.has(entry.accountId.toLowerCase())
      ) {
        errors[`expenseAccounts[${index}].descriptions`] = 'Add a description: this account is also an income account'
      }
    })
  }
  return errors
}

/** The income accounts with no account error: what an expense account must describe to share (FR-013). */
function incomeIds(entries: readonly { accountId: string }[], errors: Record<string, string>): Set<string> {
  return new Set(
    entries
      .filter((_, index) => errors[`incomeAccounts[${index}].accountId`] === undefined)
      .map(({ accountId }) => accountId.toLowerCase()),
  )
}

function accountErrors(
  entries: readonly { accountId: string }[],
  list: string,
  errors: Record<string, string>,
) {
  const seen = new Set<string>()
  entries.forEach(({ accountId }, index) => {
    const id = accountId.toLowerCase()
    const message = id === ''
      ? 'Choose an account or remove this entry'
      : !ID.test(id) || id === EMPTY_ID
        ? 'Choose one of your accounts'
        : seen.has(id)
          ? 'This account is already in the list'
          : undefined
    if (message) {
      errors[`${list}[${index}].accountId`] = message
    } else {
      seen.add(id)
    }
  })
}

function descriptionErrors(descriptions: readonly string[], listKey: string): Record<string, string> {
  if (descriptions.length > MAX_DESCRIPTIONS) {
    return { [listKey]: 'Add up to 5 descriptions per account' }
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
      errors[`${listKey}[${index}]`] = message
    } else {
      keys.add(nameKey(trimmed))
    }
  })
  return errors
}

/** Why a description cannot join an account's list; undefined when it can. */
export function newDescriptionError(description: string, descriptions: readonly string[]): string | undefined {
  const errors = descriptionErrors([...descriptions, description], 'list')
  return errors.list ?? errors[`list[${descriptions.length}]`]
}

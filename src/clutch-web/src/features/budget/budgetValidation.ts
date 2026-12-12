import { trimLikeServer } from '@/lib/serverText'

const MAXIMUM = 999_999_999_999.99

export const BUDGET_AMOUNT_REQUIRED = 'Enter a budget amount.'
export const BUDGET_AMOUNT_NEGATIVE = 'Enter a budget of 0 or more.'
export const BUDGET_AMOUNT_DECIMALS = 'Enter a budget with at most 2 decimal places.'
export const BUDGET_AMOUNT_MAXIMUM = 'Enter a budget up to 999,999,999,999.99.'

/**
 * The budget amount rules, as `BudgetAmountValidator` applies them on the server (SEC-004): the
 * message for an amount that cannot be saved, or undefined when it can. Both read `budgetAmountSamples.json`.
 */
export function validateBudgetAmount(text: string | null | undefined): string | undefined {
  const trimmed = trimLikeServer(text ?? '')
  if (!/^[+-]?(\d+(\.\d*)?|\.\d+)$/.test(trimmed)) {
    return BUDGET_AMOUNT_REQUIRED
  }
  // The digits decide, as a tiny number reads as zero.
  if (trimmed.startsWith('-') && /[1-9]/.test(trimmed)) {
    return BUDGET_AMOUNT_NEGATIVE
  }
  const fraction = trimmed.split('.')[1] ?? ''
  if (fraction.replace(/0+$/, '').length > 2) {
    return BUDGET_AMOUNT_DECIMALS
  }
  return Number(trimmed) > MAXIMUM ? BUDGET_AMOUNT_MAXIMUM : undefined
}

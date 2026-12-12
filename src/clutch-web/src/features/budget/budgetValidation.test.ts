import { describe, expect, it } from 'vitest'
import samples from '@/test/budgetAmountSamples.json'
import { validateBudgetAmount } from './budgetValidation'

describe('validateBudgetAmount', () => {
  // The server compares amounts the same way (BudgetAmountValidatorTests).
  it.each(samples)('judges $name as the server does', ({ input, error }) => {
    expect(validateBudgetAmount(input)).toBe(error ?? undefined)
  })
})

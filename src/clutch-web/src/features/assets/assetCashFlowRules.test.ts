import { describe, expect, it } from 'vitest'
import samples from '@/test/assetCashFlowRuleSamples.json'
import { cashFlowRuleErrors, newDescriptionError } from './assetCashFlowRules'

describe('cash flow rules', () => {
  // The server runs the same samples (AssetValidatorTests).
  it.each(samples)('gives $errors for $incomeAccounts and $expenseAccounts',
    ({ incomeAccounts, expenseAccounts, errors }) => {
      expect(cashFlowRuleErrors({ incomeAccounts, expenseAccounts })).toEqual(errors)
    })

  it('judges a new description against its account\'s list', () => {
    expect(newDescriptionError('Bond', ['Rent'])).toBeUndefined()
    expect(newDescriptionError(' RENT ', ['Rent'])).toBe('This description is already in the list')
    expect(newDescriptionError('Sixth', ['a', 'b', 'c', 'd', 'e'])).toBe('Add up to 5 descriptions per account')
  })
})

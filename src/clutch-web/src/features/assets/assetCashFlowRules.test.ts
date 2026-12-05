import { describe, expect, it } from 'vitest'
import samples from '@/test/assetIncomeDescriptionSamples.json'
import { incomeDescriptionErrors, newDescriptionError } from './assetCashFlowRules'

describe('income description rules', () => {
  // The server runs the same samples (AssetValidatorTests).
  it.each(samples)('gives $errors for $descriptions', ({ descriptions, errors }) => {
    expect(incomeDescriptionErrors(descriptions)).toEqual(errors)
  })

  it('judges a new entry against the list', () => {
    expect(newDescriptionError('Bond', ['Rent'])).toBeUndefined()
    expect(newDescriptionError(' RENT ', ['Rent'])).toBe('This description is already in the list')
    expect(newDescriptionError('One more', Array.from({ length: 20 }, (_, index) => `T${index}`)))
      .toBe('Add up to 20 descriptions')
  })
})

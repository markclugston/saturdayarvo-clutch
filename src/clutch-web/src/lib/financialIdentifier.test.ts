import { describe, expect, it } from 'vitest'
import samples from '@/test/financialIdentifierSamples.json'
import { containsFinancialIdentifier } from './financialIdentifier'

// The server copy of the rule runs the same samples (AccountDescriptionValidatorTests).
describe('containsFinancialIdentifier', () => {
  it.each(samples)('gives $containsIdentifier for $text', ({ text, containsIdentifier }) => {
    expect(containsFinancialIdentifier(text)).toBe(containsIdentifier)
  })
})

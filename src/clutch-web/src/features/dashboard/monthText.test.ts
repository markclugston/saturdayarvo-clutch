import { describe, expect, it } from 'vitest'
import { asOfText, monthText } from './monthText'

describe('monthText', () => {
  it('names the month and year', () => {
    expect(monthText('2026-11')).toBe('Nov 2026')
  })
})

describe('asOfText', () => {
  it.each([
    ['2026-01', 'As of 31 Jan 2026'],
    ['2026-02', 'As of 28 Feb 2026'],
    ['2024-02', 'As of 29 Feb 2024'],
    ['2100-02', 'As of 28 Feb 2100'],
    ['2000-02', 'As of 29 Feb 2000'],
    ['2026-04', 'As of 30 Apr 2026'],
    ['2026-11', 'As of 30 Nov 2026'],
    ['2026-12', 'As of 31 Dec 2026'],
  ])('gives the last day of %s', (month, expected) => {
    expect(asOfText(month)).toBe(expected)
  })
})

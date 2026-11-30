import { describe, expect, it } from 'vitest'
import samples from '@/test/categoryNameSamples.json'
import { nameKey } from './nameKey'

describe('nameKey', () => {
  // The server runs the same samples (NameKeyTests.cs).
  it.each(samples)('compares $left with $right as the server does', ({ left, right, same }) => {
    expect(nameKey(left) === nameKey(right)).toBe(same)
  })

  it('keeps the length of a name', () => {
    expect(nameKey('Straße ﬁ ᾳ 🍕')).toHaveLength('Straße ﬁ ᾳ 🍕'.length)
  })
})

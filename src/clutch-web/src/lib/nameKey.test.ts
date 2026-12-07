import { describe, expect, it } from 'vitest'
import samples from '@/test/categoryNameSamples.json'
import capitals from './nameKeyCapitals.json'
import { nameKey } from './nameKey'

describe('nameKey', () => {
  // The server runs the same samples (NameKeyTests.cs).
  it.each(samples)('compares $left with $right as the server does', ({ left, right, same }) => {
    expect(nameKey(left) === nameKey(right)).toBe(same)
  })

  it('keeps the length of a name', () => {
    expect(nameKey('Straße ﬁ ᾳ 🍕')).toHaveLength('Straße ﬁ ᾳ 🍕'.length)
  })

  // The pinned table is the whole rule, so no browser's own casing changes a key.
  it('keys every character to its pinned capital or itself', () => {
    const capitalOf = new Map(capitals.map(([letter, capital]) => [letter, capital]))
    const wrong: string[] = []
    for (let code = 0; code <= 0x10ffff; code++) {
      if (code >= 0xd800 && code <= 0xdfff) {
        continue
      }
      const expected = String.fromCodePoint(capitalOf.get(code) ?? code)
      if (nameKey(String.fromCodePoint(code)) !== expected) {
        wrong.push(`U+${code.toString(16).toUpperCase()}`)
      }
    }
    expect(wrong).toEqual([])
  })

  it.each([0x131, 0x17f, 0x19b, 0x264, 0x1c8a, 0xa7cd, 0xa7db, 0x10d70, 0x16ed8])(
    'leaves U+%s without a pinned capital as typed',
    (code) => {
      const letter = String.fromCodePoint(code)
      expect(nameKey(letter)).toBe(letter)
    },
  )
})

import { describe, expect, it } from 'vitest'
import samples from '@/test/categoryNameSamples.json'
import { siblingNames, validateCategoryName } from './categoryNameValidation'

const invalid = 'Enter a name of 1 to 100 characters'
const duplicate = 'Another item in the same place already has this name'

describe('validateCategoryName', () => {
  it.each(['', '   ', '\t', '\u0085', 'a'.repeat(101), ` ${'a'.repeat(101)} `])(
    'rejects the name %j', (name) => {
      expect(validateCategoryName(name, [])).toBe(invalid)
    })

  it.each(['a', 'a'.repeat(100), `  ${'a'.repeat(100)}  `, 'Takeaway', '﻿'])('accepts the name %j', (name) => {
    expect(validateCategoryName(name, ['Groceries'])).toBeUndefined()
  })

  it.each(['Groceries', 'groceries', '  GROCERIES  '])('rejects the sibling duplicate %j', (name) => {
    expect(validateCategoryName(name, ['Dining', 'Groceries'])).toBe(duplicate)
  })

  // The server compares names the same way (CategoryNodeTests, unit).
  it.each(samples)('compares $left with $right as the server does', ({ left, right, same }) => {
    expect(validateCategoryName(left, [right])).toBe(same ? duplicate : undefined)
  })
})

describe('siblingNames', () => {
  const nodes = [
    { id: 'g1', parentId: null, name: 'Food', depth: 0 },
    { id: 'c1', parentId: 'g1', name: 'Groceries', depth: 1 },
    { id: 'c2', parentId: 'g1', name: 'Dining', depth: 1 },
    { id: 'g2', parentId: null, name: 'Home', depth: 0 },
  ]

  it('lists the names under one parent', () => {
    expect(siblingNames(nodes, 'g1')).toEqual(['Groceries', 'Dining'])
    expect(siblingNames(nodes, null)).toEqual(['Food', 'Home'])
  })

  it('leaves out the item being renamed', () => {
    expect(siblingNames(nodes, 'g1', 'c1')).toEqual(['Dining'])
  })
})

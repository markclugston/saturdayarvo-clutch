import { describe, expect, it } from 'vitest'
import {
  emptyCsvFileConfigurationFields,
  fieldsFromMapping,
  isSameConfiguration,
  isStepTwoComplete,
  otherConfigurationNames,
  toImportMapping,
  validateCsvFileConfiguration,
  type CsvFileConfigurationFields,
} from './csvFileConfigurationValidation'

const context = {
  headerCount: 5,
  numberFormats: ['dot-decimal-comma-grouping'],
  existingNames: ['Bankwest', 'My Bank'],
}

const signed: CsvFileConfigurationFields = {
  ...emptyCsvFileConfigurationFields,
  configurationName: 'New Bank',
  dateColumn: '0',
  descriptionColumn: '1',
  dateFormat: 'yyyy-MM-dd',
  amountMode: 'Signed',
  signedAmountColumn: '2',
  incomingSign: 'Positive',
  numberFormat: 'dot-decimal-comma-grouping',
}

const directional: CsvFileConfigurationFields = {
  ...signed,
  amountMode: 'AmountWithDirection',
  amountColumn: '2',
  directionColumn: '3',
  incomingDirectionValue: 'CR',
  outgoingDirectionValue: 'DR',
}

const identifier = 'Do not include account or card numbers.'

describe('validateCsvFileConfiguration', () => {
  it.each([signed, directional])('accepts a complete configuration', (fields) => {
    expect(validateCsvFileConfiguration(fields, context)).toEqual({})
  })

  it('requires every value a blank panel lacks', () => {
    expect(validateCsvFileConfiguration(emptyCsvFileConfigurationFields, context)).toEqual({
      configurationName: 'Enter a configuration name.',
      dateColumn: 'Select the transaction date column.',
      descriptionColumn: 'Select the description column.',
      dateFormat: 'Select a date format.',
      amountMode: 'Select an amount mapping.',
      numberFormat: 'Select the number format used in this file.',
    })
  })

  it.each([
    ['   ', 'Enter a configuration name.'],
    ['a'.repeat(101), 'Use 100 characters or fewer.'],
    ['Account number 12345678', identifier],
    ['acct no. 123 456', identifier],
    ['BSB 062-000', identifier],
    ['4111 1111 1111 1111', identifier],
    ['Card no 5500-0000-0000-0004', identifier],
    ['378282246310005', identifier],
    ['2221000000000009', identifier],
    ['bankwest', 'A configuration with this name already exists. Enter a different name.'],
    ['  MY BANK ', 'A configuration with this name already exists. Enter a different name.'],
    ['\u0085My Bank\u0085', 'A configuration with this name already exists. Enter a different name.'],
    ['\u0085', 'Enter a configuration name.'],
  ])('rejects the name %j', (configurationName, message) => {
    expect(validateCsvFileConfiguration({ ...signed, configurationName }, context))
      .toEqual({ configurationName: message })
  })

  it.each([`  ${'a'.repeat(100)}  `, 'Everyday account 2026', 'Account 12345', '1234567890123456', 'x4111111111111111'])(
    'accepts the name %j', (configurationName) => {
      expect(validateCsvFileConfiguration({ ...signed, configurationName }, context)).toEqual({})
    })

  it.each([
    ['Straße', 'Strasse'],
    ['Café Bank', 'Cafe Bank'],
    ['Bank 🏦', 'Bank 💰'],
    ['﻿My Bank', 'My Bank'],
  ])('accepts %j beside %j, which differs by more than letter case', (configurationName, other) => {
    expect(validateCsvFileConfiguration(
      { ...signed, configurationName }, { ...context, existingNames: [other] })).toEqual({})
  })

  it.each([
    ['', 'Enter a direction value.'],
    ['  ', 'Enter a direction value.'],
    ['c'.repeat(101), 'Use 100 characters or fewer.'],
    ['4111111111111111', identifier],
    ['Account 12345678', identifier],
    ['CR', 'Use different values for incoming and outgoing.'],
  ])('rejects the outgoing direction value %j', (outgoingDirectionValue, message) => {
    expect(validateCsvFileConfiguration({ ...directional, outgoingDirectionValue }, context))
      .toEqual({ outgoingDirectionValue: message })
  })

  it('checks only the values of the chosen amount mode', () => {
    expect(validateCsvFileConfiguration(
      { ...signed, amountMode: 'SeparateIncomingOutgoing' }, context,
    )).toEqual({ incomingAmountColumn: 'Select a column.', outgoingAmountColumn: 'Select a column.' })
  })

  it('rejects a column used twice on the later field', () => {
    expect(validateCsvFileConfiguration({ ...signed, descriptionColumn: '0', balanceColumn: '2' }, context))
      .toEqual({
        descriptionColumn: 'Each column can be used only once.',
        balanceColumn: 'Each column can be used only once.',
      })
  })

  it('rejects columns beyond the file header once it is known', () => {
    const beyond = { ...signed, balanceColumn: '5' }

    expect(validateCsvFileConfiguration(beyond, context)).toEqual({
      balanceColumn: 'Select a column that is in the file.',
    })
    expect(validateCsvFileConfiguration(beyond, { ...context, headerCount: null })).toEqual({})
  })

  it('rejects a number format the account currency does not support', () => {
    expect(validateCsvFileConfiguration({ ...signed, numberFormat: 'other' }, context)).toEqual({
      numberFormat: 'Select a number format supported by the account currency.',
    })
  })

  it('rejects an unsupported date format', () => {
    expect(validateCsvFileConfiguration({ ...signed, dateFormat: 'yy' }, context)).toEqual({
      dateFormat: 'Select a date format.',
    })
  })
})

const separate: CsvFileConfigurationFields = {
  ...signed,
  amountMode: 'SeparateIncomingOutgoing',
  signedAmountColumn: '',
  incomingSign: '',
  incomingAmountColumn: '2',
  outgoingAmountColumn: '3',
}

describe('isStepTwoComplete', () => {
  it.each([signed, separate, directional, { ...signed, balanceColumn: '3' }])(
    'is complete with a name and every value of the amount layout', (fields) => {
      expect(isStepTwoComplete(fields)).toBe(true)
    })

  it.each([
    [signed, ['configurationName', 'dateColumn', 'descriptionColumn', 'dateFormat', 'amountMode',
      'signedAmountColumn', 'incomingSign', 'numberFormat']],
    [separate, ['incomingAmountColumn', 'outgoingAmountColumn']],
    [directional, ['amountColumn', 'directionColumn', 'incomingDirectionValue', 'outgoingDirectionValue']],
  ] as const)('is incomplete without any one required value', (fields, required) => {
    for (const name of required) {
      expect(isStepTwoComplete({ ...fields, [name]: '' }), name).toBe(false)
    }
  })

  it.each(['configurationName', 'incomingDirectionValue', 'outgoingDirectionValue'] as const)(
    'treats a %s of spaces as blank', (name) => {
      expect(isStepTwoComplete({ ...directional, [name]: '   ' })).toBe(false)
    })

  it('does not require the balance column or the values of another layout', () => {
    expect(isStepTwoComplete({ ...separate, balanceColumn: '', amountColumn: '' })).toBe(true)
  })

  it('judges completeness only, leaving the rules to validation', () => {
    expect(isStepTwoComplete({ ...signed, configurationName: 'bankwest', descriptionColumn: '0' })).toBe(true)
  })
})

describe('isSameConfiguration', () => {
  it.each([signed, separate, directional])('is the same with equal values', (fields) => {
    expect(isSameConfiguration({ ...fields }, fields)).toBe(true)
  })

  it('ignores spaces around the name but not its letter case', () => {
    expect(isSameConfiguration({ ...signed, configurationName: '  New Bank ' }, signed)).toBe(true)
    expect(isSameConfiguration({ ...signed, configurationName: 'new bank' }, signed)).toBe(false)
    expect(isSameConfiguration({ ...signed, configurationName: '' }, signed)).toBe(false)
  })

  it.each([
    [signed, 'dateColumn', '4'],
    [signed, 'descriptionColumn', '4'],
    [signed, 'dateFormat', 'dd/MM/yyyy'],
    [signed, 'amountMode', 'SeparateIncomingOutgoing'],
    [signed, 'signedAmountColumn', '4'],
    [signed, 'incomingSign', 'Negative'],
    [signed, 'balanceColumn', '4'],
    [signed, 'numberFormat', 'other'],
    [separate, 'incomingAmountColumn', '4'],
    [separate, 'outgoingAmountColumn', '4'],
    [directional, 'amountColumn', '4'],
    [directional, 'directionColumn', '4'],
    [directional, 'incomingDirectionValue', 'CR '],
    [directional, 'outgoingDirectionValue', 'Debit'],
  ] as const)('differs when a value of the layout changes', (fields, name, value) => {
    expect(isSameConfiguration({ ...fields, [name]: value }, fields)).toBe(false)
  })

  it('ignores a value the chosen layout hides, which is never saved', () => {
    expect(isSameConfiguration({ ...signed, incomingAmountColumn: '4', amountColumn: '4' }, signed)).toBe(true)
    expect(isSameConfiguration({ ...separate, incomingSign: 'Positive' }, separate)).toBe(true)
  })
})

describe('otherConfigurationNames', () => {
  const configurations = [
    { id: 'system', name: 'Bankwest', isSystem: true },
    { id: 'mine', name: 'My Bank', isSystem: false },
    { id: 'other', name: 'Other Bank', isSystem: false },
  ]

  it('excludes only the user configuration being updated', () => {
    expect(otherConfigurationNames(configurations, 'mine')).toEqual(['Bankwest', 'Other Bank'])
  })

  it.each(['system', null])('reserves every name when changing %s', (selectedId) => {
    expect(otherConfigurationNames(configurations, selectedId)).toEqual(['Bankwest', 'My Bank', 'Other Bank'])
  })

  it('lets a user configuration change its own name’s case', () => {
    const own = { ...signed, configurationName: '  MY BANK ' }

    expect(validateCsvFileConfiguration(own, {
      ...context, existingNames: otherConfigurationNames(configurations, 'mine'),
    })).toEqual({})
  })
})

describe('mapping conversion', () => {
  it('sends only the values of the chosen amount mode and an optional balance', () => {
    expect(toImportMapping({ ...directional, signedAmountColumn: '4', incomingSign: 'Positive' })).toEqual({
      dateColumn: 0,
      descriptionColumn: 1,
      dateFormat: 'yyyy-MM-dd',
      amountMode: 'AmountWithDirection',
      numberFormat: 'dot-decimal-comma-grouping',
      amountColumn: 2,
      directionColumn: 3,
      incomingDirectionValue: 'CR',
      outgoingDirectionValue: 'DR',
    })
    expect(toImportMapping({ ...signed, balanceColumn: '3' })).toMatchObject({ balanceColumn: 3 })
    expect(toImportMapping(signed)).not.toHaveProperty('balanceColumn')
  })

  it('fills the fields from a saved mapping and its name', () => {
    const fields = fieldsFromMapping(
      { ...toImportMapping({ ...signed, balanceColumn: '3' }), amountColumn: null },
      context.numberFormats,
      'Saved Bank',
    )

    expect(fields).toEqual({ ...signed, configurationName: 'Saved Bank', balanceColumn: '3' })
  })

  it('leaves an unsupported number format unselected', () => {
    expect(fieldsFromMapping(toImportMapping(signed), ['other']).numberFormat).toBe('')
  })

  it('is blank without a configuration', () => {
    expect(fieldsFromMapping(null, context.numberFormats)).toEqual(emptyCsvFileConfigurationFields)
    expect(emptyCsvFileConfigurationFields).toMatchObject({ configurationName: '', amountMode: '' })
  })

  it('fills only the name of a configuration whose values cannot be read', () => {
    expect(fieldsFromMapping(null, context.numberFormats, 'Old Bank'))
      .toEqual({ ...emptyCsvFileConfigurationFields, configurationName: 'Old Bank' })
  })
})

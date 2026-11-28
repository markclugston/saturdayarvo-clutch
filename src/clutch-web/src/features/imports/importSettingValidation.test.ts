import { describe, expect, it } from 'vitest'
import {
  emptyImportSettingFields,
  fieldsFromMapping,
  toImportMapping,
  validateImportSetting,
  type ImportSettingFields,
} from './importSettingValidation'

const context = {
  headerCount: 5,
  numberFormats: ['dot-decimal-comma-grouping'],
  existingNames: ['Bankwest', 'My Bank'],
}

const signed: ImportSettingFields = {
  ...emptyImportSettingFields,
  settingName: 'New Bank',
  dateColumn: '0',
  descriptionColumn: '1',
  dateFormat: 'yyyy-MM-dd',
  signedAmountColumn: '2',
  incomingSign: 'Positive',
  numberFormat: 'dot-decimal-comma-grouping',
}

const directional: ImportSettingFields = {
  ...signed,
  amountMode: 'AmountWithDirection',
  amountColumn: '2',
  directionColumn: '3',
  incomingDirectionValue: 'CR',
  outgoingDirectionValue: 'DR',
}

const identifier = 'Do not include account or card numbers.'

describe('validateImportSetting', () => {
  it.each([signed, directional])('accepts complete settings', (fields) => {
    expect(validateImportSetting(fields, context)).toEqual({})
  })

  it('requires every value a blank form lacks', () => {
    expect(validateImportSetting(emptyImportSettingFields, context)).toEqual({
      settingName: 'Enter a setting name.',
      dateColumn: 'Select the transaction date column.',
      descriptionColumn: 'Select the description column.',
      dateFormat: 'Select a date format.',
      signedAmountColumn: 'Select a column.',
      incomingSign: 'Select which amounts are incoming.',
      numberFormat: 'Select the number format used in this file.',
    })
  })

  it.each([
    ['   ', 'Enter a setting name.'],
    ['a'.repeat(101), 'Use 100 characters or fewer.'],
    ['Account number 12345678', identifier],
    ['acct no. 123 456', identifier],
    ['BSB 062-000', identifier],
    ['4111 1111 1111 1111', identifier],
    ['Card no 5500-0000-0000-0004', identifier],
    ['378282246310005', identifier],
    ['2221000000000009', identifier],
    ['bankwest', 'A setting with this name already exists. Enter a different name.'],
    ['  MY BANK ', 'A setting with this name already exists. Enter a different name.'],
  ])('rejects the name %j', (settingName, message) => {
    expect(validateImportSetting({ ...signed, settingName }, context)).toEqual({ settingName: message })
  })

  it.each([`  ${'a'.repeat(100)}  `, 'Everyday account 2026', 'Account 12345', '1234567890123456', 'x4111111111111111'])(
    'accepts the name %j', (settingName) => {
      expect(validateImportSetting({ ...signed, settingName }, context)).toEqual({})
    })

  it.each([
    ['', 'Enter a direction value.'],
    ['  ', 'Enter a direction value.'],
    ['c'.repeat(101), 'Use 100 characters or fewer.'],
    ['4111111111111111', identifier],
    ['Account 12345678', identifier],
    ['CR', 'Use different values for incoming and outgoing.'],
  ])('rejects the outgoing direction value %j', (outgoingDirectionValue, message) => {
    expect(validateImportSetting({ ...directional, outgoingDirectionValue }, context))
      .toEqual({ outgoingDirectionValue: message })
  })

  it('checks only the values of the chosen amount mode', () => {
    expect(validateImportSetting(
      { ...signed, amountMode: 'SeparateIncomingOutgoing' }, context,
    )).toEqual({ incomingAmountColumn: 'Select a column.', outgoingAmountColumn: 'Select a column.' })
  })

  it('rejects a column used twice on the later field', () => {
    expect(validateImportSetting({ ...signed, descriptionColumn: '0', balanceColumn: '2' }, context)).toEqual({
      descriptionColumn: 'Each column can be used only once.',
      balanceColumn: 'Each column can be used only once.',
    })
  })

  it('rejects columns beyond the file header once it is known', () => {
    const beyond = { ...signed, balanceColumn: '5' }

    expect(validateImportSetting(beyond, context)).toEqual({
      balanceColumn: 'Select a column that is in the file.',
    })
    expect(validateImportSetting(beyond, { ...context, headerCount: null })).toEqual({})
  })

  it('rejects a number format the account currency does not support', () => {
    expect(validateImportSetting({ ...signed, numberFormat: 'other' }, context)).toEqual({
      numberFormat: 'Select a number format supported by the account currency.',
    })
  })

  it('rejects an unsupported date format', () => {
    expect(validateImportSetting({ ...signed, dateFormat: 'yy' }, context)).toEqual({
      dateFormat: 'Select a date format.',
    })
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

  it('fills the fields from a saved mapping and leaves the name blank', () => {
    const fields = fieldsFromMapping(
      { ...toImportMapping({ ...signed, balanceColumn: '3' }), amountColumn: null },
      context.numberFormats,
    )

    expect(fields).toEqual({ ...signed, settingName: '', balanceColumn: '3' })
  })

  it('leaves an unsupported number format unselected', () => {
    expect(fieldsFromMapping(toImportMapping(signed), ['other']).numberFormat).toBe('')
  })

  it('starts blank without a mapping', () => {
    expect(fieldsFromMapping(null, context.numberFormats)).toEqual(emptyImportSettingFields)
  })
})

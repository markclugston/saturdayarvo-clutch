import { describe, expect, it } from 'vitest'
import {
  currentInterestRate,
  draftToInput,
  draftsEqual,
  emptyDraft,
  formatDisplayDate,
  mapServerErrors,
  mortgageToDraft,
  newRow,
  canEditDisbursalDate,
  openingRowKey,
  rateChangeInputs,
  scheduleInputs,
  validateDraft,
  validateNewRateChange,
  type LoanDraft,
} from './loanDraft'

const today = '2025-06-15'

describe('currentInterestRate', () => {
  it('is the rate with the latest Effective Date on or before today, ignoring future changes', () => {
    const rows = [newRow('5', '2020-01-01'), newRow('6', '2024-01-01'), newRow('7', '2030-01-01')]
    expect(currentInterestRate(rows, today)).toBe('6')
  })

  it('counts a change effective today', () => {
    const rows = [newRow('5', '2020-01-01'), newRow('6.5', today)]
    expect(currentInterestRate(rows, today)).toBe('6.5')
  })

  it('does not depend on row order', () => {
    const rows = [newRow('6', '2024-01-01'), newRow('7', '2030-01-01'), newRow('5', '2020-01-01')]
    expect(currentInterestRate(rows, today)).toBe('6')
  })

  it('ignores rows with an unparseable rate or date', () => {
    const rows = [newRow('5', '2020-01-01'), newRow('abc', '2024-01-01'), newRow('9', '2024-13-01'), newRow('', '')]
    expect(currentInterestRate(rows, today)).toBe('5')
  })

  it('is null when no change is effective on or before today', () => {
    expect(currentInterestRate([], today)).toBeNull()
    expect(currentInterestRate([newRow('7', '2030-01-01')], today)).toBeNull()
  })
})

describe('Duration validation', () => {
  // The form cannot type these (WEB-001), so the rule is checked here.
  it.each(['', '0', '1.5', '-1', 'abc'])('refuses %j', (duration) => {
    expect(validateDraft({ ...emptyDraft(), duration }, today).duration).toBe('Enter a whole number of 1 or more')
  })
})

describe('mortgage name validation', () => {
  const nameError = (name: string, others: string[]) =>
    validateDraft({ ...emptyDraft(), name }, today, others).name
  const duplicate = 'A mortgage with this name already exists'

  it.each([
    ['Home', 'Home'],
    ['HOME', 'Home'],
    ['  home  ', 'Home'],
    ['\u0085Home\u0085', 'Home'],
    ['straße', 'STRAßE'],
  ])('refuses %j beside %j', (name, other) => {
    expect(nameError(name, ['Holiday house', other])).toBe(duplicate)
  })

  it.each([
    ['Straße', 'Strasse'],
    ['Café', 'Cafe'],
    ['Home 🏠', 'Home 🏡'],
    // White space to JavaScript but not to the server, so part of the name.
    ['﻿Home', 'Home'],
  ])('accepts %j beside %j', (name, other) => {
    expect(nameError(name, [other])).toBeUndefined()
  })

  it('judges blank and length as the server trims', () => {
    expect(nameError('\u0085', [])).toBe('Enter a name')
    expect(nameError(`\u0085${'a'.repeat(100)}`, [])).toBeUndefined()
    expect(draftToInput({ ...emptyDraft(), name: '\u0085Home ' }).input.name).toBe('Home')
  })
})

describe('formatDisplayDate', () => {
  it('formats as day, short month and year without a UTC day shift', () => {
    expect(formatDisplayDate('2025-01-01')).toBe('1 Jan 2025')
    expect(formatDisplayDate('2025-12-31')).toBe('31 Dec 2025')
  })
})

describe('validateNewRateChange', () => {
  function draft(rows = [newRow('5.25', '2000-01-01')]): LoanDraft {
    return {
      ...emptyDraft(),
      name: 'Home',
      openingBalance: '500000',
      duration: '120',
      disbursalDate: '2000-01-01',
      paymentFrequency: 'Monthly',
      rows,
    }
  }

  it.each([
    ['rate above 100', '100.5', '2001-01-01', { newInterestRate: 'Enter an interest rate from 0 to 100' }],
    ['negative rate', '-1', '2001-01-01', { newInterestRate: 'Enter an interest rate from 0 to 100' }],
    ['3 decimal places', '5.005', '2001-01-01', { newInterestRate: 'Enter an interest rate with up to 2 decimal places' }],
    ['missing rate', '', '2001-01-01', { newInterestRate: 'Enter an interest rate' }],
    ['invalid date', '5', '', { effectiveDate: 'Enter a valid date' }],
    ['both empty', '', '', { newInterestRate: 'Enter an interest rate', effectiveDate: 'Enter a valid date' }],
    ['date before disbursal', '5', '1999-12-01', { effectiveDate: 'Choose a date from 1 Jan 2000 to 1 Jan 2010' }],
    ['date after final repayment', '5', '2010-01-02', { effectiveDate: 'Choose a date from 1 Jan 2000 to 1 Jan 2010' }],
    ['duplicate date', '6', '2000-01-01', { effectiveDate: 'This effective date is already used' }],
  ])('%s is refused with the 016 message', (_label, rate, date, expected) => {
    expect(validateNewRateChange(draft(), rate, date, today)).toEqual(expected)
  })

  it('accepts a valid change', () => {
    expect(validateNewRateChange(draft(), '6', '2001-01-01', today)).toEqual({})
  })

  it('does not check the opening rate', () => {
    expect(validateNewRateChange(draft([]), '6', '2001-01-01', today)).toEqual({})
  })

  it('ignores problems on existing rows', () => {
    expect(validateNewRateChange(draft([newRow('101', '2000-01-01')]), '6', '2001-01-01', today)).toEqual({})
  })
})

// Same vectors as MortgageValidatorTests and the integration tests (022 FR-007, SC-006).
describe('final repayment date boundary (disbursal date plus Duration intervals)', () => {
  function header(overrides: Partial<LoanDraft>): LoanDraft {
    return {
      ...emptyDraft(),
      name: 'Home',
      openingBalance: '500000',
      duration: '360',
      disbursalDate: '2000-01-01',
      paymentFrequency: 'Monthly',
      rows: [newRow('5', overrides.disbursalDate ?? '2000-01-01')],
      ...overrides,
    }
  }

  it('accepts the Duration whose last payment is 31 Dec 9999 and refuses the next', () => {
    const lateToday = '9999-12-20'
    const weekly = { disbursalDate: '9999-12-10', paymentFrequency: 'Weekly' as const }

    expect(validateDraft(header({ ...weekly, duration: '3' }), lateToday)).toEqual({})
    expect(validateDraft(header({ ...weekly, duration: '4' }), lateToday).duration)
      .toBe('The final repayment date would be later than 31 Dec 9999')
  })

  it.each([
    ['2029-12-31', {}],
    ['2030-01-01', {}],
    ['2030-01-02', { effectiveDate: 'Choose a date from 1 Jan 2000 to 1 Jan 2030' }],
  ])('Effective Date %s against a 360 Monthly final repayment of 1 Jan 2030', (date, expected) => {
    expect(validateNewRateChange(header({}), '4', date, today)).toEqual(expected)
  })

  // 041 FR-007: 29 Jan 2050 is a Saturday, so the range ends on Monday 31 Jan 2050.
  const moved = { effectiveDate: 'Choose a date from 29 Jan 2020 to 31 Jan 2050' }
  it.each([
    ['2050-01-29', {}],
    ['2050-01-30', {}],
    ['2050-01-31', {}],
    ['2050-02-01', moved],
  ])('Effective Date %s against a final repayment moved from Saturday 29 Jan 2050', (date, expected) => {
    expect(validateNewRateChange(header({ disbursalDate: '2020-01-29' }), '4', date, today)).toEqual(expected)
  })

  it('gives a saved row past the moved final repayment date the same range message', () => {
    const draft = header({
      disbursalDate: '2020-01-29',
      rows: [newRow('5', '2020-01-29'), newRow('4', '2050-01-31'), newRow('3', '2050-02-01')],
    })

    expect(validateDraft(draft, today)).toEqual({ [`${draft.rows[2]?.key}.effectiveDate`]: moved.effectiveDate })
  })

  // 041 FR-007, FR-008: no 31 Apr 2025, so the final repayment rolls from Wednesday 30 Apr to Thursday 1 May 2025.
  it.each([
    ['2025-04-30', {}],
    ['2025-05-01', {}],
    ['2025-05-02', { effectiveDate: 'Choose a date from 31 Jan 2025 to 1 May 2025' }],
  ])('Effective Date %s against a final repayment rolled past the missing 31 Apr 2025', (date, expected) => {
    const draft = header({ disbursalDate: '2025-01-31', duration: '3' })
    expect(validateNewRateChange(draft, '4', date, today)).toEqual(expected)
  })
})

describe('accountId in the draft', () => {
  const mortgage = {
    id: '00000000-0000-4000-8000-000000000001',
    name: 'Home',
    openingBalance: 100,
    duration: 12,
    disbursalDate: '2000-01-01',
    paymentFrequency: 'Monthly' as const,
    interestRateChanges: [{ newInterestRate: 5, effectiveDate: '2000-01-01' }],
    version: 1,
  }
  const accountId = '11111111-1111-4111-8111-111111111111'

  it('is empty for a new draft and for a mortgage without an account', () => {
    expect(emptyDraft().accountId).toBe('')
    expect(mortgageToDraft(mortgage).accountId).toBe('')
    expect(mortgageToDraft({ ...mortgage, accountId: null }).accountId).toBe('')
  })

  it('is read from the saved mortgage', () => {
    expect(mortgageToDraft({ ...mortgage, accountId }).accountId).toBe(accountId)
  })

  it('takes part in the dirty comparison', () => {
    const saved = mortgageToDraft(mortgage)

    expect(draftsEqual(saved, { ...saved, accountId })).toBe(false)
    expect(draftsEqual(saved, { ...saved })).toBe(true)
  })

  it('maps to the input as the id, or null for none', () => {
    const saved = mortgageToDraft(mortgage)

    expect(draftToInput({ ...saved, accountId }).input.accountId).toBe(accountId)
    expect(draftToInput(saved).input.accountId).toBeNull()
  })

  it('keeps the server accountId error under its own key', () => {
    expect(mapServerErrors({ accountId: 'Choose one of your accounts' }, []))
      .toEqual({ accountId: 'Choose one of your accounts' })
  })
})

describe('openingRowKey', () => {
  it('is the key of the row dated on the Disbursal Date', () => {
    const opening = newRow('5', '2020-01-01')
    const draft = { ...emptyDraft(), disbursalDate: '2020-01-01', rows: [newRow('6', '2021-01-01'), opening] }
    expect(openingRowKey(draft)).toBe(opening.key)
  })

  it('is undefined with no matching row or an empty Disbursal Date', () => {
    expect(openingRowKey({ ...emptyDraft(), disbursalDate: '2020-01-01', rows: [newRow('6', '2021-01-01')] })).toBeUndefined()
    expect(openingRowKey({ ...emptyDraft(), rows: [newRow('6', '')] })).toBeUndefined()
  })
})

describe('canEditDisbursalDate', () => {
  it('is true only when there are no rows', () => {
    expect(canEditDisbursalDate(emptyDraft())).toBe(true)
    expect(canEditDisbursalDate({ ...emptyDraft(), rows: [newRow('5', '2020-01-01')] })).toBe(false)
  })
})

describe('scheduleInputs', () => {
  const valid = (): LoanDraft => ({
    ...emptyDraft(),
    name: 'Home',
    openingBalance: '500000.10',
    duration: '360',
    disbursalDate: '2024-01-01',
    paymentFrequency: 'Monthly',
    rows: [newRow('5.5', '2025-01-01'), newRow('6', '2024-01-01'), newRow('', '')],
  })

  it('builds inputs with cents parsed from the decimal string and rate changes sorted by date', () => {
    expect(scheduleInputs(valid(), today)).toEqual({
      openingBalanceCents: 50000010,
      disbursalDate: '2024-01-01',
      duration: 360,
      paymentFrequency: 'Monthly',
      rateChanges: [
        { annualRatePercent: 6, effectiveDate: '2024-01-01' },
        { annualRatePercent: 5.5, effectiveDate: '2025-01-01' },
      ],
    })
  })

  it.each([
    ['openingBalance', '0'],
    ['openingBalance', '1.234'],
    ['duration', '0'],
    ['duration', '1.5'],
    ['disbursalDate', ''],
    ['paymentFrequency', ''],
  ] as const)('is null when %s is %j', (field, value) => {
    expect(scheduleInputs({ ...valid(), [field]: value }, today)).toBeNull()
  })

  it('is null when a rate is out of range or the opening rate is missing', () => {
    expect(scheduleInputs({ ...valid(), rows: [newRow('101', '2024-01-01')] }, today)).toBeNull()
    expect(scheduleInputs({ ...valid(), rows: [newRow('5', '2025-01-01')] }, today)).toBeNull()
  })

  it('ignores an invalid Name', () => {
    expect(scheduleInputs({ ...valid(), name: '' }, today)).not.toBeNull()
  })

  describe('rateChangeInputs', () => {
    it('gives the sorted rate changes whatever the Name and Opening Balance hold', () => {
      expect(rateChangeInputs({ ...valid(), name: '', openingBalance: '' }, today)).toEqual([
        { annualRatePercent: 6, effectiveDate: '2024-01-01' },
        { annualRatePercent: 5.5, effectiveDate: '2025-01-01' },
      ])
    })

    it.each([
      ['duration', '0'],
      ['disbursalDate', ''],
      ['paymentFrequency', ''],
    ] as const)('is null when %s is %j', (field, value) => {
      expect(rateChangeInputs({ ...valid(), [field]: value }, today)).toBeNull()
    })

    it('is null when a rate is out of range or the opening rate is missing', () => {
      expect(rateChangeInputs({ ...valid(), rows: [newRow('101', '2024-01-01')] }, today)).toBeNull()
      expect(rateChangeInputs({ ...valid(), rows: [newRow('5', '2025-01-01')] }, today)).toBeNull()
    })
  })
})

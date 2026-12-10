import { describe, expect, it } from 'vitest'
import {
  AccountCsvFileConfigurationsSchema,
  AccountSchema,
  AssetInputSchema,
  ImportUploadLimitsSchema,
  AssetListSchema,
  AvailableBalanceItemSchema,
  BalanceSheetSchema,
  CashAtBankDeltaSchema,
  ConfirmImportResponseSchema,
  CurrencySchema,
  EditLeaseSchema,
  EditStatusSchema,
  ImportReviewSchema,
  InterestRateChangeSchema,
  MortgageInputSchema,
  MortgageResponseSchema,
  PeriodBalancesSchema,
  ProblemDetailsSchema,
} from './schemas'

describe('API schemas', () => {
  it('accepts a valid account response with an optional import timestamp', () => {
    const account = AccountSchema.parse({
      id: '550e8400-e29b-41d4-a716-446655440000',
      description: 'Everyday spending',
      currencyCode: 'AUD',
      lastSuccessfulImportAtUtc: null,
    })

    expect(account.currencyCode).toBe('AUD')
  })

  it('rejects malformed or unsupported account currency data', () => {
    const result = AccountSchema.safeParse({
      id: 'not-a-guid',
      description: 'Everyday spending',
      currencyCode: 'Australian dollars',
    })

    expect(result.success).toBe(false)
  })

  it('accepts standard ProblemDetails extension members', () => {
    const result = ProblemDetailsSchema.parse({
      status: 400,
      title: 'The request is invalid.',
      traceId: 'safe-correlation-value',
    })

    expect(result.status).toBe(400)
    expect(result.traceId).toBe('safe-correlation-value')
  })

  it.each(['2025-01-15T14:00:00Z', '2025-01-15T14:00:00+00:00'])(
    'accepts API timestamp %s across import responses',
    (timestamp) => {
      expect(AccountSchema.safeParse({
        id: '550e8400-e29b-41d4-a716-446655440000',
        description: 'Everyday spending',
        currencyCode: 'AUD',
        lastSuccessfulImportAtUtc: timestamp,
      }).success).toBe(true)
      expect(ImportReviewSchema.safeParse({
        id: '550e8400-e29b-41d4-a716-446655440002',
        accountId: '550e8400-e29b-41d4-a716-446655440000',
        currencyCode: 'AUD',
        rowCount: 1,
        importRowCount: 1,
        duplicateConfirmationRequired: false,
        expiresAtUtc: timestamp,
        configurationId: '6f0d8c0e-2b1a-4c55-9d53-0a6b4f0b7a11',
        rows: [{
          sourceRowNumber: 2,
          transactionDate: '2025-01-15',
          description: 'Market',
          amount: '10.6',
          direction: 'Outgoing',
          isPossibleDuplicate: false,
          isExcluded: false,
        }],
      }).success).toBe(true)
      expect(ConfirmImportResponseSchema.safeParse({
        importedCount: 1,
        completedAtUtc: timestamp,
      }).success).toBe(true)
    },
  )

  it('rejects import timestamps without a timezone', () => {
    expect(ConfirmImportResponseSchema.safeParse({
      importedCount: 1,
      completedAtUtc: '2025-01-15T14:00:00',
    }).success).toBe(false)
  })

  describe('import schemas with excluded rows', () => {
    const row = {
      sourceRowNumber: 2,
      transactionDate: '2025-01-15',
      description: 'Fuel AUTH HOLD',
      amount: '40',
      direction: 'Outgoing',
      isPossibleDuplicate: false,
      isExcluded: true,
    }
    const review = {
      id: '550e8400-e29b-41d4-a716-446655440002',
      accountId: '550e8400-e29b-41d4-a716-446655440000',
      currencyCode: 'AUD',
      rowCount: 1,
      importRowCount: 0,
      duplicateConfirmationRequired: false,
      expiresAtUtc: '2025-01-15T14:00:00Z',
      configurationId: '6f0d8c0e-2b1a-4c55-9d53-0a6b4f0b7a11',
      rows: [row],
    }

    it('keeps the configuration that the review used or saved', () => {
      expect(ImportReviewSchema.parse(review).configurationId).toBe(review.configurationId)
    })

    it.each([undefined, null, 'not-an-id'])('rejects the review configuration ID %s', (configurationId) => {
      expect(ImportReviewSchema.safeParse({ ...review, configurationId }).success).toBe(false)
    })

    it('keeps the server exclusion decision, with no rows left to import', () => {
      const parsed = ImportReviewSchema.parse(review)

      expect(parsed.importRowCount).toBe(0)
      expect(parsed.rows[0]!.isExcluded).toBe(true)
    })

    it.each([undefined, -1, 1.5, '1'])('rejects the import row count %s', (importRowCount) => {
      expect(ImportReviewSchema.safeParse({ ...review, importRowCount }).success).toBe(false)
    })

    it.each([undefined, 'true'])('rejects the row exclusion flag %s', (isExcluded) => {
      expect(ImportReviewSchema.safeParse({ ...review, rows: [{ ...row, isExcluded }] }).success).toBe(false)
    })

    it('accepts a confirmation that saved no transactions, but not a negative count', () => {
      const confirmation = { completedAtUtc: '2025-01-15T14:00:00Z' }

      expect(ConfirmImportResponseSchema.safeParse({ ...confirmation, importedCount: 0 }).success).toBe(true)
      expect(ConfirmImportResponseSchema.safeParse({ ...confirmation, importedCount: -1 }).success).toBe(false)
    })
  })

  describe('CSV file configurations', () => {
    const mapping = {
      dateColumn: 2,
      descriptionColumn: 3,
      dateFormat: 'dd/MM/yyyy',
      amountMode: 'SeparateIncomingOutgoing',
      signedAmountColumn: null,
      incomingAmountColumn: 6,
      outgoingAmountColumn: 5,
      amountColumn: null,
      directionColumn: null,
      incomingSign: null,
      incomingDirectionValue: null,
      outgoingDirectionValue: null,
      balanceColumn: 7,
    }
    const configuration = {
      id: '6f0d8c0e-2b1a-4c55-9d53-0a6b4f0b7a11',
      name: 'Bankwest',
      isSystem: true,
      version: 1,
      mapping,
    }

    it.each([
      { rememberedConfigurationId: null, configurations: [] },
      { rememberedConfigurationId: configuration.id, configurations: [configuration] },
      {
        rememberedConfigurationId: null,
        configurations: [{ ...configuration, isSystem: false, version: 7, mapping: null }],
      },
    ])('accepts the configuration list: %j', (response) => {
      expect(AccountCsvFileConfigurationsSchema.parse(response)).toEqual(response)
    })

    it.each([
      { configurations: [] },
      { rememberedConfigurationId: null },
      { rememberedConfigurationId: 'not-an-id', configurations: [] },
      { rememberedConfigurationId: null, configurations: [{ ...configuration, id: 'x' }] },
      { rememberedConfigurationId: null, configurations: [{ ...configuration, name: '' }] },
      { rememberedConfigurationId: null, configurations: [{ ...configuration, isSystem: undefined }] },
      { rememberedConfigurationId: null, configurations: [{ ...configuration, version: undefined }] },
      { rememberedConfigurationId: null, configurations: [{ ...configuration, version: 0 }] },
      { rememberedConfigurationId: null, configurations: [{ ...configuration, version: 1.5 }] },
      { rememberedConfigurationId: null, configurations: [{ ...configuration, mapping: { dateColumn: -1 } }] },
      { mapping },
    ])('rejects a malformed configuration list: %j', (response) => {
      expect(AccountCsvFileConfigurationsSchema.safeParse(response).success).toBe(false)
    })

    it('reads a confirmation without a settings-saved flag', () => {
      const confirmation = { importedCount: 1, completedAtUtc: '2025-01-15T14:00:00Z' }

      expect(ConfirmImportResponseSchema.parse({ ...confirmation, settingsSaved: true }))
        .toEqual(confirmation)
    })
  })

  describe('mortgage schemas', () => {
    const input = {
      name: 'Home loan',
      openingBalance: 500000.5,
      duration: 360,
      disbursalDate: '2000-01-01',
      paymentFrequency: 'Monthly',
      interestRateChanges: [{ newInterestRate: 5.25, effectiveDate: '2000-01-01' }],
    }

    it('accepts a valid mortgage and response with id and version', () => {
      expect(MortgageInputSchema.safeParse(input).success).toBe(true)
      expect(MortgageResponseSchema.safeParse({
        ...input,
        id: '550e8400-e29b-41d4-a716-446655440000',
        version: 1,
      }).success).toBe(true)
    })

    it('rejects an unknown frequency, bad date, and more than 60 changes', () => {
      expect(MortgageInputSchema.safeParse({ ...input, paymentFrequency: 'Daily' }).success).toBe(false)
      expect(MortgageInputSchema.safeParse({ ...input, disbursalDate: '01/01/2000' }).success).toBe(false)
      expect(InterestRateChangeSchema.safeParse({ newInterestRate: 101, effectiveDate: '2000-01-01' }).success)
        .toBe(false)
      const many = Array.from({ length: 61 }, () => ({ newInterestRate: 1, effectiveDate: '2000-01-01' }))
      expect(MortgageInputSchema.safeParse({ ...input, interestRateChanges: many }).success).toBe(false)
    })

    it('round-trips 999,999,999,999.99 exactly and rejects one cent more', () => {
      const parsed = MortgageInputSchema.parse(
        JSON.parse(JSON.stringify({ ...input, openingBalance: 999999999999.99 })),
      )
      expect(parsed.openingBalance).toBe(999999999999.99)
      expect(String(parsed.openingBalance)).toBe('999999999999.99')
      expect(MortgageInputSchema.safeParse({ ...input, openingBalance: 1000000000000 }).success).toBe(false)
    })
  })
})

describe('ImportUploadLimitsSchema', () => {
  const limits = { maxFileSizeBytes: 10485760, maxRowsPerImport: 10000 }

  it('reads the upload limits', () => {
    expect(ImportUploadLimitsSchema.parse(limits)).toEqual(limits)
  })

  it.each([
    {},
    { maxFileSizeBytes: 1 },
    { maxRowsPerImport: 1 },
    { ...limits, maxFileSizeBytes: 0 },
    { ...limits, maxFileSizeBytes: -1 },
    { ...limits, maxFileSizeBytes: 1.5 },
    { ...limits, maxRowsPerImport: 0 },
    { ...limits, maxRowsPerImport: '10' },
  ])('rejects %j', (value) => {
    expect(ImportUploadLimitsSchema.safeParse(value).success).toBe(false)
  })
})

describe('asset schemas', () => {
  const id = '550e8400-e29b-41d4-a716-446655440000'
  const input = (value: number) => ({
    name: 'House',
    description: null,
    currencyCode: 'AUD',
    valuations: [{ value, valuationDate: '2026-01-01' }],
  })

  it('round-trips the value cap exactly and rejects one cent more', () => {
    const parsed = AssetInputSchema.parse(input(999999999999.99))

    expect(JSON.stringify(parsed)).toContain('999999999999.99')
    expect(parsed.valuations[0]?.value.toFixed(2)).toBe('999999999999.99')
    expect(AssetInputSchema.safeParse(input(1000000000000)).success).toBe(false)
  })

  it('keeps a total beyond exact number range as the exact string', () => {
    const list = AssetListSchema.parse({
      assets: [],
      totals: [
        { currencyCode: 'USD', totalValue: '109999999999998900.01' },
        { currencyCode: 'JPY', totalValue: '5000' },
      ],
    })

    expect(list.totals.map((total) => total.totalValue)).toEqual(['109999999999998900.01', '5000'])
  })

  it('rejects a numeric total', () => {
    expect(AssetListSchema.safeParse({
      assets: [], totals: [{ currencyCode: 'AUD', totalValue: 5 }],
    }).success).toBe(false)
  })

  it('needs an asset currency on list items and inputs', () => {
    const item = {
      id, isSystem: false, name: 'House', description: null,
      latestValuation: { value: 1, valuationDate: '2026-01-01' },
    }

    expect(AssetListSchema.safeParse({ assets: [item], totals: [] }).success).toBe(false)
    expect(AssetListSchema.safeParse({ assets: [{ ...item, currencyCode: 'AUD' }], totals: [] }).success).toBe(true)
    expect(AssetInputSchema.safeParse({ ...input(1), currencyCode: '' }).success).toBe(false)
  })

  it('reads an edit lease with server timestamps', () => {
    expect(EditLeaseSchema.safeParse({
      editId: id,
      expiresAtUtc: '2026-11-27T12:05:00.1234567+00:00',
      serverTimeUtc: '2026-11-27T12:00:00.1234567+00:00',
      asset: { id, name: 'House', description: null, currencyCode: 'AUD', valuations: [],
        incomeAccounts: [], expenseAccounts: [] },
    }).success).toBe(true)
  })

  it('reads each edit status shape, with no end-eligibility flag', () => {
    const blocked = EditStatusSchema.parse({
      assetId: id,
      availability: 'Blocked',
      activeEdit: { id, expiresAtUtc: '2026-11-27T12:05:00+00:00' },
      watchedEdit: null,
    })
    expect(blocked.activeEdit).toEqual({ id, expiresAtUtc: '2026-11-27T12:05:00+00:00' })

    for (const state of ['Saved', 'Released', 'Expired', 'Unavailable']) {
      expect(EditStatusSchema.safeParse({
        assetId: id, availability: 'Available', activeEdit: null, watchedEdit: { id, state },
      }).success).toBe(true)
    }
    // An ended edit must say who ended it.
    expect(EditStatusSchema.safeParse({
      assetId: id, availability: 'Available', activeEdit: null, watchedEdit: { id, state: 'Ended' },
    }).success).toBe(false)
  })

  it('requires minor units on a currency', () => {
    expect(CurrencySchema.safeParse({
      code: 'JPY',
      name: 'Japanese Yen',
      amountFormats: [{
        id: 'dot', decimalSeparator: '.', groupSeparator: ',', reference: 'r', version: '1',
      }],
    }).success).toBe(false)
  })

  it.each(['1250.50', '0', '-12.50', '999999999999.99'])(
    'reads an available balance with the decimal string amount %s',
    (amount) => {
      const item = { id: '550e8400-e29b-41d4-a716-446655440000', balanceDate: '2026-11-01', amount }

      expect(AvailableBalanceItemSchema.parse(item)).toEqual(item)
    },
  )

  it.each([
    ['a number amount', { amount: 12.5 }],
    ['a formatted amount', { amount: '1,250.50' }],
    ['a partial amount', { amount: '-' }],
    ['a date and time', { balanceDate: '2026-11-01T00:00:00Z' }],
    ['an impossible date', { balanceDate: '2026-02-30' }],
    ['an id that is not a GUID', { id: 'entry-1' }],
  ])('rejects an available balance with %s', (_name, change) => {
    const item = { id: '550e8400-e29b-41d4-a716-446655440000', balanceDate: '2026-11-01', amount: '1.00' }

    expect(AvailableBalanceItemSchema.safeParse({ ...item, ...change }).success).toBe(false)
  })
})

// 042: payment totals are validated like the balances they arrive with (SEC-004).
describe('PeriodBalancesSchema payments', () => {
  const response = { currencyCode: 'AUD', periodCount: 3, balances: ['1000.00', null, '-1.00'] }

  it.each([
    [[]],
    [['2600.00', '0.00', '12']],
    [['0', '5.000']],
  ])('accepts %j', (payments) => {
    expect(PeriodBalancesSchema.parse({ ...response, payments }).payments).toEqual(payments)
  })

  it.each([
    ['missing', undefined],
    ['null', null],
    ['a null entry', [null]],
    ['a number', [2600]],
    ['a negative amount', ['-1.00']],
    ['text', ['abc']],
    ['an empty string', ['']],
    ['grouped digits', ['2,600.00']],
    ['exponent notation', ['1e3']],
    ['a trailing point', ['1.']],
  ])('rejects %s', (_, payments) => {
    expect(PeriodBalancesSchema.safeParse({ ...response, payments }).success).toBe(false)
  })
})

// 044: dashboard amounts and months are validated like other server data (SEC-004).
describe('CashAtBankDeltaSchema', () => {
  const month = {
    month: '2026-11',
    total: '150.00',
    delta: '-50.00',
  }
  const response = (changes: object) => ({
    charts: [{
      currencyCode: 'AUD',
      months: [{ ...month, ...changes }],
    }],
    netPositions: [],
    assetNetPositions: [],
  })

  it('accepts a response and one with no charts', () => {
    expect(CashAtBankDeltaSchema.parse(response({}))).toEqual(response({}))
    expect(CashAtBankDeltaSchema.parse({ charts: [], netPositions: [], assetNetPositions: [] }).charts).toEqual([])
  })

  const totals = { month: '2026-11', totalAssets: '10.00', totalLiabilities: '20.00', netPosition: '-10.00' }

  it('accepts a net position with or without a prior month', () => {
    for (const prior of [totals, null]) {
      const body = { charts: [], netPositions: [{ currencyCode: 'AUD', latest: totals, prior }], assetNetPositions: [] }
      expect(CashAtBankDeltaSchema.parse(body)).toEqual(body)
    }
  })

  const asset = {
    name: 'Rental Unit',
    currencyCode: 'AUD',
    latestValuation: { value: '420000.00', valuationDate: '2026-09-01' },
    debt: '-1000.00',
    months: [{ month: '2026-10', position: '-500.00', income: '0.00', expense: '500.00' }],
  }
  const withAsset = (changes: object) => ({ charts: [], netPositions: [], assetNetPositions: [{ ...asset, ...changes }] })

  it('accepts an asset net position with or without a valuation', () => {
    for (const latestValuation of [asset.latestValuation, null]) {
      const body = withAsset({ latestValuation })
      expect(CashAtBankDeltaSchema.parse(body)).toEqual(body)
    }
  })

  it.each([
    ['an empty name', { name: '' }],
    ['a bad currency', { currencyCode: 'aud' }],
    ['a bad valuation date', { latestValuation: { value: '1.00', valuationDate: '2026-13-01' } }],
    ['a numeric position', { months: [{ month: '2026-10', position: -500, income: '0.00', expense: '500.00' }] }],
    ['a month out of range', { months: [{ month: '2026-13', position: '1.00', income: '0.00', expense: '0.00' }] }],
  ])('rejects an asset net position with %s', (_, changes) => {
    expect(CashAtBankDeltaSchema.safeParse(withAsset(changes)).success).toBe(false)
  })

  it('rejects a response without asset net positions', () => {
    expect(CashAtBankDeltaSchema.safeParse({ charts: [], netPositions: [] }).success).toBe(false)
  })

  it.each([
    ['a net position month out of range', { month: '2026-13' }],
    ['a numeric net total', { totalAssets: 10 }],
    ['a missing net position', { netPosition: undefined }],
  ])('rejects %s', (_, changes) => {
    const body = {
      charts: [],
      netPositions: [{ currencyCode: 'AUD', latest: { ...totals, ...changes }, prior: null }],
      assetNetPositions: [],
    }
    expect(CashAtBankDeltaSchema.safeParse(body).success).toBe(false)
  })

  it.each([
    ['a month out of range', { month: '2026-13' }],
    ['a numeric total', { total: 150 }],
    ['a delta that is text', { delta: 'abc' }],
    ['a missing total', { total: undefined }],
  ])('rejects %s', (_, changes) => {
    expect(CashAtBankDeltaSchema.safeParse(response(changes)).success).toBe(false)
  })
})

describe('BalanceSheetSchema trend totals', () => {
  const trendWith = (last: Record<string, unknown>) => ({
    month: '2026-11',
    sheets: [{
      currencyCode: 'AUD',
      latest: { month: '2026-11', totalAssets: '3.00', totalLiabilities: '1.00', netPosition: '2.00' },
      prior: null,
      assets: [],
      liabilities: [],
      trend: [
        ...Array.from({ length: 12 }, (_, index) => ({
          month: `2025-${String(index + 1).padStart(2, '0')}`,
          totalAssets: null,
          totalLiabilities: null,
          netPosition: null,
        })),
        { month: '2026-11', totalAssets: '3.00', totalLiabilities: '1.00', netPosition: '2.00', ...last },
      ],
    }],
  })

  it('accepts a month with all three totals and a month with none', () => {
    expect(BalanceSheetSchema.safeParse(trendWith({})).success).toBe(true)
  })

  it.each([
    ['assets missing', { totalAssets: undefined }],
    ['liabilities missing', { totalLiabilities: undefined }],
    ['assets null with the others present', { totalAssets: null }],
    ['liabilities null with the others present', { totalLiabilities: null }],
    ['net null with the others present', { netPosition: null }],
    ['assets that are not an amount', { totalAssets: 'abc' }],
  ])('rejects %s', (_, changes) => {
    expect(BalanceSheetSchema.safeParse(trendWith(changes)).success).toBe(false)
  })
})

describe('BalanceSheetSchema line ids', () => {
  const ID = '00000000-0000-4000-8000-000000000011'
  const trend = Array.from({ length: 13 }, (_, index) => ({
    month: `2025-${String((index % 12) + 1).padStart(2, '0')}`,
    totalAssets: null,
    totalLiabilities: null,
    netPosition: null,
  }))
  const totals = { month: '2026-11', totalAssets: '1.00', totalLiabilities: '0.00', netPosition: '1.00' }
  const sheet = (assets: unknown[]) => ({
    month: '2026-11',
    sheets: [{ currencyCode: 'AUD', latest: totals, prior: null, assets, liabilities: [], trend }],
  })

  it('accepts an asset with its id and savings with null', () => {
    const result = BalanceSheetSchema.safeParse(sheet([
      { kind: 'asset', id: ID, name: 'Property', amount: '1.00' },
      { kind: 'savings', id: null, name: 'Savings', amount: '0.00' },
    ]))

    expect(result.success).toBe(true)
  })

  it.each([
    ['an asset with no id', { kind: 'asset', id: null, name: 'Property', amount: '1.00' }],
    ['an account with no id', { kind: 'account', id: null, name: 'Loan', amount: '1.00' }],
    ['savings with an id', { kind: 'savings', id: ID, name: 'Savings', amount: '1.00' }],
    ['an id that is not a uuid', { kind: 'asset', id: 'nope', name: 'Property', amount: '1.00' }],
    ['a line with no id field', { kind: 'asset', name: 'Property', amount: '1.00' }],
  ])('rejects %s', (_, line) => {
    expect(BalanceSheetSchema.safeParse(sheet([line])).success).toBe(false)
  })
})

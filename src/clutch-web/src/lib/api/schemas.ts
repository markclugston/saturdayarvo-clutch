import { z } from 'zod'

export const ProblemDetailsSchema = z.object({
  type: z.string().optional(),
  title: z.string().optional(),
  status: z.number().int().optional(),
  detail: z.string().optional(),
  instance: z.string().optional(),
  errors: z.record(z.string(), z.array(z.string())).optional(),
}).passthrough()

export const CurrencyAmountFormatSchema = z.object({
  id: z.string().min(1),
  decimalSeparator: z.string().min(1),
  groupSeparator: z.string().min(1),
  reference: z.string().min(1),
  version: z.string().min(1),
})

export const CurrencySchema = z.object({
  code: z.string().regex(/^[A-Z]{3}$/),
  name: z.string().min(1),
  /** Decimal places an amount in this currency may have. */
  minorUnits: z.number().int().min(0).max(4),
  amountFormats: z.array(CurrencyAmountFormatSchema).min(1),
})

export const AccountSchema = z.object({
  id: z.uuid(),
  description: z.string().min(1).max(200),
  currencyCode: z.string().regex(/^[A-Z]{3}$/),
  lastSuccessfulImportAtUtc: z.iso.datetime({ offset: true }).nullable().optional(),
})

export const ImportReviewRowSchema = z.object({
  sourceRowNumber: z.number().int().min(2),
  transactionDate: z.iso.date(),
  description: z.string().min(1).max(200),
  amount: z.string().regex(/^[0-9]+(\.[0-9]+)?$/),
  direction: z.enum(['Incoming', 'Outgoing']),
  isPossibleDuplicate: z.boolean(),
  isExcluded: z.boolean(),
  balance: z.string().regex(/^-?[0-9]+(\.[0-9]+)?$/).nullable().optional(),
})

export const ImportReviewSchema = z.object({
  id: z.uuid(),
  accountId: z.uuid(),
  currencyCode: z.string().regex(/^[A-Z]{3}$/),
  rowCount: z.number().int().positive(),
  importRowCount: z.number().int().nonnegative(),
  duplicateConfirmationRequired: z.boolean(),
  expiresAtUtc: z.iso.datetime({ offset: true }),
  /** The configuration used or saved for this review. */
  configurationId: z.uuid(),
  rows: z.array(ImportReviewRowSchema),
})

export const ConfirmImportResponseSchema = z.object({
  importedCount: z.number().int().nonnegative(),
  completedAtUtc: z.iso.datetime({ offset: true }),
})

const ActiveImportSchema = z.discriminatedUnion('stage', [
  z.object({
    id: z.uuid(), stage: z.literal('Preview'), canEnd: z.literal(true),
    expiresAtUtc: z.iso.datetime({ offset: true }),
  }),
  z.object({
    id: z.uuid(), stage: z.literal('Processing'), canEnd: z.literal(false),
    expiresAtUtc: z.null(),
  }),
  z.object({
    id: z.uuid(), stage: z.literal('Unknown'), canEnd: z.literal(false),
    expiresAtUtc: z.null(),
  }),
])

const WatchedImportSchema = z.discriminatedUnion('state', [
  z.object({
    id: z.uuid(), state: z.literal('Ready'),
    expiresAtUtc: z.iso.datetime({ offset: true }),
  }),
  z.object({ id: z.uuid(), state: z.literal('Processing') }),
  z.object({
    id: z.uuid(), state: z.literal('Ended'),
    endedAtUtc: z.iso.datetime({ offset: true }),
    endedBy: z.object({ userId: z.string().trim().min(1), userName: z.string().trim().min(1) }),
  }),
  z.object({ id: z.uuid(), state: z.literal('Expired') }),
  z.object({ id: z.uuid(), state: z.literal('Unavailable') }),
])

export const ImportStatusSchema = z.discriminatedUnion('availability', [
  z.object({
    accountId: z.uuid(), availability: z.literal('Available'),
    activeImport: z.null(), watchedImport: WatchedImportSchema.nullable(),
  }),
  z.object({
    accountId: z.uuid(), availability: z.literal('Blocked'),
    activeImport: ActiveImportSchema, watchedImport: WatchedImportSchema.nullable(),
  }),
])

export type ImportStatus = z.infer<typeof ImportStatusSchema>

export const ImportMappingSchema = z.object({
  dateColumn: z.number().int().nonnegative(),
  descriptionColumn: z.number().int().nonnegative(),
  dateFormat: z.string().min(1),
  amountMode: z.enum(['Signed', 'SeparateIncomingOutgoing', 'AmountWithDirection']),
  signedAmountColumn: z.number().int().nonnegative().nullable().optional(),
  incomingAmountColumn: z.number().int().nonnegative().nullable().optional(),
  outgoingAmountColumn: z.number().int().nonnegative().nullable().optional(),
  amountColumn: z.number().int().nonnegative().nullable().optional(),
  directionColumn: z.number().int().nonnegative().nullable().optional(),
  incomingSign: z.enum(['Positive', 'Negative']).nullable().optional(),
  incomingDirectionValue: z.string().nullable().optional(),
  outgoingDirectionValue: z.string().nullable().optional(),
  balanceColumn: z.number().int().nonnegative().nullable().optional(),
}).strict()

export const CsvFileConfigurationSchema = z.object({
  id: z.uuid(),
  name: z.string().min(1).max(100),
  isSystem: z.boolean(),
  /** Sent back with a change, so one made from older values is refused. */
  version: z.number().int().positive(),
  /** Null when the stored values cannot be read. */
  mapping: ImportMappingSchema.nullable(),
})

export const AccountCsvFileConfigurationsSchema = z.object({
  rememberedConfigurationId: z.uuid().nullable(),
  configurations: z.array(CsvFileConfigurationSchema),
})

export const TransactionSchema = z.object({
  id: z.uuid(),
  transactionDate: z.iso.date(),
  description: z.string().min(1).max(200),
  amount: z.string().regex(/^[0-9]+(\.[0-9]+)?$/),
  direction: z.enum(['Incoming', 'Outgoing']),
  balance: z.string().regex(/^-?[0-9]+(\.[0-9]+)?$/).nullable().optional(),
})

export const TransactionPageSchema = z.object({
  items: z.array(TransactionSchema),
  nextCursor: z.string().nullable().optional(),
})

export const AvailableBalanceItemSchema = z.object({
  id: z.uuid(),
  balanceDate: z.iso.date(),
  /** A decimal string, sign included. */
  amount: z.string().regex(/^-?[0-9]+(\.[0-9]+)?$/),
})

export const SessionSchema = z.object({
  id: z.string().min(1),
  roles: z.array(z.string()).optional(),
})

export const ImportLimitsSchema = z.object({
  maxFileSizeBytes: z.number().int().positive(),
  maxRowsPerImport: z.number().int().positive(),
  maxImportAttemptsPerUserPerMinute: z.number().int().positive(),
})

/** The import limits any signed-in user may read. */
export const ImportUploadLimitsSchema = ImportLimitsSchema.pick(
  { maxFileSizeBytes: true, maxRowsPerImport: true })

export const CsrfTokenSchema = z.object({
  requestToken: z.string().min(1),
})

export const ThemeModeSchema = z.enum(['Light', 'Dark', 'System'])

export const NavigationStateSchema = z.enum(['Pinned', 'Unpinned'])

export const NavigationPreferenceSchema = z.object({
  state: NavigationStateSchema,
})

export const ThemePreferenceSchema = z.object({
  mode: ThemeModeSchema,
}).strict()

export const LoanPayoffTimelineViewSchema = z.enum(['Burndown', 'Schedule'])

export const LoanPayoffTimelinePreferenceSchema = z.object({
  view: LoanPayoffTimelineViewSchema,
})

export const CategoryNodeSchema = z.object({
  id: z.string().min(1),
  parentId: z.string().min(1).nullable(),
  name: z.string().min(1),
  depth: z.number().int().min(0),
})

export const DeletionImpactSchema = z.object({
  itemCount: z.number().int().min(1),
})

export const PaymentFrequencySchema = z.enum(['Weekly', 'Fortnightly', 'Monthly'])

export const InterestRateChangeSchema = z.object({
  newInterestRate: z.number().min(0).max(100),
  effectiveDate: z.iso.date(),
})

export const MortgageInputSchema = z.object({
  openingBalance: z.number().positive().max(999999999999.99),
  duration: z.number().int().min(1),
  disbursalDate: z.iso.date(),
  paymentFrequency: PaymentFrequencySchema,
  interestRateChanges: z.array(InterestRateChangeSchema).max(60),
})

/** An account's mortgage details: the four detail values are null together when it has none. */
export const AccountMortgageSchema = z.object({
  accountId: z.uuid(),
  openingBalance: z.number().positive().max(999999999999.99).nullable(),
  duration: z.number().int().min(1).nullable(),
  disbursalDate: z.iso.date().nullable(),
  paymentFrequency: PaymentFrequencySchema.nullable(),
  interestRateChanges: z.array(InterestRateChangeSchema).max(60),
  /** 0 until the first save. */
  version: z.number().int().min(0),
})

/** An account with complete mortgage details, as the Mortgages tab lists it. */
export const MortgageListItemSchema = MortgageInputSchema.extend({
  accountId: z.uuid(),
  /** The account's description. */
  accountName: z.string().min(1),
  version: z.number().int().min(1),
})

export const MortgageListSchema = z.array(MortgageListItemSchema)

/** End-of-period balances; a missing or null entry is blank, and trailing blanks are omitted. */
export const PeriodBalancesSchema = z.object({
  currencyCode: z.string().regex(/^[A-Z]{3}$/),
  periodCount: z.number().int().min(0),
  balances: z.array(z.string().regex(/^-?[0-9]+(\.[0-9]+)?$/).nullable()),
  /** Index i is the payment total of period i + 1; empty in the monthly fallback. */
  payments: z.array(z.string().regex(/^[0-9]+(\.[0-9]+)?$/)),
})

/** The established amount cap: it round-trips exactly through a JavaScript number. */
export const AssetValueSchema = z.number().min(0).max(999999999999.99)

const CurrencyCodeSchema = z.string().regex(/^[A-Z]{3}$/)
const UtcTimestampSchema = z.iso.datetime({ offset: true })

export const ValuationSchema = z.object({
  id: z.uuid(),
  value: AssetValueSchema,
  valuationDate: z.iso.date(),
})

/** A stored asset, or a calculated Savings row (050), which has no id. */
export const AssetListItemSchema = z.discriminatedUnion('isSystem', [
  z.object({
    id: z.uuid(),
    isSystem: z.literal(false),
    name: z.string().min(1).max(100),
    description: z.string().max(500).nullable(),
    currencyCode: CurrencyCodeSchema,
    latestValuation: z.object({ value: AssetValueSchema, valuationDate: z.iso.date() }),
  }),
  z.object({
    id: z.null(),
    isSystem: z.literal(true),
    name: z.literal('Savings'),
    description: z.null(),
    currencyCode: CurrencyCodeSchema,
    // A sum of accounts, so the cap on an entered value does not apply.
    latestValuation: z.object({ value: z.number().min(0), valuationDate: z.iso.date().nullable() }),
  }),
])

/** A decimal string, never a number: a sum can exceed what a number holds exactly. */
export const CurrencyTotalSchema = z.object({
  currencyCode: CurrencyCodeSchema,
  totalValue: z.string().regex(/^[0-9]+(\.[0-9]+)?$/),
})

export const AssetListSchema = z.object({
  assets: z.array(AssetListItemSchema),
  totals: z.array(CurrencyTotalSchema),
})

const AccountRuleSchema = z.object({
  accountId: z.uuid(),
  descriptions: z.array(z.string().min(1).max(100)).max(5),
})

export const AssetDetailSchema = z.object({
  id: z.uuid(),
  name: z.string().min(1).max(100),
  description: z.string().max(500).nullable(),
  currencyCode: CurrencyCodeSchema,
  valuations: z.array(ValuationSchema),
  /** Both lists, and each account's descriptions, are in the order they were entered. */
  incomeAccounts: z.array(AccountRuleSchema).max(5),
  expenseAccounts: z.array(AccountRuleSchema).max(5),
})

/** The cash flow rules a change of an asset sends; a new asset has none. */
export const CashFlowRulesSchema = AssetDetailSchema.pick({
  incomeAccounts: true,
  expenseAccounts: true,
})

export const AssetInputSchema = z.object({
  name: z.string().min(1).max(100),
  description: z.string().max(500).nullable(),
  currencyCode: CurrencyCodeSchema,
  valuations: z.array(z.object({
    id: z.uuid().optional(),
    value: AssetValueSchema,
    valuationDate: z.iso.date(),
  })).min(1),
})

export const EditLeaseSchema = z.object({
  editId: z.uuid(),
  expiresAtUtc: UtcTimestampSchema,
  serverTimeUtc: UtcTimestampSchema,
  asset: AssetDetailSchema,
})

const WatchedEditSchema = z.discriminatedUnion('state', [
  z.object({ id: z.uuid(), state: z.literal('Active'), expiresAtUtc: UtcTimestampSchema }),
  z.object({ id: z.uuid(), state: z.literal('Saved') }),
  z.object({ id: z.uuid(), state: z.literal('Released') }),
  z.object({ id: z.uuid(), state: z.literal('Expired') }),
  z.object({ id: z.uuid(), state: z.literal('Unavailable') }),
  z.object({
    id: z.uuid(), state: z.literal('Ended'),
    endedAtUtc: UtcTimestampSchema,
    endedBy: z.object({ userId: z.string().trim().min(1), userName: z.string().trim().min(1) }),
  }),
])

/** A blocking edit can always be ended, so there is no `canEnd` flag. */
export const EditStatusSchema = z.discriminatedUnion('availability', [
  z.object({
    assetId: z.uuid(), availability: z.literal('Available'),
    activeEdit: z.null(), watchedEdit: WatchedEditSchema.nullable(),
  }),
  z.object({
    assetId: z.uuid(), availability: z.literal('Blocked'),
    activeEdit: z.object({ id: z.uuid(), expiresAtUtc: UtcTimestampSchema }),
    watchedEdit: WatchedEditSchema.nullable(),
  }),
])

const SignedAmountSchema = z.string().regex(/^-?[0-9]+(\.[0-9]+)?$/)

export const CashDeltaChartSchema = z.object({
  currencyCode: z.string().regex(/^[A-Z]{3}$/),
  months: z.array(z.object({
    month: z.string().regex(/^[0-9]{4}-(0[1-9]|1[0-2])$/),
    total: SignedAmountSchema,
    delta: SignedAmountSchema,
  })),
})

const MonthEndNetPositionSchema = z.object({
  month: z.string().regex(/^[0-9]{4}-(0[1-9]|1[0-2])$/),
  totalAssets: SignedAmountSchema,
  totalLiabilities: SignedAmountSchema,
  netPosition: SignedAmountSchema,
})

export const NetPositionSchema = z.object({
  currencyCode: CurrencyCodeSchema,
  latest: MonthEndNetPositionSchema,
  prior: MonthEndNetPositionSchema.nullable(),
})

export const AssetNetPositionSchema = z.object({
  name: z.string().min(1),
  currencyCode: CurrencyCodeSchema,
  latestValuation: z.object({ value: SignedAmountSchema, valuationDate: z.iso.date() }).nullable(),
  months: z.array(z.object({
    month: z.string().regex(/^[0-9]{4}-(0[1-9]|1[0-2])$/),
    position: SignedAmountSchema,
    income: SignedAmountSchema,
    expense: SignedAmountSchema,
  })),
  debt: SignedAmountSchema,
})

export const CashAtBankDeltaSchema = z.object({
  charts: z.array(CashDeltaChartSchema),
})

export const PropertiesSchema = z.object({
  assets: z.array(AssetNetPositionSchema),
})

const BalanceSheetLineSchema = z.object({
  kind: z.enum(['asset', 'savings', 'account']),
  /** The asset's or account's id; null for Savings, which is not one record. */
  id: z.string().uuid().nullable(),
  name: z.string().min(1),
  amount: SignedAmountSchema,
}).refine((line) => (line.kind === 'savings') === (line.id === null), {
  message: 'Only a savings line has no id.',
  path: ['id'],
})

const BalanceSheetCurrencySchema = NetPositionSchema.extend({
  assets: z.array(BalanceSheetLineSchema),
  liabilities: z.array(BalanceSheetLineSchema),
  trend: z.array(z.object({
    month: z.string().regex(/^[0-9]{4}-(0[1-9]|1[0-2])$/),
    totalAssets: SignedAmountSchema.nullable(),
    totalLiabilities: SignedAmountSchema.nullable(),
    netPosition: SignedAmountSchema.nullable(),
  }).refine(
    (item) => (item.totalAssets === null) === (item.netPosition === null)
      && (item.totalLiabilities === null) === (item.netPosition === null),
    { message: 'A month has all three totals or none.', path: ['netPosition'] },
  )).min(13),
})

export const BalanceSheetSchema = z.object({
  month: z.string().regex(/^[0-9]{4}-(0[1-9]|1[0-2])$/),
  sheets: z.array(BalanceSheetCurrencySchema).min(1),
})

export type BalanceSheet = z.infer<typeof BalanceSheetSchema>
export type BalanceSheetCurrency = z.infer<typeof BalanceSheetCurrencySchema>
export type BalanceSheetLine = z.infer<typeof BalanceSheetLineSchema>
export type CashDeltaChart = z.infer<typeof CashDeltaChartSchema>
export type NetPosition = z.infer<typeof NetPositionSchema>
export type AssetNetPosition = z.infer<typeof AssetNetPositionSchema>
export type AssetList = z.infer<typeof AssetListSchema>
export type AssetListItem = z.infer<typeof AssetListItemSchema>
export type AssetDetail = z.infer<typeof AssetDetailSchema>
export type AssetInput = z.infer<typeof AssetInputSchema>
export type CashFlowRulesInput = z.infer<typeof CashFlowRulesSchema>
export type EditLease = z.infer<typeof EditLeaseSchema>
export type EditStatus = z.infer<typeof EditStatusSchema>

export type InterestRateChange = z.infer<typeof InterestRateChangeSchema>
export type MortgageInput = z.infer<typeof MortgageInputSchema>
export type AccountMortgage = z.infer<typeof AccountMortgageSchema>
export type MortgageListItem = z.infer<typeof MortgageListItemSchema>
export type PeriodBalances = z.infer<typeof PeriodBalancesSchema>

export type CategoryNode = z.infer<typeof CategoryNodeSchema>
export type DeletionImpact = z.infer<typeof DeletionImpactSchema>
export type ProblemDetails = z.infer<typeof ProblemDetailsSchema>
export type Currency = z.infer<typeof CurrencySchema>
export type CurrencyAmountFormat = z.infer<typeof CurrencyAmountFormatSchema>
export type Account = z.infer<typeof AccountSchema>
export type ImportReview = z.infer<typeof ImportReviewSchema>
export type ImportReviewRow = z.infer<typeof ImportReviewRowSchema>
export type AccountCsvFileConfigurations = z.infer<typeof AccountCsvFileConfigurationsSchema>
export type CsvFileConfiguration = z.infer<typeof CsvFileConfigurationSchema>
export type TransactionItem = z.infer<typeof TransactionSchema>
export type TransactionPage = z.infer<typeof TransactionPageSchema>
export type AvailableBalanceItem = z.infer<typeof AvailableBalanceItemSchema>
export type UserSession = z.infer<typeof SessionSchema>
export type ImportLimits = z.infer<typeof ImportLimitsSchema>
export type NavigationState = z.infer<typeof NavigationStateSchema>
export type NavigationPreference = z.infer<typeof NavigationPreferenceSchema>
export type ThemeMode = z.infer<typeof ThemeModeSchema>
export type ThemePreference = z.infer<typeof ThemePreferenceSchema>
export type LoanPayoffTimelineView = z.infer<typeof LoanPayoffTimelineViewSchema>
export type LoanPayoffTimelinePreference = z.infer<typeof LoanPayoffTimelinePreferenceSchema>

const BudgetAmountSchema = z.string().regex(/^[0-9]+(\.[0-9]+)?$/)
const BudgetMonthTextSchema = z.string().regex(/^[0-9]{4}-(0[1-9]|1[0-2])$/)

export const BudgetCategorySchema = z.object({
  id: z.string().min(1),
  parentId: z.string().min(1).nullable(),
  name: z.string().min(1),
  depth: z.number().int().min(0),
  ownTotal: BudgetAmountSchema,
  ownCount: z.number().int().min(0),
  total: BudgetAmountSchema,
  count: z.number().int().min(0),
  budget: BudgetAmountSchema.nullable(),
})

export const BudgetReviewSchema = z.object({
  month: BudgetMonthTextSchema,
  unallocated: z.object({ total: BudgetAmountSchema, count: z.number().int().min(0) }),
  categories: z.array(BudgetCategorySchema),
})

export const BudgetTransactionSchema = z.object({
  id: z.string().min(1),
  transactionDate: z.string().regex(/^[0-9]{4}-[0-9]{2}-[0-9]{2}$/),
  description: z.string(),
  amount: BudgetAmountSchema,
  accountDescription: z.string(),
  categoryId: z.string().min(1).nullable(),
})

export const BudgetTransactionsSchema = z.object({
  items: z.array(BudgetTransactionSchema),
})

export const AllocationResultSchema = z.object({
  changed: z.number().int().min(0),
  unchanged: z.number().int().min(0),
})

export const CategoryBudgetSchema = z.object({
  categoryId: z.string().min(1),
  amount: BudgetAmountSchema,
})

export type BudgetReview = z.infer<typeof BudgetReviewSchema>
export type BudgetCategory = z.infer<typeof BudgetCategorySchema>
export type BudgetTransaction = z.infer<typeof BudgetTransactionSchema>
export type AllocationResult = z.infer<typeof AllocationResultSchema>

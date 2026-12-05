import { useQuery } from '@tanstack/react-query'
import { ArrowDown, ArrowUp, Info, type LucideIcon } from 'lucide-react'
import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { Card, CardDescription, CardTitle } from '@/components/ui/card'
import { ErrorMessage } from '@/components/ui/error-message'
import { FloatingField } from '@/components/ui/floating-field'
import { TagField } from '@/components/ui/tag-field'
import { Tooltip } from '@/components/ui/tooltip'
import { getAccounts } from '@/features/accounts/api'
import type { Account } from '@/lib/api/schemas'
import { cn } from '@/lib/utils'
import { trimLikeServer } from '@/lib/serverText'
import { newDescriptionError } from './assetCashFlowRules'
import type { AssetDraft, AssetDraftErrors } from './assetDraft'

export const ACCOUNTS_FAILED_MESSAGE = 'Your accounts could not be loaded. Stored account links are unchanged.'
export const MATCHING_HELP = 'A transaction matches when its description contains any entry, ignoring letter case.'
export const EXPENSE_NOTE =
  'All repayments or transfers to this account will automatically be treated as expenses for this asset.'

/**
 * The user's accounts in the order the lists offer them. Undefined until fetched by this page: a
 * cached list may lack a newly linked account, which would then be saved as no link.
 */
export function useLinkableAccounts() {
  const query = useQuery({ queryKey: ['accounts'], queryFn: getAccounts })
  const accounts = query.isFetchedAfterMount && !query.isError
    ? [...query.data!].sort((left, right) =>
      left.description.localeCompare(right.description, undefined, { sensitivity: 'base' }))
    : undefined
  return { accounts, failed: query.isError, refetch: () => void query.refetch() }
}

type CashFlowRulesProps = {
  draft: AssetDraft
  errors: AssetDraftErrors
  /** Undefined while loading or after a failure: the selects are then disabled. */
  accounts?: Account[]
  accountsFailed: boolean
  disabled: boolean
  onChange: (draft: AssetDraft) => void
}

export function CashFlowRules({ draft, errors, accounts, accountsFailed, disabled, onChange }: CashFlowRulesProps) {
  const [entryError, setEntryError] = useState<string>()
  const listed = (id: string) => (accounts?.some((account) => account.id === id) ? id : '')
  const listError = entryError ?? errors.incomeDescriptions
  const entryKeys = draft.incomeDescriptions.map((_, index) => `incomeDescriptions[${index}]`)
  const entryMessages = entryKeys.flatMap((key, index) => (errors[key] ? [{ index, message: errors[key] }] : []))
  const messageId = (index: number) => `asset-income-description-${index}-error`

  function add(text: string) {
    const message = newDescriptionError(text, draft.incomeDescriptions)
    setEntryError(message)
    if (message) {
      return false
    }
    onChange({ ...draft, incomeDescriptions: [...draft.incomeDescriptions, trimLikeServer(text)] })
    return true
  }

  const accountSelect = (field: 'incomeAccountId' | 'expenseAccountId', id: string, label: string) => (
    <FloatingField
      as="select"
      dimWhenDisabled
      disabled={disabled || !accounts}
      error={errors[field]}
      id={id}
      label={label}
      onChange={(event) => onChange({ ...draft, [field]: event.currentTarget.value })}
      value={listed(draft[field])}
    >
      <option value="">None</option>
      {accounts?.map((account) => (
        <option key={account.id} value={account.id}>{account.description} ({account.currencyCode})</option>
      ))}
    </FloatingField>
  )

  return (
    <Card aria-labelledby="cash-flow-rules-heading" as="section" className="max-w-5xl space-y-4">
      <div>
        <CardTitle as="h2" id="cash-flow-rules-heading">Cash Flow Rules</CardTitle>
        <CardDescription>
          Configure how income and expenses for this asset are identified from your accounts.
        </CardDescription>
      </div>
      {accountsFailed && <ErrorMessage>{ACCOUNTS_FAILED_MESSAGE}</ErrorMessage>}
      <fieldset className="grid min-w-0 gap-6 sm:grid-cols-2 sm:gap-0" disabled={disabled}>
        <div className="min-w-0 space-y-3 sm:pr-5">
          <PanelHeader
            icon={ArrowUp}
            text="Select the account that receives income and add description(s) to identify income transactions."
            title="Income"
            tone="success"
          />
          {accountSelect('incomeAccountId', 'asset-income-account', 'Income Account')}
          <div className="space-y-1">
            <div className="flex items-center gap-1">
              <label className="text-sm font-medium" htmlFor="asset-income-description">Income Description(s)</label>
              <Tooltip content={MATCHING_HELP}>
                <Button aria-label="About Income Description(s)" size="icon" type="button" variant="tertiary">
                  <Info aria-hidden="true" />
                </Button>
              </Tooltip>
            </div>
            <TagField
              describedBy={cn('asset-income-description-help', listError && 'asset-income-description-error')}
              id="asset-income-description"
              invalid={Boolean(listError)}
              messageId={(index) => (errors[entryKeys[index]!] ? messageId(index) : undefined)}
              onAdd={add}
              onRemove={(removed) => {
                setEntryError(undefined)
                onChange({
                  ...draft,
                  incomeDescriptions: draft.incomeDescriptions.filter((_, index) => index !== removed),
                })
              }}
              placeholder="Add description..."
              values={draft.incomeDescriptions}
            />
            {listError && (
              <ErrorMessage className="text-xs" id="asset-income-description-error">{listError}</ErrorMessage>
            )}
            {entryMessages.map(({ index, message }) => (
              <ErrorMessage className="wrap-anywhere text-xs" id={messageId(index)} key={index}>
                {draft.incomeDescriptions[index]}: {message}
              </ErrorMessage>
            ))}
            <p className="text-xs text-fg-secondary" id="asset-income-description-help">
              Transactions containing any of these descriptions will be considered income for this asset.
            </p>
          </div>
        </div>
        <div className="min-w-0 space-y-3 sm:hairline-l sm:pl-5">
          <PanelHeader
            icon={ArrowDown}
            text="Select the account used for expenses and loan repayments for this asset."
            title="Expenses"
            tone="danger"
          />
          {accountSelect('expenseAccountId', 'asset-expense-account', 'Expense Account')}
          {listed(draft.expenseAccountId) && (
            <p className="flex items-start gap-3 rounded-control bg-info-bg p-3 text-sm text-fg">
              <Info aria-hidden="true" className="mt-0.5 size-4 shrink-0 text-info" />
              <span>{EXPENSE_NOTE}</span>
            </p>
          )}
        </div>
      </fieldset>
    </Card>
  )
}

function PanelHeader({ icon: Icon, title, text, tone }: {
  icon: LucideIcon
  title: string
  text: string
  tone: 'success' | 'danger'
}) {
  return (
    <div className={cn('flex items-start gap-3 rounded-control p-3', tone === 'success' ? 'bg-success-bg' : 'bg-danger-bg')}>
      <span
        className={cn(
          'flex size-10 shrink-0 items-center justify-center rounded-full bg-card',
          tone === 'success' ? 'text-success' : 'text-danger',
        )}
      >
        <Icon aria-hidden="true" className="size-5" />
      </span>
      <div className="min-w-0">
        <h3 className="text-sm font-semibold">{title}</h3>
        <p className="text-xs text-fg">{text}</p>
      </div>
    </div>
  )
}

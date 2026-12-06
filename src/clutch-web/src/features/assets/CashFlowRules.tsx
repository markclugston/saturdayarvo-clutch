import { useQuery } from '@tanstack/react-query'
import { ArrowDown, ArrowUp, Info, Plus, Trash2, type LucideIcon } from 'lucide-react'
import { useEffect, useRef, useState, type ReactNode } from 'react'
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
import { MAX_ACCOUNTS, newDescriptionError } from './assetCashFlowRules'
import {
  newExpenseAccount, newIncomeAccount,
  type AccountDraft, type AssetDraft, type AssetDraftErrors,
} from './assetDraft'

export const ACCOUNTS_FAILED_MESSAGE = 'Your accounts could not be loaded. Stored account links are unchanged.'
export const MATCHING_HELP = 'A transaction matches when its description contains any entry, ignoring letter case.'
export const EXPENSE_NOTE =
  'All repayments or transfers to these accounts will automatically be treated as expenses for this asset, '
  + 'except if a description is provided. Then only matching transactions will be treated as expenses.'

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
  // The element to focus once an added or removed entry has rendered.
  const focusId = useRef<string>(undefined)
  useEffect(() => {
    if (focusId.current) {
      document.getElementById(focusId.current)?.focus()
      focusId.current = undefined
    }
  })

  const linkable = Boolean(accounts?.length)
  const listed = (id: string) => (accounts?.some((account) => account.id === id) ? id : '')

  // The controls both panels share: the entries' selects, Remove, Add and the limit note.
  function panel({
    kind, label, list, entries, create, change, children,
  }: PanelOptions) {
    const full = entries.length >= MAX_ACCOUNTS
    const listName = `${label.toLowerCase()}s`
    const listKey = kind === 'income' ? 'incomeAccounts' : 'expenseAccounts'
    const selectId = (index: number) => `asset-${kind}-account-${index}`
    const addId = `asset-${kind}-account-add`
    const limitId = `asset-${kind}-account-limit`
    const listErrorId = `asset-${kind}-accounts-error`
    const replace = (index: number, entry: AccountDraft) =>
      change(entries.map((current, other) => (other === index ? entry : current)))

    function add() {
      focusId.current = selectId(entries.length)
      change([...entries, create()])
    }

    function remove(index: number) {
      focusId.current = entries.length > 1 ? selectId(Math.max(index - 1, 0)) : addId
      change(entries.filter((_, other) => other !== index))
    }

    return (
      <>
        {entries.map((entry, index) => {
          const name = `${label} ${index + 1}`
          const chosenElsewhere = new Set(
            entries.filter((_, other) => other !== index).map((other) => other.accountId))
          return (
            <div aria-label={`${kind === 'income' ? 'Income' : 'Expense'} Entry ${index + 1}`} className={cn('space-y-3', index > 0 && 'hairline-t pt-3')} key={entry.key} role="group">
              <div className="flex items-start gap-2">
                <FloatingField
                  as="select"
                  className="flex-1"
                  dimWhenDisabled
                  disabled={disabled || !linkable}
                  error={errors[`${listKey}[${index}].accountId`]}
                  id={selectId(index)}
                  label={name}
                  onChange={(event) => replace(index, { ...entry, accountId: event.currentTarget.value })}
                  value={listed(entry.accountId)}
                >
                  <option value="">Choose Account</option>
                  {accounts
                    ?.filter((account) => account.id === entry.accountId || !chosenElsewhere.has(account.id))
                    .map((account) => (
                      <option key={account.id} value={account.id}>{account.description} ({account.currencyCode})</option>
                    ))}
                </FloatingField>
                <Button aria-label={`Remove ${name}`} onClick={() => remove(index)} size="icon" type="button" variant="tertiary">
                  <Trash2 aria-hidden="true" />
                </Button>
              </div>
              {children?.(entry, index, (next) => replace(index, next))}
            </div>
          )
        })}
        {kind === 'expense' && entries.some((entry) => listed(entry.accountId)) && (
          <p className="flex items-start gap-3 rounded-control bg-info-bg p-3 text-sm text-fg">
            <Info aria-hidden="true" className="mt-0.5 size-4 shrink-0 text-info" />
            <span>{EXPENSE_NOTE}</span>
          </p>
        )}
        <Button
          aria-describedby={cn(full && limitId, errors[list] && listErrorId) || undefined}
          disabled={disabled || !linkable || full}
          id={addId}
          onClick={add}
          type="button"
          variant="secondary"
        >
          <Plus aria-hidden="true" />
          Add {label}
        </Button>
        {full && (
          <p className="text-xs text-fg-secondary" id={limitId}>You can link up to {MAX_ACCOUNTS} {listName}.</p>
        )}
        {errors[list] && <ErrorMessage className="text-xs" id={listErrorId}>{errors[list]}</ErrorMessage>}
      </>
    )
  }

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
          {panel({
            kind: 'income',
            label: 'Income Account',
            list: 'incomeAccounts',
            entries: draft.incomeAccounts,
            create: newIncomeAccount,
            change: (incomeAccounts) => onChange({ ...draft, incomeAccounts }),
            children: (entry, index, change) => (
              <AccountDescriptions entry={entry} errors={errors} index={index} kind="income" onChange={change} />
            ),
          })}
        </div>
        <div className="min-w-0 space-y-3 sm:hairline-l sm:pl-5">
          <PanelHeader
            icon={ArrowDown}
            text="Select the account used for expenses and loan repayments for this asset."
            title="Expenses"
            tone="danger"
          />
          {panel({
            kind: 'expense',
            label: 'Expense Account',
            list: 'expenseAccounts',
            entries: draft.expenseAccounts,
            create: newExpenseAccount,
            change: (expenseAccounts) => onChange({ ...draft, expenseAccounts }),
            children: (entry, index, change) => (
              <AccountDescriptions entry={entry} errors={errors} index={index} kind="expense" onChange={change} />
            ),
          })}
        </div>
      </fieldset>
    </Card>
  )
}

type PanelOptions = {
  kind: 'income' | 'expense'
  label: 'Income Account' | 'Expense Account'
  list: 'incomeAccounts' | 'expenseAccounts'
  entries: AccountDraft[]
  create: () => AccountDraft
  change: (entries: AccountDraft[]) => void
  /** What an entry shows below its account. */
  children?: (entry: AccountDraft, index: number, change: (entry: AccountDraft) => void) => ReactNode
}

const DESCRIPTION_TEXT = {
  income: { name: 'Income', list: 'incomeAccounts', help: 'income' },
  expense: { name: 'Expense', list: 'expenseAccounts', help: 'expenses' },
} as const

/** One account's descriptions, the same for both panels; only the wording, ids and error keys differ. */
function AccountDescriptions({ kind, entry, index, errors, onChange }: {
  kind: 'income' | 'expense'
  entry: AccountDraft
  index: number
  errors: AssetDraftErrors
  onChange: (entry: AccountDraft) => void
}) {
  const [entryError, setEntryError] = useState<string>()
  const text = DESCRIPTION_TEXT[kind]
  const id = `asset-${kind}-description-${index}`
  const key = `${text.list}[${index}].descriptions`
  const listError = entryError ?? errors[key]
  const entryMessages = entry.descriptions.flatMap((_, item) =>
    (errors[`${key}[${item}]`] ? [{ item, message: errors[`${key}[${item}]`] }] : []))
  const messageId = (item: number) => `${id}-${item}-error`

  function add(text: string) {
    const message = newDescriptionError(text, entry.descriptions)
    setEntryError(message)
    if (message) {
      return false
    }
    onChange({ ...entry, descriptions: [...entry.descriptions, trimLikeServer(text)] })
    return true
  }

  return (
    <div className="space-y-1">
      <div className="flex items-center gap-1">
        <label className="text-sm font-medium" htmlFor={id}>{text.name} Description(s)</label>
        <Tooltip content={MATCHING_HELP}>
          <Button aria-label={`About ${text.name} Description(s)`} size="icon" type="button" variant="tertiary">
            <Info aria-hidden="true" />
          </Button>
        </Tooltip>
      </div>
      <TagField
        describedBy={cn(`${id}-help`, listError && `${id}-error`)}
        id={id}
        invalid={Boolean(listError)}
        messageId={(item) => (errors[`${key}[${item}]`] ? messageId(item) : undefined)}
        onAdd={add}
        onRemove={(removed) => {
          setEntryError(undefined)
          onChange({ ...entry, descriptions: entry.descriptions.filter((_, item) => item !== removed) })
        }}
        placeholder="Add description..."
        values={entry.descriptions}
      />
      {listError && <ErrorMessage className="text-xs" id={`${id}-error`}>{listError}</ErrorMessage>}
      {entryMessages.map(({ item, message }) => (
        <ErrorMessage className="wrap-anywhere text-xs" id={messageId(item)} key={item}>
          {entry.descriptions[item]}: {message}
        </ErrorMessage>
      ))}
      <p className="text-xs text-fg-secondary" id={`${id}-help`}>
        Transactions containing any of these descriptions will be considered {text.help} for this asset.
      </p>
    </div>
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

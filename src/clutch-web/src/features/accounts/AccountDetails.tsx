import { useQuery } from '@tanstack/react-query'
import { Button } from '@/components/ui/button'
import { ErrorMessage } from '@/components/ui/error-message'
import { PageHeading } from '@/components/ui/page-heading'
import { useUnsavedChanges } from '@/components/unsaved-changes/UnsavedChangesProvider'
import { AccountMortgageDetails } from '@/features/mortgages/AccountMortgageDetails'
import { ApiError } from '@/lib/api/client'
import { AccountDetailsForm } from './AccountDetailsForm'
import { getAccount, getCurrencies } from './api'
import { AvailableBalancesList } from './AvailableBalancesList'
import { TransactionsTable } from './TransactionsTable'

type AccountDetailsProps = {
  accountId: string
  onBack: () => void
  /** The shown account no longer exists. */
  onDeleted: () => void
  onImport: () => void
}

export function AccountDetails({ accountId, onBack, onDeleted, onImport }: AccountDetailsProps) {
  // The Mortgage Details card is the one source of unsaved changes on this screen.
  const { run } = useUnsavedChanges()
  const accountQuery = useQuery({
    queryKey: ['account', accountId],
    queryFn: () => getAccount(accountId),
  })
  const currenciesQuery = useQuery({
    queryKey: ['currencies'],
    queryFn: getCurrencies,
  })

  if (accountQuery.isPending || currenciesQuery.isPending) {
    return <p className="text-fg-secondary" role="status">Loading account…</p>
  }

  if (accountQuery.isError) {
    return <ErrorMessage>{getErrorMessage(accountQuery.error)}</ErrorMessage>
  }

  if (currenciesQuery.isError) {
    return <ErrorMessage>{getErrorMessage(currenciesQuery.error)}</ErrorMessage>
  }

  const account = accountQuery.data
  const currency = currenciesQuery.data.find(
    (supportedCurrency) => supportedCurrency.code === account.currencyCode,
  )
  if (!currency) {
    return <ErrorMessage>This account has a currency that is not supported.</ErrorMessage>
  }

  return (
    <section aria-labelledby="account-details-heading" className="space-y-4">
      <div className="flex flex-wrap gap-3">
        <Button onClick={() => run(onBack)} type="button" variant="secondary">
          Back to Accounts
        </Button>
        <Button onClick={() => run(onImport)} type="button" variant="secondary">
          Import Transactions
        </Button>
      </div>
      <div>
        <PageHeading id="account-details-heading">
          Account Details
        </PageHeading>
        <p className="mt-2 text-fg-secondary">
          Currency: {currency.name} ({account.currencyCode})
        </p>
        <p className="mt-1 text-fg-secondary">
          Last successful import:{' '}
          {account.lastSuccessfulImportAtUtc
            ? new Intl.DateTimeFormat(undefined, {
                dateStyle: 'medium',
                timeStyle: 'short',
              }).format(new Date(account.lastSuccessfulImportAtUtc))
            : 'No successful imports'}
        </p>
      </div>
      <AccountDetailsForm account={account} currency={currency} key={accountId} onDeleted={onDeleted} />
      <AccountMortgageDetails accountId={accountId} key={`mortgage-${accountId}`} />
      {/* Side by side only where the transactions keep enough room; the balances take a third. */}
      <div className="flex flex-col gap-4 xl:flex-row xl:items-start" data-testid="account-lists-row">
        <div className="min-w-0 xl:flex-1">
          <TransactionsTable accountId={accountId} currencyCode={account.currencyCode} />
        </div>
        <div className="min-w-0 xl:w-1/3 xl:shrink-0">
          <AvailableBalancesList accountId={accountId} currencyCode={account.currencyCode} />
        </div>
      </div>
    </section>
  )
}

function getErrorMessage(error: Error): string {
  return error instanceof ApiError
    ? error.problem.detail ?? error.problem.title ?? 'The request could not be completed.'
    : 'The request could not be completed.'
}

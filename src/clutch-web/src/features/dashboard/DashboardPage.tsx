import { PageErrorBoundary } from '@/components/error-boundary/PageErrorBoundary'
import { BalanceSheetPage } from '@/features/balance-sheet/BalanceSheetPage'
import { MortgagesPage } from '@/features/mortgages/MortgagesPage'
import { CashAtBankTab } from './CashAtBankTab'
import { DashboardTabs, type DashboardTab } from './DashboardTabs'
import { PropertiesTab } from './PropertiesTab'

type DashboardPageProps = {
  tab: DashboardTab
  /** Called inside the unsaved-changes check by the caller. */
  onSelectTab: (tab: DashboardTab) => void
  userId: string
  onOpenAccount: (accountId: string) => void
  onOpenAsset: (assetId: string) => void
}

/** The Dashboard tab strip, with the chosen tab's page under it (067). There is no page heading. */
export function DashboardPage({ tab, onSelectTab, userId, onOpenAccount, onOpenAsset }: DashboardPageProps) {
  // Focus is not moved on opening: a tab focused on load would show its focus ring before any keyboard use.
  // Tab changes keep this shell mounted, so focus stays on the tab the user chose.
  return (
    <section aria-label="Dashboard" className="flex flex-col gap-2">
      <DashboardTabs onSelect={onSelectTab} selected={tab} />
      <PageErrorBoundary key={tab}>
        {tab === 'cash-at-bank' ? (
          <CashAtBankTab />
        ) : tab === 'balance-sheet' ? (
          <BalanceSheetPage onOpenAccount={onOpenAccount} onOpenAsset={onOpenAsset} />
        ) : tab === 'properties' ? (
          <PropertiesTab />
        ) : (
          <MortgagesPage userId={userId} />
        )}
      </PageErrorBoundary>
    </section>
  )
}

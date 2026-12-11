import { CircleDollarSign, House, Landmark, Scale } from 'lucide-react'

export type DashboardTab = 'cash-at-bank' | 'balance-sheet' | 'properties' | 'mortgages'

/** The tab every Dashboard reset lands on. */
export const DEFAULT_DASHBOARD_TAB: DashboardTab = 'balance-sheet'

const TABS: { value: DashboardTab, label: string, icon: typeof Scale }[] = [
  { value: 'balance-sheet', label: 'Balance Sheet', icon: Scale },
  { value: 'cash-at-bank', label: 'Cash at Bank', icon: CircleDollarSign },
  { value: 'properties', label: 'Properties', icon: House },
  { value: 'mortgages', label: 'Mortgages', icon: Landmark },
]

type DashboardTabsProps = {
  selected: DashboardTab
  /** Not called for the current tab. The caller runs it through the unsaved-changes check. */
  onSelect: (tab: DashboardTab) => void
}

const tabClass = 'flex min-h-10 max-w-48 cursor-pointer items-center gap-2 rounded-control px-3 text-sm font-medium hover:bg-hover focus-visible:focus-ring aria-[current=true]:bg-selected aria-[current=true]:text-primary'

export function DashboardTabs({ selected, onSelect }: DashboardTabsProps) {
  return (
    <nav aria-label="Dashboard">
      <ul className="flex items-center gap-2 overflow-x-auto pb-1">
        {TABS.map((tab) => (
          <li className="flex shrink-0 items-center" key={tab.value}>
            <button
              aria-current={tab.value === selected ? 'true' : undefined}
              className={tabClass}
              onClick={() => {
                if (tab.value !== selected) {
                  onSelect(tab.value)
                }
              }}
              type="button"
            >
              <tab.icon aria-hidden="true" className="size-4 shrink-0" />
              <span className="truncate">{tab.label}</span>
            </button>
          </li>
        ))}
      </ul>
    </nav>
  )
}

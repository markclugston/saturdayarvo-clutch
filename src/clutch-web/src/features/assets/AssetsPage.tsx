import { useQuery } from '@tanstack/react-query'
import { Plus } from 'lucide-react'
import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { Chip } from '@/components/ui/chip'
import { ErrorMessage } from '@/components/ui/error-message'
import {
  DeleteButton, EditButton, ListActionsCell, ListActionsHeader, ListBody, ListCard, ListCell, ListHead,
  ListHeaderCell, ListLoadError, ListLoading, ListRow, ListTable,
} from '@/components/ui/list'
import { PageHeading } from '@/components/ui/page-heading'
import { getCurrencies } from '@/features/accounts/api'
import { formatDisplayDate } from '@/features/mortgages/loanDraft'
import type { AssetList, Currency } from '@/lib/api/schemas'
import { formatCurrencyAmount } from '@/lib/formatCurrencyAmount'
import { assetsQueryKey, listAssets } from './api'
import { DeleteAssetDialog } from './DeleteAssetDialog'

export const LOAD_FAILED_MESSAGE = 'We couldn’t load your assets. Please try again.'
export const UNSUPPORTED_CURRENCY_MESSAGE = 'An asset has a currency that is not supported.'
export const SAVINGS_DESCRIPTION = 'Calculated from your accounts'
export const SYSTEM_ASSET_LABEL = 'System asset calculated from your accounts'

type AssetsPageProps = {
  onAdd: () => void
  onOpen: (assetId: string) => void
}

export function AssetsPage({ onAdd, onOpen }: AssetsPageProps) {
  const assets = useQuery({ queryKey: assetsQueryKey, queryFn: listAssets })
  const currencies = useQuery({ queryKey: ['currencies'], queryFn: getCurrencies })

  let content
  if (assets.isPending || currencies.isPending) {
    content = <ListLoading>Loading assets…</ListLoading>
  } else if (assets.isError || currencies.isError) {
    content = (
      <ListLoadError
        onRetry={() => {
          void assets.refetch()
          void currencies.refetch()
        }}
      >
        {LOAD_FAILED_MESSAGE}
      </ListLoadError>
    )
  } else {
    content = <AssetTable currencies={currencies.data} list={assets.data} onOpen={onOpen} />
  }

  return (
    // A size container, so the name cap can follow the list's width.
    <section aria-labelledby="assets-heading" className="@container space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <PageHeading id="assets-heading">Assets</PageHeading>
        <Button onClick={onAdd} type="button">
          <Plus aria-hidden="true" />
          Add Asset
        </Button>
      </div>
      {content}
    </section>
  )
}

type AssetTableProps = {
  list: AssetList
  currencies: Currency[]
  onOpen: (assetId: string) => void
}

function AssetTable({ list, currencies, onOpen }: AssetTableProps) {
  const [pendingDelete, setPendingDelete] = useState<{ id: string; name: string } | null>(null)
  const minorUnits = new Map(currencies.map((currency) => [currency.code, currency.minorUnits]))

  if (list.assets.some((asset) => !minorUnits.has(asset.currencyCode))) {
    return <ErrorMessage>{UNSUPPORTED_CURRENCY_MESSAGE}</ErrorMessage>
  }

  return (
    <>
      {pendingDelete && (
        <DeleteAssetDialog asset={pendingDelete} onClose={() => setPendingDelete(null)} />
      )}
      <ListCard label="Assets">
        <ListTable caption="Your assets with their latest valuations and totals by currency">
          <ListHead>
            <tr>
              <ListHeaderCell>Name</ListHeaderCell>
              {/* Takes the spare width, so the name column is no wider than its names. */}
              <ListHeaderCell className="w-full">Description</ListHeaderCell>
              <ListHeaderCell numeric>
                {/* Valuation and actions keep a share of the list's width, so they are not squeezed. */}
                <span className="block min-w-[18cqw]">Valuation</span>
              </ListHeaderCell>
              <ListActionsHeader />
            </tr>
          </ListHead>
          <ListBody>
            {list.assets.map((asset) => {
              const description = asset.isSystem ? SAVINGS_DESCRIPTION : asset.description
              return (
                <ListRow key={asset.isSystem ? `savings-${asset.currencyCode}` : asset.id}>
                  <ListCell>
                    <span className="flex items-center gap-2">
                      {/* The name grows until the other columns need the rest: valuation and actions (27cqw), then
                          the description at its minimum and the padding (21rem). Never capped below 14rem. */}
                      <span
                        className="block max-w-[max(14rem,calc(73cqw-21rem))] truncate font-medium"
                        title={asset.name}
                      >
                        {asset.name}
                      </span>
                      {asset.isSystem && (
                        <>
                          <Chip aria-hidden="true" className="shrink-0 whitespace-nowrap">System</Chip>
                          <span className="sr-only">{SYSTEM_ASSET_LABEL}</span>
                        </>
                      )}
                    </span>
                  </ListCell>
                  <ListCell>
                    {description && (
                      // At least 12rem and at most 18rem, whatever the text's length.
                      <span className="block min-w-48 max-w-72">
                        <span className="block w-0 min-w-full truncate text-fg-secondary" title={description}>
                          {description}
                        </span>
                      </span>
                    )}
                  </ListCell>
                  <ListCell numeric>
                    <span className="block">
                      {formatCurrencyAmount(
                        asset.latestValuation.value.toFixed(minorUnits.get(asset.currencyCode)),
                        asset.currencyCode,
                      )}
                    </span>
                    {asset.latestValuation.valuationDate && (
                      <span className="block text-xs text-fg-secondary">
                        {formatDisplayDate(asset.latestValuation.valuationDate)}
                      </span>
                    )}
                  </ListCell>
                  {/* Savings is calculated from the accounts, so it offers no Edit or Delete (050 FR-006). */}
                  <ListActionsCell>
                    {!asset.isSystem && (
                      <span className="flex min-w-[9cqw] justify-end">
                        <EditButton label={`Edit ${asset.name}`} onClick={() => onOpen(asset.id)} />
                        <DeleteButton
                          label={`Delete ${asset.name}`}
                          onClick={() => setPendingDelete({ id: asset.id, name: asset.name })}
                        />
                      </span>
                    )}
                  </ListActionsCell>
                </ListRow>
              )
            })}
          </ListBody>
          <tfoot>
            {list.totals.map((total) => (
              <tr className="bg-raised font-semibold" key={total.currencyCode}>
                <th className="px-3 py-2" colSpan={2} scope="row">Total {total.currencyCode}</th>
                <ListCell numeric>
                  {formatCurrencyAmount(total.totalValue, total.currencyCode)}
                </ListCell>
                <td />
              </tr>
            ))}
          </tfoot>
        </ListTable>
      </ListCard>
    </>
  )
}

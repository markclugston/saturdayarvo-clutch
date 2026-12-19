import { Feather, MessageSquarePlus } from 'lucide-react'
import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { CardHeader } from '@/components/ui/card'
import { Checkbox } from '@/components/ui/checkbox'
import {
  ListActionsCell, ListActionsHeader, ListBody, ListCard, ListCell, ListHead, ListHeaderCell, ListRow, ListTable,
} from '@/components/ui/list'
import { Tooltip } from '@/components/ui/tooltip'
import type { BudgetReview, BudgetTransaction, TransactionNote } from '@/lib/api/schemas'
import { AllocationConfidence } from './AllocationConfidence'
import { CategoryPill } from './CategoryPill'
import { dateText, money } from './format'
import { monthLabel } from './months'
import { TransactionNoteDialog } from './TransactionNoteDialog'

/** The most transactions one request moves (data-model.md allocation rules). */
export const MAXIMUM_SELECTION = 500

type BudgetTransactionsCardProps = {
  summary: BudgetReview
  month: string
  items: BudgetTransaction[]
  /** The ids of the selected transactions. */
  selected: string[]
  onSelectedChange: (ids: string[]) => void
}

/**
 * The month's transactions in the category. A list per §12 except for the approved differences in
 * the 071 plan: a selection column with a bulk bar, and the category shown as a pill that opens the picker.
 * The row action adds a note or edits the row's; each note is a line under the account that opens it (077).
 */
export function BudgetTransactionsCard({ summary, month, items, selected, onSelectedChange }: BudgetTransactionsCardProps) {
  const chosen = items.filter((item) => selected.includes(item.id))
  const allSelected = items.length > 0 && chosen.length === items.length
  const tooMany = chosen.length > MAXIMUM_SELECTION
  // The row and note as they were when opened, so a save sends the version the user saw.
  const [noting, setNoting] = useState<{ item: BudgetTransaction, note?: TransactionNote }>()

  if (items.length === 0) {
    return (
      <section aria-label="Transactions" className="space-y-3">
        <CardHeader as="h2" description={`0 transactions in ${monthLabel(month)}`} title="Transactions" />
        <p className="text-fg-secondary">Choose another month or category to review its transactions.</p>
      </section>
    )
  }

  function toggle(id: string) {
    onSelectedChange(selected.includes(id) ? selected.filter((item) => item !== id) : [...selected, id])
  }

  return (
    <>
      <ListCard
        label="Transactions"
        nested
        title={(
          <CardHeader
            action={chosen.length > 0 ? (
              <div className="flex flex-wrap items-center justify-end gap-3" data-testid="budget-bulk-bar">
                <p className="text-sm font-medium">{chosen.length} Selected</p>
                <CategoryPill disabled={tooMany} month={month} summary={summary} transactions={chosen} />
              </div>
            ) : undefined}
            as="h2"
            description={`${items.length} ${items.length === 1 ? 'transaction' : 'transactions'} in ${monthLabel(month)}`}
            title="Transactions"
          >
            {tooMany && <p className="text-sm text-danger" role="alert">Select 500 or fewer transactions.</p>}
          </CardHeader>
        )}
      >
        <ListTable caption="Transactions">
          <ListHead>
            <tr>
              <ListHeaderCell className="w-0">
                <Checkbox
                  aria-label="Select All Transactions"
                  // Its 40px target takes the header cell's padding, so the header keeps its height.
                  className="-my-2"
                  checked={allSelected}
                  indeterminate={!allSelected && chosen.length > 0}
                  onCheckedChange={() => onSelectedChange(allSelected ? [] : items.map((item) => item.id))}
                />
              </ListHeaderCell>
              <ListHeaderCell>Date</ListHeaderCell>
              <ListHeaderCell>Description</ListHeaderCell>
              <ListHeaderCell>Category</ListHeaderCell>
              <ListHeaderCell numeric>Confidence</ListHeaderCell>
              <ListHeaderCell numeric>Amount</ListHeaderCell>
              <ListActionsHeader />
            </tr>
          </ListHead>
          <ListBody>
            {items.map((item) => (
              <ListRow key={item.id}>
                <ListCell>
                  <Checkbox
                    aria-label={`Select ${item.description}`}
                    checked={selected.includes(item.id)}
                    onCheckedChange={() => toggle(item.id)}
                  />
                </ListCell>
                <ListCell className="whitespace-nowrap">{dateText(item.transactionDate)}</ListCell>
                <ListCell className="w-full">
                  {/* Adds nothing to the column's content width, so its lines fill the column and truncate. */}
                  <div className="w-0 min-w-[max(100%,12rem)]">
                    <span className="block truncate font-medium" title={item.description}>{item.description}</span>
                    <span className="block truncate text-xs text-fg-secondary" title={item.accountDescription}>
                      {item.accountDescription}
                    </span>
                    {item.notes.map((note) => (
                      <button
                        aria-label={`Edit Note: ${note.text}`}
                        className="block w-full cursor-pointer rounded-chip text-left text-xs italic text-fg-secondary focus-visible:focus-ring"
                        key={note.id}
                        onClick={() => setNoting({ item, note })}
                        type="button"
                      >
                        <span className="block truncate">{note.text}</span>
                      </button>
                    ))}
                  </div>
                </ListCell>
                <ListCell><CategoryPill month={month} summary={summary} transactions={[item]} /></ListCell>
                <ListCell numeric><AllocationConfidence allocation={item.allocation} confidencePercent={item.confidencePercent} /></ListCell>
                <ListCell numeric>{money(item.amount)}</ListCell>
                <ListActionsCell>
                  {item.noteCoverages.length > 0 && (
                    <Tooltip content={item.notes.length > 0 ? 'Edit Note' : 'Add Note'}>
                      <Button
                        aria-label={item.notes.length > 0 ? `Edit Note for ${item.description}` : `Add Note to ${item.description}`}
                        onClick={() => setNoting({ item })}
                        size="icon"
                        type="button"
                        variant="tertiary"
                      >
                        {item.notes.length > 0
                        ? <Feather aria-hidden="true" className="size-4" />
                        : <MessageSquarePlus aria-hidden="true" className="size-4" />}
                      </Button>
                    </Tooltip>
                  )}
                </ListActionsCell>
              </ListRow>
            ))}
          </ListBody>
        </ListTable>
      </ListCard>
      {noting && (
        <TransactionNoteDialog item={noting.item} month={month} note={noting.note} onClose={() => setNoting(undefined)} />
      )}
    </>
  )
}

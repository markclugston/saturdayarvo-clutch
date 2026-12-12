import { ListBody, ListCard, ListCell, ListHead, ListHeaderCell, ListRow, ListTable } from '@/components/ui/list'
import { sumAmounts, type BreakdownEntry } from './budgetTree'
import { money } from './format'
import { SelectableRow } from './CategoryOverviewCard'

type BreakdownCardProps = {
  entries: BreakdownEntry[]
  onSelect: (id: string) => void
}

/**
 * A category's direct subcategories, led by its own spend (FR-009). A list per §12 except that a
 * subcategory row is clickable as a whole (approved difference, 071 plan); the own-spend row is not.
 */
export function BreakdownCard({ entries, onSelect }: BreakdownCardProps) {
  return (
    <ListCard label="Subcategory Breakdown" nested>
      <ListTable caption="Subcategory Breakdown">
        <ListHead>
          <tr>
            <ListHeaderCell>Subcategory</ListHeaderCell>
            <ListHeaderCell numeric>Transactions</ListHeaderCell>
            <ListHeaderCell numeric>Total</ListHeaderCell>
          </tr>
        </ListHead>
        <ListBody>
          {entries.map((entry) => entry.direct ? (
            <ListRow key={`${entry.id}:direct`}>
              <ListCell className="font-medium">{entry.name}</ListCell>
              <ListCell numeric>{entry.count}</ListCell>
              <ListCell numeric>{money(entry.total)}</ListCell>
            </ListRow>
          ) : (
            <SelectableRow key={entry.id} onSelect={onSelect} row={entry} />
          ))}
        </ListBody>
        <tfoot>
          <tr className="bg-raised font-semibold">
            <th className="px-3 py-2" scope="row">Total</th>
            <ListCell numeric>{entries.reduce((sum, entry) => sum + entry.count, 0)}</ListCell>
            <ListCell numeric>{money(sumAmounts(entries.map((entry) => entry.total)))}</ListCell>
          </tr>
        </tfoot>
      </ListTable>
    </ListCard>
  )
}

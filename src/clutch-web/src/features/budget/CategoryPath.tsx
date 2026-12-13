import { ChevronRight } from 'lucide-react'
import { Fragment } from 'react'
import type { PathPart } from './budgetTree'

type CategoryPathProps = {
  /** From the top level down to the open category. */
  path: PathPart[]
  /** Opens a category; null returns to the overview. */
  onSelect: (key: string | null) => void
}

const LINK = 'inline-flex min-h-10 min-w-10 items-center justify-center rounded-control px-1 text-primary hover:bg-hover focus-visible:focus-ring'

/**
 * The breadcrumb under the Budget heading (073 FR-006). Its links keep a 40px pressable box; the list's
 * negative margin takes up the space above and below the text, so the text sits where a description would.
 */
export function CategoryPath({ path, onSelect }: CategoryPathProps) {
  return (
    <nav aria-label="Category Path" className="mt-2">
      <ol className="-my-2.5 flex flex-wrap items-center gap-1 text-sm">
        <li>
          <button className={LINK} onClick={() => onSelect(null)} type="button">
            Budget
          </button>
        </li>
        {path.map((part, index) => (
          <Fragment key={part.id}>
            <li aria-hidden="true"><ChevronRight className="size-4 text-fg-secondary" /></li>
            <li>
              {index === path.length - 1 ? (
                <span aria-current="page" className="px-1 font-medium">{part.name}</span>
              ) : (
                <button className={LINK} onClick={() => onSelect(part.id)} type="button">
                  {part.name}
                </button>
              )}
            </li>
          </Fragment>
        ))}
      </ol>
    </nav>
  )
}

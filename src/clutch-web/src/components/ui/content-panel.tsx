import type { ComponentPropsWithoutRef } from 'react'
import { cn } from '@/lib/utils'

type ContentPanelProps = ComponentPropsWithoutRef<'main'> & {
  /** Let the content use the full panel width instead of the readable max width. */
  wide?: boolean
}

export function ContentPanel({ className, children, wide = false, ...props }: ContentPanelProps) {
  return (
    // `relative` keeps absolutely placed content, such as screen-reader text, inside the panel's scroll;
    // without it that text stretches the page and gives it a second scrollbar.
    <main
      className={cn('relative m-2 flex min-h-0 min-w-0 flex-1 flex-col overflow-y-auto rounded-panel bg-content p-4 lg:m-3 xl:p-6', className)}
      {...props}
    >
      <div className={cn('mx-auto flex w-full flex-1 flex-col', !wide && 'max-w-5xl')}>{children}</div>
    </main>
  )
}

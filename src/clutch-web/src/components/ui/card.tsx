import { createElement, type ComponentPropsWithoutRef, type ReactNode } from 'react'
import { cn } from '@/lib/utils'

type CardProps = Omit<ComponentPropsWithoutRef<'div'>, 'onSubmit'> & {
  as?: 'section' | 'form' | 'div'
  onSubmit?: ComponentPropsWithoutRef<'form'>['onSubmit']
  noValidate?: boolean
}

export function Card({ as = 'div', className, ...props }: CardProps) {
  return createElement(as, {
    'data-slot': 'card',
    className: cn('rounded-card bg-card p-3 xl:p-5', className),
    ...props,
  })
}

type CardTitleProps = ComponentPropsWithoutRef<'h2'> & { as: 'h2' | 'h3' }

export function CardTitle({ as: Heading, className, ...props }: CardTitleProps) {
  return <Heading className={cn('text-base font-semibold', className)} {...props} />
}

/** A card's subtitle: secondary text directly under its title. */
export function CardDescription({ className, ...props }: ComponentPropsWithoutRef<'p'>) {
  return <p className={cn('text-sm text-fg-secondary', className)} {...props} />
}

type CardHeaderProps = {
  title: ReactNode
  /** The title's heading level. */
  as: 'h2' | 'h3'
  /** The title's id, for a card labelled by its heading. */
  titleId?: string
  /** Secondary text directly under the title. */
  description?: ReactNode
  /** Extra content under the title, such as an info tip or a summary figure. */
  children?: ReactNode
  /** Controls at the top right, level with the title's top. */
  action?: ReactNode
  className?: string
}

/**
 * The standard card header: title at the card's top edge, an optional subtitle under it and
 * optional controls at the top right. A card's sections below it are spaced 12px apart (`space-y-3`).
 */
export function CardHeader({ title, as, titleId, description, children, action, className }: CardHeaderProps) {
  return (
    <div className={cn('flex items-start justify-between gap-3', className)} data-slot="card-header">
      <div className="min-w-0">
        <CardTitle as={as} className="break-words" id={titleId}>{title}</CardTitle>
        {description !== undefined && <CardDescription>{description}</CardDescription>}
        {children}
      </div>
      {action !== undefined && <div className="flex shrink-0 items-center gap-2">{action}</div>}
    </div>
  )
}

export function CardFooter({ className, ...props }: ComponentPropsWithoutRef<'div'>) {
  return <div className={cn('hairline-t pt-3', className)} {...props} />
}

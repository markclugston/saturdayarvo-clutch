import { Checkbox as CheckboxPrimitive } from '@base-ui/react/checkbox'
import { Check, Minus } from 'lucide-react'
import { cn } from '@/lib/utils'

/**
 * A small checkbox in the shadcn style: a 16px box, outlined when clear and filled when checked or
 * mixed. The control around it is 40px, the touch target size (style guide §5).
 */
function Checkbox({ className, indeterminate, ...props }: CheckboxPrimitive.Root.Props) {
  return (
    <CheckboxPrimitive.Root
      className={cn(
        'group inline-flex size-10 shrink-0 cursor-pointer items-center justify-center rounded-chip align-middle focus-visible:focus-ring',
        className,
      )}
      data-slot="checkbox"
      indeterminate={indeterminate}
      {...props}
    >
      <span
        className={cn(
          'flex size-4 items-center justify-center radius-checkbox transition-colors',
          'group-data-[unchecked]:hairline-control group-data-[unchecked]:bg-card',
          'group-data-[checked]:bg-primary group-data-[checked]:text-primary-contrast',
          'group-data-[indeterminate]:bg-primary group-data-[indeterminate]:text-primary-contrast',
        )}
      >
        <CheckboxPrimitive.Indicator className="flex">
          {indeterminate
            ? <Minus aria-hidden="true" className="size-3" strokeWidth={3} />
            : <Check aria-hidden="true" className="size-3" strokeWidth={3} />}
        </CheckboxPrimitive.Indicator>
      </span>
    </CheckboxPrimitive.Root>
  )
}

export { Checkbox }

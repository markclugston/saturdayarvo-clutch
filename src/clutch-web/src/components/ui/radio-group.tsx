import { Radio as RadioPrimitive } from '@base-ui/react/radio'
import { RadioGroup as RadioGroupPrimitive } from '@base-ui/react/radio-group'
import { cn } from '@/lib/utils'

/** A set of radios of which one is chosen; arrow keys move the choice. */
function RadioGroup({ className, ...props }: RadioGroupPrimitive.Props) {
  return <RadioGroupPrimitive className={cn('flex flex-col', className)} data-slot="radio-group" {...props} />
}

/**
 * A small radio in the shadcn style, matching the checkbox: a 16px circle, outlined when clear and
 * filled when chosen, inside a 40px touch target (style guide §5).
 */
function RadioGroupItem({ className, ...props }: RadioPrimitive.Root.Props) {
  return (
    <RadioPrimitive.Root
      className={cn(
        'group inline-flex size-10 shrink-0 cursor-pointer items-center justify-center rounded-chip align-middle focus-visible:focus-ring data-[disabled]:cursor-default data-[disabled]:opacity-50',
        className,
      )}
      data-slot="radio-group-item"
      {...props}
    >
      <span
        className={cn(
          'flex size-4 items-center justify-center rounded-full transition-colors',
          'group-data-[unchecked]:hairline-control group-data-[unchecked]:bg-card',
          'group-data-[checked]:bg-primary',
        )}
      >
        <RadioPrimitive.Indicator className="size-1.5 rounded-full bg-primary-contrast" />
      </span>
    </RadioPrimitive.Root>
  )
}

export { RadioGroup, RadioGroupItem }

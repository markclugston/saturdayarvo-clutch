import { ChevronDown, CircleAlert } from 'lucide-react'
import type { ComponentPropsWithoutRef, ReactNode } from 'react'
import { cn } from '@/lib/utils'

type FieldCommon = {
  id: string
  label: string
  error?: string
  description?: { id: string; text: string }
  describedBy?: string
  /** Use the lighter card tone for the field, for fields sitting on the content panel background. */
  onPanel?: boolean
  /** Dim the field and its label while it is disabled, as a disabled button is. */
  dimWhenDisabled?: boolean
}

type InputFieldProps = FieldCommon
  & Omit<ComponentPropsWithoutRef<'input'>, 'id' | 'children'>
  & {
    as?: 'input'
    /** Marks a number whose `inputMode` does not say so, so it is still right aligned. */
    numeric?: boolean
  }

type SelectFieldProps = FieldCommon
  & Omit<ComponentPropsWithoutRef<'select'>, 'id'>
  & { as: 'select'; children: ReactNode }

/** Wraps and grows with its text, so the whole value is in view. */
type TextareaFieldProps = FieldCommon
  & Omit<ComponentPropsWithoutRef<'textarea'>, 'id' | 'children'>
  & { as: 'textarea' }

type FloatingFieldProps = InputFieldProps | SelectFieldProps | TextareaFieldProps

// Every field is the same height as a button (40px) with the same value font size.
const controlClass =
  'peer h-10 w-full rounded-control bg-transparent px-3 pt-[18px] pb-1.5 text-sm leading-4 text-fg placeholder:text-transparent focus-visible:focus-ring'
const selectControlClass = cn(
  controlClass,
  'appearance-none pr-9 [&>option]:bg-raised [&>option]:text-fg',
  '[&>optgroup]:bg-raised [&>optgroup]:text-fg [&>optgroup>option]:bg-raised [&>optgroup>option]:text-fg',
)
// One line is the height of the other fields; more lines grow it below the floated label.
const textareaControlClass = cn(controlClass, 'field-sizing-content block h-auto min-h-10 resize-none break-words')
const dimmedControlClass = 'disabled:cursor-not-allowed disabled:opacity-50'
const dimmedLabelClass = 'peer-disabled:opacity-50'
// Text inputs: the label rests in the middle and floats to the top on focus or when filled.
const labelClass =
  'pointer-events-none absolute left-3 top-2.5 origin-left text-sm text-fg-secondary transition-[color,transform] duration-150 ease-out peer-focus:[transform:translateY(-0.5rem)_scale(0.75)] peer-not-placeholder-shown:[transform:translateY(-0.5rem)_scale(0.75)]'
// Selects always show a value, so their label stays small at the top.
const selectLabelClass =
  'pointer-events-none absolute left-3 top-1.5 text-[0.625rem] leading-none text-fg-secondary'

export function FloatingField(props: FloatingFieldProps) {
  const { id, label, error, description, describedBy, onPanel, dimWhenDisabled } = props
  const errorId = error ? `${id}-error` : undefined
  const ariaDescribedBy = [describedBy, description?.id, errorId].filter(Boolean).join(' ') || undefined
  const invalid = error ? true : undefined
  const dimmed = dimWhenDisabled ? dimmedControlClass : undefined

  let control: ReactNode
  let wrapperClassName: string | undefined
  let isSelect = false
  if (props.as === 'select') {
    const { as, label: _label, error: _error, description: _description, describedBy: _describedBy, onPanel: _onPanel, dimWhenDisabled: _dimWhenDisabled, className, children, ...rest } = props
    void [as, _label, _error, _description, _describedBy, _onPanel, _dimWhenDisabled]
    wrapperClassName = className
    isSelect = true
    control = (
      <select aria-describedby={ariaDescribedBy} aria-invalid={invalid} className={cn(selectControlClass, dimmed)} {...rest}>
        {children}
      </select>
    )
  } else if (props.as === 'textarea') {
    const { as, label: _label, error: _error, description: _description, describedBy: _describedBy, onPanel: _onPanel, dimWhenDisabled: _dimWhenDisabled, className, ...rest } = props
    void [as, _label, _error, _description, _describedBy, _onPanel, _dimWhenDisabled]
    wrapperClassName = className
    control = (
      <textarea
        aria-describedby={ariaDescribedBy}
        aria-invalid={invalid}
        className={cn(textareaControlClass, dimmed)}
        placeholder=" "
        rows={1}
        {...rest}
      />
    )
  } else {
    const { as, label: _label, error: _error, description: _description, describedBy: _describedBy, onPanel: _onPanel, dimWhenDisabled: _dimWhenDisabled, className, numeric, ...rest } = props
    void [as, _label, _error, _description, _describedBy, _onPanel, _dimWhenDisabled]
    wrapperClassName = className
    // Numeric and currency entry controls are right aligned (WEB-001).
    const alignRight = numeric || rest.type === 'number'
      || rest.inputMode === 'numeric' || rest.inputMode === 'decimal'
    control = (
      <input
        aria-describedby={ariaDescribedBy}
        aria-invalid={invalid}
        className={cn(controlClass, alignRight && 'text-right tabular-nums', dimmed)}
        placeholder=" "
        {...rest}
      />
    )
  }

  return (
    <div className={cn('min-w-0', wrapperClassName)}>
      <div className={cn('relative rounded-control', onPanel ? 'bg-card' : 'bg-raised')}>
        {control}
        {isSelect && (
          <ChevronDown aria-hidden="true" className="pointer-events-none absolute right-3 top-1/2 size-4 -translate-y-1/2 text-fg-secondary" />
        )}
        <label
          className={cn(isSelect ? selectLabelClass : labelClass, dimWhenDisabled && dimmedLabelClass)}
          htmlFor={id}
        >
          {label}
        </label>
      </div>
      {description && (
        <p className="mt-1 px-1 text-xs text-fg-secondary" id={description.id}>{description.text}</p>
      )}
      {error && (
        <p className="mt-1 flex items-start gap-2 px-1 text-xs text-danger" id={errorId}>
          <CircleAlert aria-hidden="true" className="mt-0.5 size-4 shrink-0" />
          <span>{error}</span>
        </p>
      )}
    </div>
  )
}

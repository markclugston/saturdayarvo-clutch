import { useRef, useState, type KeyboardEvent } from 'react'
import { Chip } from './chip'

type TagFieldProps = {
  id: string
  /** Entries in the order they were added. */
  values: readonly string[]
  placeholder: string
  /** Ids of the text that describes the input. */
  describedBy?: string
  invalid?: boolean
  /** The id of the message about an entry, if there is one. */
  messageId?: (index: number) => string | undefined
  /** Returns false to refuse the entry, which then stays in the input. */
  onAdd: (text: string) => boolean
  onRemove: (index: number) => void
}

/**
 * Typed entries as removable chips, sharing one box with the input that adds them on Enter.
 * Label the input with a `label` for `id`; disable it with an enclosing `fieldset`.
 */
export function TagField({
  id, values, placeholder, describedBy, invalid, messageId, onAdd, onRemove,
}: TagFieldProps) {
  const [text, setText] = useState('')
  const input = useRef<HTMLInputElement>(null)

  function addOnEnter(event: KeyboardEvent<HTMLInputElement>) {
    // An Enter that completes an input method composition is not an entry.
    if (event.key !== 'Enter' || event.nativeEvent.isComposing) {
      return
    }
    // Enter adds a tag; it never submits the form around the field.
    event.preventDefault()
    if (onAdd(text)) {
      setText('')
    }
  }

  return (
    <div className="hairline flex flex-wrap items-center gap-2 rounded-control p-2">
      {values.map((value, index) => (
        <Chip
          aria-describedby={messageId?.(index)}
          className="max-w-full wrap-anywhere"
          key={value}
          onRemove={() => {
            onRemove(index)
            input.current?.focus()
          }}
        >
          {value}
        </Chip>
      ))}
      <input
        aria-describedby={describedBy}
        aria-invalid={invalid || undefined}
        autoComplete="off"
        className="h-8 min-w-40 flex-1 rounded-control bg-transparent px-2 text-sm text-fg placeholder:text-fg-secondary focus-visible:focus-ring disabled:cursor-not-allowed disabled:opacity-50"
        id={id}
        onChange={(event) => setText(event.currentTarget.value)}
        onKeyDown={addOnEnter}
        placeholder={placeholder}
        ref={input}
        value={text}
      />
    </div>
  )
}

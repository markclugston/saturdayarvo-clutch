import { useEffect, useRef, useState, type FormEvent, type ReactNode } from 'react'
import { Button } from '@/components/ui/button'
import { CardTitle } from '@/components/ui/card'
import { FloatingField } from '@/components/ui/floating-field'
import type { CurrencyAmountFormat } from '@/lib/api/schemas'
import type { ImportMapping } from './api'
import {
  amountModes,
  columnLabel,
  dateFormats,
  importMappingLabels as labels,
  incomingSigns,
  numberFormatLabel,
} from './importMappingLabels'
import {
  fieldsFromMapping,
  importSettingFieldNames,
  toImportMapping,
  validateImportSetting,
  type ImportSettingErrors,
  type ImportSettingFields,
} from './importSettingValidation'

type ImportMappingFormProps = {
  headers: string[] | null
  amountFormats: CurrencyAmountFormat[]
  /** Names of every setting the user can see, which a new name must differ from. */
  existingNames: string[]
  onSubmit: (settingName: string, mapping: ImportMapping) => void
  /** The selected setting's values to start from. */
  initialMapping?: ImportMapping | null
  /** Why the server rejected the last submission, by field. */
  serverErrors?: ImportSettingErrors
  disabled?: boolean
  busy?: boolean
}

const fieldIds: Record<keyof ImportSettingFields, string> = {
  settingName: 'import-setting-name',
  dateColumn: 'import-date-column',
  descriptionColumn: 'import-description-column',
  dateFormat: 'import-date-format',
  amountMode: 'import-amount-mode',
  signedAmountColumn: 'signed-amount-column',
  incomingSign: 'incoming-sign',
  incomingAmountColumn: 'incoming-amount-column',
  outgoingAmountColumn: 'outgoing-amount-column',
  amountColumn: 'amount-column',
  directionColumn: 'direction-column',
  incomingDirectionValue: 'incoming-direction-value',
  outgoingDirectionValue: 'outgoing-direction-value',
  balanceColumn: 'import-balance-column',
  numberFormat: 'number-format',
}

const columnFields = [
  'dateColumn', 'descriptionColumn', 'signedAmountColumn', 'incomingAmountColumn',
  'outgoingAmountColumn', 'amountColumn', 'directionColumn', 'balanceColumn',
] as const

export function ImportMappingForm({
  headers,
  amountFormats,
  existingNames,
  onSubmit,
  initialMapping = null,
  serverErrors,
  disabled = false,
  busy = false,
}: ImportMappingFormProps) {
  const form = useRef<HTMLFormElement>(null)
  const numberFormats = amountFormats.map((format) => format.id)
  const [initialFields] = useState(() => fieldsFromMapping(initialMapping, numberFormats))
  const [fields, setFields] = useState(initialFields)
  /** The values last submitted: rules are shown from then on. */
  const [submitted, setSubmitted] = useState<ImportSettingFields | null>(null)

  const validate = (values: ImportSettingFields) => validateImportSetting(values, {
    headerCount: headers?.length ?? null,
    numberFormats,
    existingNames,
  })
  // A server error stays until its field changes from what was sent.
  const outstanding = Object.fromEntries(Object.entries(serverErrors ?? {}).filter(([field]) => {
    const name = field as keyof ImportSettingFields
    return submitted !== null && fields[name] === submitted[name]
  })) as ImportSettingErrors
  const errors: ImportSettingErrors = submitted
    ? { ...outstanding, ...validate(fields) }
    : {}

  function focusFirstInvalid(invalid: ImportSettingErrors) {
    const first = importSettingFieldNames.find((name) => invalid[name])
    if (first) {
      form.current?.querySelector<HTMLElement>(`#${fieldIds[first]}`)?.focus()
    }
  }

  // Compared by content, so focus moves once for each new server response.
  const serverErrorKey = JSON.stringify(serverErrors ?? {})
  useEffect(() => {
    focusFirstInvalid(JSON.parse(serverErrorKey) as ImportSettingErrors)
  }, [serverErrorKey])

  function set<Name extends keyof ImportSettingFields>(name: Name, value: ImportSettingFields[Name]) {
    setFields((current) => ({ ...current, [name]: value }))
  }

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!headers || disabled || busy) {
      return
    }

    setSubmitted(fields)
    const invalid = validate(fields)
    if (Object.keys(invalid).length > 0) {
      focusFirstInvalid(invalid)
      return
    }

    onSubmit(fields.settingName.trim(), toImportMapping(fields))
  }

  // Prefilled and chosen columns stay listed, before a file is read and when it lacks them.
  const referenced = columnFields.flatMap((name) =>
    [initialFields[name], fields[name]].filter((value) => value !== '').map(Number))
  const columns = [...new Set([...(headers?.map((_header, index) => index) ?? []), ...referenced])]
    .sort((a, b) => a - b)
  const columnOptions = columns.map((column) => (
    <option key={column} value={column}>{columnLabel(column, headers)}</option>
  ))

  function columnSelect(name: typeof columnFields[number]) {
    return (
      <ColumnSelect
        error={errors[name]}
        id={fieldIds[name]}
        label={labels[name]}
        onChange={(value) => set(name, value)}
        options={columnOptions}
        value={fields[name]}
      />
    )
  }

  function directionValue(name: 'incomingDirectionValue' | 'outgoingDirectionValue') {
    return (
      <FloatingField
        error={errors[name]}
        id={fieldIds[name]}
        label={labels[name]}
        maxLength={100}
        required
        value={fields[name]}
        onChange={(event) => set(name, event.currentTarget.value)}
      />
    )
  }

  return (
    <form id="import-mapping" className="space-y-5" noValidate onSubmit={submit} ref={form}>
      <CardTitle as="h2">Map CSV Columns</CardTitle>
      {!headers && (
        <p>Choose a CSV file to see its column names and review the import.</p>
      )}
      <FloatingField
        autoComplete="off"
        error={errors.settingName}
        id={fieldIds.settingName}
        label="Setting Name"
        required
        value={fields.settingName}
        onChange={(event) => set('settingName', event.currentTarget.value)}
      />
      <div className="grid gap-4 sm:grid-cols-2">
        {columnSelect('dateColumn')}
        {columnSelect('descriptionColumn')}
        <FloatingField
          as="select"
          error={errors.dateFormat}
          id={fieldIds.dateFormat}
          label={labels.dateFormat}
          required
          value={fields.dateFormat}
          onChange={(event) => set('dateFormat', event.currentTarget.value)}
        >
          <option value="">Confirm the date format</option>
          {dateFormats.map((format) => (
            <option key={format.value} value={format.value}>{format.label}</option>
          ))}
          {initialFields.dateFormat !== ''
            && !dateFormats.some((format) => format.value === initialFields.dateFormat)
            && <option value={initialFields.dateFormat}>{initialFields.dateFormat}</option>}
        </FloatingField>
        <FloatingField
          as="select"
          error={errors.amountMode}
          id={fieldIds.amountMode}
          label={labels.amountMode}
          value={fields.amountMode}
          onChange={(event) =>
            set('amountMode', event.currentTarget.value as ImportMapping['amountMode'])
          }
        >
          {amountModes.map((mode) => (
            <option key={mode.value} value={mode.value}>{mode.label}</option>
          ))}
        </FloatingField>
      </div>

      {fields.amountMode === 'Signed' && (
        <div className="grid gap-4 sm:grid-cols-2">
          {columnSelect('signedAmountColumn')}
          <FloatingField
            as="select"
            error={errors.incomingSign}
            id={fieldIds.incomingSign}
            label={labels.incomingSign}
            required
            value={fields.incomingSign}
            onChange={(event) =>
              set('incomingSign', event.currentTarget.value as ImportSettingFields['incomingSign'])
            }
          >
            <option value="">Confirm the incoming sign</option>
            {incomingSigns.map((sign) => (
              <option key={sign.value} value={sign.value}>{sign.label}</option>
            ))}
          </FloatingField>
          <p className="text-sm text-fg-secondary sm:col-span-2">
            Zero amounts are treated as outgoing.
          </p>
        </div>
      )}

      {fields.amountMode === 'SeparateIncomingOutgoing' && (
        <div className="space-y-2">
          <div className="grid gap-4 sm:grid-cols-2">
            {columnSelect('incomingAmountColumn')}
            {columnSelect('outgoingAmountColumn')}
          </div>
          <p className="text-sm text-fg-secondary">
            The column determines direction; plus or minus signs are ignored. Each row must
            have at most one non-zero amount. Zero in a single populated column uses that
            column's direction; zero in both columns is outgoing.
          </p>
        </div>
      )}

      {fields.amountMode === 'AmountWithDirection' && (
        <div className="grid gap-4 sm:grid-cols-2">
          {columnSelect('amountColumn')}
          {columnSelect('directionColumn')}
          {directionValue('incomingDirectionValue')}
          {directionValue('outgoingDirectionValue')}
        </div>
      )}

      <FloatingField
        as="select"
        description={{
          id: 'import-balance-column-help',
          text: 'The balance is read from the file as supplied and is not calculated.',
        }}
        error={errors.balanceColumn}
        id={fieldIds.balanceColumn}
        label="Balance Column (Optional)"
        value={fields.balanceColumn}
        onChange={(event) => set('balanceColumn', event.currentTarget.value)}
      >
        <option value="">None</option>
        {columnOptions}
      </FloatingField>

      <FloatingField
        as="select"
        description={{
          id: 'number-format-help',
          text: `Format registry: ${amountFormats[0]?.reference} ${amountFormats[0]?.version}.`,
        }}
        error={errors.numberFormat}
        id={fieldIds.numberFormat}
        label={labels.numberFormat}
        required
        value={fields.numberFormat}
        onChange={(event) => set('numberFormat', event.currentTarget.value)}
      >
        <option value="">Select the file's number format</option>
        {amountFormats.map((format) => (
          <option key={format.id} value={format.id}>{numberFormatLabel(format)}</option>
        ))}
      </FloatingField>

      <Button disabled={disabled || busy || !headers} type="submit">
        {busy ? 'Creating Review…' : 'Review Import'}
      </Button>
    </form>
  )
}

type ColumnSelectProps = {
  id: string
  label: string
  value: string
  error?: string
  onChange: (value: string) => void
  options: ReactNode
}

function ColumnSelect({ id, label, value, error, onChange, options }: ColumnSelectProps) {
  return (
    <FloatingField
      as="select"
      error={error}
      id={id}
      label={label}
      required
      value={value}
      onChange={(event) => onChange(event.currentTarget.value)}
    >
      <option value="">Select a column</option>
      {options}
    </FloatingField>
  )
}

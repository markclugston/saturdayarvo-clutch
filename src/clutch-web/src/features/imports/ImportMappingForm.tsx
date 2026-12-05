import type { ReactNode } from 'react'
import { FloatingField } from '@/components/ui/floating-field'
import { StatusChip } from '@/components/ui/status-chip'
import { dateFormatLabel, describeDate, type DateDetection } from './importDateFormats'
import type {
  CsvFileConfigurationErrors,
  CsvFileConfigurationFields,
} from './csvFileConfigurationValidation'
import {
  amountModes,
  columnLabel,
  importMappingLabels as labels,
  incomingSigns,
} from './importMappingLabels'

type ImportMappingFormProps = {
  /** The values on screen, held by the page. */
  fields: CsvFileConfigurationFields
  onChange: (fields: CsvFileConfigurationFields) => void
  /** Whose the selected configuration is, or null when nothing is selected. */
  kind: 'system' | 'user' | null
  /** The selected configuration's own values, whose columns stay listed after a change. */
  savedFields?: CsvFileConfigurationFields
  /** The chosen file's column names, or null without a file. */
  headers: string[] | null
  /** Null when the date format is a saved one or there is nothing to work it out from. */
  dateDetection?: DateDetection | null
  errors?: CsvFileConfigurationErrors
  disabled?: boolean
}

export const csvFileConfigurationFieldIds: Record<keyof CsvFileConfigurationFields, string> = {
  configurationName: 'configuration-name',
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
}
const fieldIds = csvFileConfigurationFieldIds

const columnFields = [
  'dateColumn', 'descriptionColumn', 'signedAmountColumn', 'incomingAmountColumn',
  'outgoingAmountColumn', 'amountColumn', 'directionColumn', 'balanceColumn',
] as const

/** The CSV file configuration panel: its name and every value, in the controls that edit them. */
export function ImportMappingForm({
  fields,
  onChange,
  kind,
  savedFields,
  headers,
  dateDetection = null,
  errors = {},
  disabled = false,
}: ImportMappingFormProps) {
  function set<Name extends keyof CsvFileConfigurationFields>(
    name: Name,
    value: CsvFileConfigurationFields[Name],
  ) {
    onChange({ ...fields, [name]: value })
  }

  // Saved and chosen columns stay listed, before a file is read and when it lacks them.
  const referenced = columnFields.flatMap((name) =>
    [savedFields?.[name] ?? '', fields[name]].filter((value) => value !== '').map(Number))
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
        dimWhenDisabled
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
    <fieldset className="min-w-0 space-y-5" disabled={disabled}>
      <div className="flex flex-wrap items-start gap-3">
        <FloatingField
          autoComplete="off"
          className="grow basis-60"
          dimWhenDisabled
          error={errors.configurationName}
          id={fieldIds.configurationName}
          label="Configuration Name"
          required
          value={fields.configurationName}
          onChange={(event) => set('configurationName', event.currentTarget.value)}
        />
        {kind && (
          <StatusChip className="mt-2.5" status={kind === 'system' ? 'info' : 'neutral'}>
            {kind === 'system' ? 'System Configuration' : 'Your Configuration'}
          </StatusChip>
        )}
      </div>
      <div className="grid gap-4 sm:grid-cols-2">
        {columnSelect('dateColumn')}
        {columnSelect('descriptionColumn')}
        {dateDetection?.kind === 'ambiguous' ? (
          <FloatingField
            as="select"
            description={{
              id: 'import-date-format-help',
              text: 'These dates can be read more than one way.',
            }}
            dimWhenDisabled
            error={errors.dateFormat}
            id={fieldIds.dateFormat}
            label={labels.dateFormat}
            required
            value={fields.dateFormat}
            onChange={(event) => set('dateFormat', event.currentTarget.value)}
          >
            <option value="">Choose the date format</option>
            {dateDetection.options.map(({ format, value, date }) => (
              <option key={format} value={format}>
                {`${dateFormatLabel(format)} — ${value} reads ${describeDate(date)}`}
              </option>
            ))}
          </FloatingField>
        ) : (
          <FloatingField
            description={fields.dateFormat === '' ? undefined : {
              id: 'import-date-format-help',
              text: 'Determined from the file.',
            }}
            dimWhenDisabled
            error={errors.dateFormat}
            id={fieldIds.dateFormat}
            label={labels.dateFormat}
            readOnly
            value={fields.dateFormat === '' ? 'Not Determined Yet' : dateFormatLabel(fields.dateFormat)}
          />
        )}
        <FloatingField
          as="select"
          dimWhenDisabled
          error={errors.amountMode}
          id={fieldIds.amountMode}
          label={labels.amountMode}
          required
          value={fields.amountMode}
          onChange={(event) =>
            set('amountMode', event.currentTarget.value as CsvFileConfigurationFields['amountMode'])
          }
        >
          <option value="">Select an amount mapping</option>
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
            dimWhenDisabled
            error={errors.incomingSign}
            id={fieldIds.incomingSign}
            label={labels.incomingSign}
            required
            value={fields.incomingSign}
            onChange={(event) =>
              set('incomingSign', event.currentTarget.value as CsvFileConfigurationFields['incomingSign'])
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
        dimWhenDisabled
        error={errors.balanceColumn}
        id={fieldIds.balanceColumn}
        label="Balance Column (Optional)"
        value={fields.balanceColumn}
        onChange={(event) => set('balanceColumn', event.currentTarget.value)}
      >
        <option value="">None</option>
        {columnOptions}
      </FloatingField>
    </fieldset>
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
      dimWhenDisabled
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

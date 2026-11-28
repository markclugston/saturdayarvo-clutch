import { StatusChip } from '@/components/ui/status-chip'
import type { CurrencyAmountFormat, ImportSetting } from '@/lib/api/schemas'
import type { ImportMapping } from './api'
import {
  amountModes,
  columnLabel,
  dateFormats,
  importMappingLabels as labels,
  incomingSigns,
  numberFormatLabel,
} from './importMappingLabels'

export const importSettingDetailsId = 'import-setting-details'

type ImportSettingDetailsProps = {
  setting: ImportSetting & { mapping: ImportMapping }
  /** The chosen file's column names, or null without a file. */
  headers: string[] | null
  amountFormats: CurrencyAmountFormat[]
}

export function ImportSettingDetails({ setting, headers, amountFormats }: ImportSettingDetailsProps) {
  return (
    <div className="space-y-3 rounded-control bg-raised p-4 text-sm" id={importSettingDetailsId}>
      <StatusChip status={setting.isSystem ? 'info' : 'neutral'}>
        {setting.isSystem ? 'System Setting' : 'Your Setting'}
      </StatusChip>
      <dl className="space-y-2">
        {describe(setting.mapping, headers, amountFormats).map(([label, value]) => (
          <div className="flex flex-wrap justify-between gap-x-4" key={label}>
            <dt className="text-fg-secondary">{label}</dt>
            <dd className="ml-auto min-w-0 break-words text-right tabular-nums">{value}</dd>
          </div>
        ))}
      </dl>
    </div>
  )
}

// Every value the setting holds, in the order of the entry form.
function describe(
  mapping: ImportMapping,
  headers: string[] | null,
  amountFormats: CurrencyAmountFormat[],
): [string, string][] {
  const column = (value: number | null | undefined) =>
    typeof value === 'number' ? columnLabel(value, headers) : 'None'
  const row = (
    name: 'signedAmountColumn' | 'incomingAmountColumn' | 'outgoingAmountColumn'
      | 'amountColumn' | 'directionColumn',
  ): [string, string] => [labels[name], column(mapping[name])]

  const amountRows: Record<ImportMapping['amountMode'], [string, string][]> = {
    Signed: [
      row('signedAmountColumn'),
      [labels.incomingSign,
        incomingSigns.find((sign) => sign.value === mapping.incomingSign)?.label ?? 'None'],
    ],
    SeparateIncomingOutgoing: [row('incomingAmountColumn'), row('outgoingAmountColumn')],
    AmountWithDirection: [
      row('amountColumn'),
      row('directionColumn'),
      [labels.incomingDirectionValue, mapping.incomingDirectionValue ?? 'None'],
      [labels.outgoingDirectionValue, mapping.outgoingDirectionValue ?? 'None'],
    ],
  }
  const format = amountFormats.find((candidate) => candidate.id === mapping.numberFormat)

  return [
    [labels.dateColumn, column(mapping.dateColumn)],
    [labels.descriptionColumn, column(mapping.descriptionColumn)],
    [labels.dateFormat,
      dateFormats.find((candidate) => candidate.value === mapping.dateFormat)?.label ?? mapping.dateFormat],
    [labels.amountMode,
      amountModes.find((mode) => mode.value === mapping.amountMode)!.label],
    ...amountRows[mapping.amountMode],
    [labels.balanceColumn, column(mapping.balanceColumn)],
    [labels.numberFormat,
      format ? numberFormatLabel(format) : 'Not supported by this account currency'],
  ]
}

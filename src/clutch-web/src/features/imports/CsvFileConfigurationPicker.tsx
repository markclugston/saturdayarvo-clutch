import { FloatingField } from '@/components/ui/floating-field'
import type { CsvFileConfiguration } from '@/lib/api/schemas'

export const csvFileConfigurationPickerId = 'csv-file-configuration'

type CsvFileConfigurationPickerProps = {
  configurations: CsvFileConfiguration[]
  /** The selected configuration's ID, or empty: the system never chooses one. */
  value: string
  onChange: (configurationId: string) => void
  error?: string
  disabled?: boolean
}

export function CsvFileConfigurationPicker({
  configurations, value, onChange, error, disabled = false,
}: CsvFileConfigurationPickerProps) {
  // The group names tell system configurations and the user's own apart without relying on colour.
  const groups = [
    { label: 'System Configurations', items: configurations.filter((item) => item.isSystem) },
    { label: 'Your Configurations', items: configurations.filter((item) => !item.isSystem) },
  ]

  return (
    <FloatingField
      as="select"
      dimWhenDisabled
      disabled={disabled}
      error={error}
      id={csvFileConfigurationPickerId}
      label="CSV File Configuration"
      required
      value={value}
      onChange={(event) => onChange(event.currentTarget.value)}
    >
      <option value="">Select a CSV file configuration</option>
      {groups.filter((group) => group.items.length > 0).map((group) => (
        <optgroup key={group.label} label={group.label}>
          {group.items.map((item) => (
            <option key={item.id} value={item.id}>{item.name}</option>
          ))}
        </optgroup>
      ))}
    </FloatingField>
  )
}

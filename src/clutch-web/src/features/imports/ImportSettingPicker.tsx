import { FloatingField } from '@/components/ui/floating-field'
import type { ImportSetting } from '@/lib/api/schemas'

export const importSettingPickerId = 'import-setting'

type ImportSettingPickerProps = {
  settings: ImportSetting[]
  /** The selected setting's ID, or empty: the system never chooses one. */
  value: string
  onChange: (settingId: string) => void
  error?: string
  disabled?: boolean
}

export function ImportSettingPicker({
  settings, value, onChange, error, disabled = false,
}: ImportSettingPickerProps) {
  // The group names tell system settings and the user's own apart without relying on colour.
  const groups = [
    { label: 'System Settings', settings: settings.filter((setting) => setting.isSystem) },
    { label: 'Your Settings', settings: settings.filter((setting) => !setting.isSystem) },
  ]

  return (
    <FloatingField
      as="select"
      disabled={disabled}
      error={error}
      id={importSettingPickerId}
      label="Import Setting"
      required
      value={value}
      onChange={(event) => onChange(event.currentTarget.value)}
    >
      <option value="">Select an import setting</option>
      {groups.filter((group) => group.settings.length > 0).map((group) => (
        <optgroup key={group.label} label={group.label}>
          {group.settings.map((setting) => (
            <option key={setting.id} value={setting.id}>{setting.name}</option>
          ))}
        </optgroup>
      ))}
    </FloatingField>
  )
}

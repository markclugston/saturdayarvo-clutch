# Contract: Import Settings UI

The pre-review card of `src/clutch-web/src/features/imports/ImportPage.tsx`. Response shapes are validated with zod in `lib/api/schemas.ts`.

## Saved setting mode (default)

| Control | Shape |
|---|---|
| CSV File | Existing chooser |
| Import Setting | `FloatingField` select. Empty option "Select an import setting"; groups "System Settings" and "Your Settings", empty group omitted. Initial value is the remembered setting, else empty |
| View Setting / Hide Setting | Disclosure button (`aria-expanded`); shown when a readable setting is selected |
| Delete Setting | Shown for a selected user setting only |
| Enter New Settings | Opens entry mode |
| Review Import | Primary. Enabled whenever an import can start; missing choices are reported on activation |

## Setting details

- `StatusChip` with the text "System Setting" or "Your Setting".
- Label and value pairs (`dl`), labels as in the form: Transaction Date Column, Description Column, Date Format, Amount Mapping, the fields of that amount mode, Balance Column, Number Format Used in This File. An absent balance column reads "None".
- Columns are numbered from 1: `3: <header>` with a file, `3: Not in This File` beyond its header, `Column 3` without a file.
- Values are right aligned with `tabular-nums`.
- Follows the selection (US3).

## Entry mode

- The drop-down stays; choosing a setting returns to saved setting mode. "Use Saved Setting" also returns.
- `ImportMappingForm` with "Setting Name" first (empty), prefilled from the selected readable setting, otherwise blank. Prefilled columns, including balance, show before a file is chosen.
- `noValidate`; every rule shows on its field, server errors included, and focus moves to the first invalid field.
- Submit "Review Import"; disabled until a file's headers are read (existing).

## Delete dialog (`DeleteDialog`)

| Part | Text |
|---|---|
| Title | Delete Import Setting |
| Description | This permanently deletes “{name}”. Accounts using it will need a new selection. This cannot be undone. |
| Success toast | “{name}” was deleted. |
| Gone | This import setting no longer exists. |
| Failure | The import setting could not be deleted. Please try again. |

After deletion the drop-down is empty and receives focus. Every account's settings query is invalidated, as it is after a successful confirm.

## Messages

| Case | Where | Text |
|---|---|---|
| No setting selected | Drop-down error | Select an import setting. |
| No file | File error | Choose a CSV file to import. |
| Blank name | Name error | Enter a setting name. |
| Long name | Name error | Use 100 characters or fewer. |
| Duplicate name | Name error | A setting with this name already exists. Enter a different name. |
| Identifier | Field error | Do not include account or card numbers. |
| Setting gone | Drop-down error; list reloads, selection empties | This import setting no longer exists. Select another or enter new settings. |
| Unreadable | Drop-down error | This import setting cannot be read. Select another or enter new settings. |
| Does not fit file or currency | Error message | This setting does not match this file or account currency. Select another or enter new settings. |
| Settings loading | Status in card | Loading import settings… |
| Load failed | Error message with "Retry Loading Settings"; drop-down empty | Saved import settings could not be retrieved. Retry, or enter new settings. |

A name taken at confirm uses the existing "preview no longer available" card, which shows the server's message.

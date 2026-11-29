# Contract: CSV File Configuration UI

The pre-review card of `src/clutch-web/src/features/imports/ImportPage.tsx`. Replaces "Saved setting mode", "Setting details" and "Entry mode" of `specs/033-named-import-settings/contracts/import-settings-ui.md`; its delete dialog and messages stay, reworded below. Response shapes are validated with zod in `lib/api/schemas.ts`.

## Card layout

| Order | Control | Shape |
|---|---|---|
| 1 | Heading | "Step 1: Select A CSV File To Import" (labels the file chooser) |
| 2 | Choose CSV File | Existing chooser and status |
| 3 | Heading | "Step 2: Select The Configuration of The CSV File" |
| 4 | CSV File Configuration | `FloatingField` select labelled "CSV File Configuration". Empty option "Select a CSV file configuration"; groups "System Configurations" and "Your Configurations", empty group omitted. Initial value is the remembered configuration, else empty |
| 5 | Delete Configuration | Shown for a selected user configuration |
| 6 | Configuration panel | `ImportMappingForm` fields, always shown |
| 7 | Review button | Primary; label and state below |

No View, Hide, Enter New Settings or Use Saved Setting button.

## Configuration panel

- "Configuration Name" text box first, then the 033 entry controls; controls for other amount layouts are hidden.
- `StatusChip` beside the name: "System Configuration" or "Your Configuration" for a selected configuration; none when nothing is selected.
- Filled from the selected configuration, or blank. An unreadable configuration fills only the name.
- Without a file, column values show as `Column 3`; with one, columns are offered as `3: <header>`.
- Controlled by the page: selecting or clearing a configuration replaces the panel's values, discarding changes without warning. Choosing a new file keeps them.

## Enablement

| Control | Enabled when |
|---|---|
| Drop-down, Delete Configuration, panel fields | A file's header is read, and no request is pending |
| Review button | Header read, Step 2 complete (data-model.md), an import can start, no request pending |

## Review button

| Panel state | Label | Request |
|---|---|---|
| Name (trimmed) and values equal the selected configuration | Review Import | `configurationId` |
| Otherwise, including nothing selected | Save Configuration & Review Import | Changed-configuration forms in the API contract |

- While pending: "Creating Review…" or "Saving & Creating Review…".
- Activation runs UI validation first; errors show on their fields and focus moves to the first one.
- On success after a save: every account's configurations query is invalidated and the saved configuration is selected (`configurationId`).

## Delete dialog (`DeleteDialog`)

| Part | Text |
|---|---|
| Title | Delete CSV File Configuration |
| Description | This permanently deletes “{name}”. Accounts using it will need a new selection. This cannot be undone. |
| Success toast | “{name}” was deleted. |
| Gone | This CSV file configuration no longer exists. |
| Failure | The CSV file configuration could not be deleted. Please try again. |

## Messages

| Case | Where | Text |
|---|---|---|
| Blank name | Name error | Enter a configuration name. |
| Long name | Name error | Use 100 characters or fewer. |
| Duplicate name | Name error | A configuration with this name already exists. Enter a different name. |
| Identifier | Field error | Do not include account or card numbers. |
| Changed elsewhere | Drop-down error; list reloads and panel shows the latest values | This CSV file configuration was changed elsewhere. Its latest values are shown. |
| Gone | Drop-down error; list reloads, selection and panel empty | This CSV file configuration no longer exists. Select another or enter a new configuration. |
| Unreadable | Drop-down error | This CSV file configuration cannot be read. Select another or enter a new configuration. |
| Does not fit file or currency | Error message | This configuration does not match this file or account currency. Change its values or select another configuration. |
| Loading | Status in card | Loading CSV file configurations… |
| Load failed | Error message with "Retry Loading Configurations"; drop-down empty | Saved CSV file configurations could not be retrieved. Retry, or enter a new configuration. |

033's "No setting selected" and "No file" messages are removed: the button is disabled instead.

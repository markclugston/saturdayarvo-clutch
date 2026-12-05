# Feature Specification: Import Date and Number Format Detection

**Feature Branch**: `052-import-month-name-dates`

**Created**: 2026-12-05

**Status**: Draft

**Input**: User description: "Transaction import: support dates that use the month name, e.g. 14-Aug-26 or 14-August-2026. Add additional date format options for every current date format option, each with short (Aug) and long (August) month-name variants." Clarified: "two and four digit years must be supported for all combinations". Revised: "this is way too many options. i'd rather not require the user to select a value. make the import attempt to determine first and only ask the user if it is not clear. once the importer is sure what the format is, it is to save it the way it currently does." Extended: "also do this for number values in the importer. currently we need to say if . or , are used and how. just try to determine it and only if you can't ask the user."

## Clarifications

### Session 2026-12-05

- Q: When the date values are ambiguous, which formats does the import offer? → A: Every fitting format that reads some date differently, whatever and however many they are; no fixed or limited list.
- Q: What about month-name dates with two-digit numbers on both sides (`14-Aug-26`), which also read as Year-Month-Day? → A: Check every date in the file, which has one format throughout. Use a format only when it is certain: if formats that read any date differently still fit after the whole file, ask the user. Never guess from how close together the dates are.
- Q: Since no supported currency can produce an ambiguous amount, should the import still have a "choose the number format" prompt? → A: No. Amounts are either determined or reported as unreadable; asking for the number format is out of scope.
- Q: Which saved format should the migration remove from existing configurations? → A: The number format only (decimal and thousands separators). It is no longer stored and is worked out from each file on every import; the date format stays saved.
- Q: When a date has a two-digit year, which century should the import use? → A: Transactions are past dates and never over 100 years old, so a two-digit year is the latest year that is not after the current year (in 2026: `26` → 2026, `27` → 1927, `99` → 1999).

## User Scenarios & Testing *(mandatory)*

### User Story 1 - The import works out the date format (Priority: P1)

A user imports a file into a new CSV file configuration and picks the date column. The import reads the dates in that column and works out the format, so the user does not choose one.

**Why this priority**: It removes a choice from every new configuration, and it is how the new month-name and two-digit-year formats are found without a long list.

**Independent Test**: Import a file with `14-Aug-2026`, `03-Sep-2026` dates into a new configuration, pick the date column and check the format is shown as determined and the transactions are dated 14 August 2026.

**Acceptance Scenarios**:

1. **Given** a file whose dates are `14-Aug-2026`, `03-Sep-2026`, **When** the user picks the date column, **Then** the import shows the format as Day-Month-Year with a short month name and four-digit year, and asks nothing.
2. **Given** a file whose dates are `14-August-2026`, **When** the user picks the date column, **Then** the format is determined as Day-Month-Year with a long month name and four-digit year.
3. **Given** a file whose dates are `14/08/2026`, `25/12/2026`, **When** the user picks the date column, **Then** the format is determined as Day/Month/Year, because 25 cannot be a month.
4. **Given** a file whose only date is `05/05/2026`, **When** the user picks the date column, **Then** every fitting format reads it as 5 May 2026, so the import uses the default (Day/Month/Year) and asks nothing.
5. **Given** a determined format, **When** the import completes and the configuration is saved, **Then** the format is stored in the configuration as formats are today.

---

### User Story 2 - The import works out the number format (Priority: P1)

A user imports a file into a new CSV file configuration and maps the amount columns (and balance column, if any). The import reads those values and works out which character is the decimal separator and which groups thousands, so the user does not choose.

**Why this priority**: Like dates, it removes a choice from every new configuration.

**Independent Test**: Import a file with amounts `1.234,56` and `-12,00` into a new configuration, map the amount column and check no number format is shown and the amounts import as 1234.56 and -12.00.

**Acceptance Scenarios**:

1. **Given** amounts `1,234.56` and `-12.00`, **When** the amount columns are mapped, **Then** the format is determined as decimal "." with thousands "," and nothing is asked.
2. **Given** amounts `1.234,56` and `-12,00`, **When** the amount columns are mapped, **Then** the format is determined as decimal "," with thousands ".".
3. **Given** amounts `150` and `-42`, **When** the amount columns are mapped, **Then** every fitting format reads them the same, so the import uses the currency's default format and asks nothing.
4. **Given** amounts in several mapped columns (incoming, outgoing, balance), **When** the format is determined, **Then** values from every mapped amount and balance column are considered together.
5. **Given** a determined number format, **When** the amount columns are mapped, **Then** no number format is shown.
6. **Given** a determined number format, **When** the import completes and the configuration is saved, **Then** no number format is stored; the number format is worked out from each file on every import.

---

### User Story 3 - The user is asked only when the dates are ambiguous (Priority: P1)

When more than one date format fits every date and those formats would read the dates differently, the import asks the user to choose, offering only the fitting formats. The number format is never asked: with the supported currencies (at most two minor units), amounts always fit one reading or none.

**Why this priority**: Some files cannot be decided from their dates alone, and guessing would import wrong dates.

**Independent Test**: Import a file with dates `03/04/2026` and `05/06/2026` and check the user is asked to choose between Day/Month/Year and Month/Day/Year only.

**Acceptance Scenarios**:

1. **Given** dates `03/04/2026`, `05/06/2026`, **When** the user picks the date column, **Then** the import asks for the date format, offering Day/Month/Year and Month/Day/Year, each with how the first differing date would read.
2. **Given** dates `26-08-14`, **When** the user picks the date column, **Then** the import asks, offering exactly the fitting formats that read it differently: Year-Month-Day with a two-digit year (14 August 2026) and Day-Month-Year with a two-digit year (26 August 2014).
3. **Given** dates that fit three or more formats reading them differently, **When** the user picks the date column, **Then** every one of those formats is offered, with no fixed or capped list.
4. **Given** the user has chosen, **When** the import completes and the configuration is saved, **Then** the chosen format is stored.
5. **Given** a format is still unknown, **When** the user tries to continue, **Then** the existing "Select a date format." error is shown.
6. **Given** dates `14-Aug-26`, `03-Sep-26`, **When** the user picks the date column, **Then** the import asks, because every row also reads as Year-Month-Day.

---

### User Story 4 - No format fits (Priority: P2)

When no supported format fits every value, the user is told the values could not be read, and which row is first to fail.

**Why this priority**: Wrong column choices and unsupported files must be explained rather than silently mis-imported.

**Independent Test**: Pick the description column as the date column and check the import says no date format fits.

**Acceptance Scenarios**:

1. **Given** a date column with values that fit no supported date format, **When** the user picks it, **Then** the import says the dates in that column could not be read and names the first row that fits no format.
2. **Given** amount values that fit no format of the account currency (e.g. `1,23,4`), **When** the amount columns are mapped, **Then** the import says the amounts could not be read and names the first row that fits no format.
3. **Given** a column where some rows fit only one format and others fit only another, **When** the column is mapped, **Then** no format fits every row and scenario 1 or 2 applies.

---

### User Story 5 - Saved configurations keep their date format; number formats are no longer saved (Priority: P2)

A user imports with a saved configuration. Its stored date format is used, as today, without date detection. Its number format is no longer stored: the number format is worked out from each file, and a migration removes the number format already saved in existing configurations.

**Why this priority**: Existing configurations must keep reading dates as before, and a stored number format is never needed because the file always decides it.

**Independent Test**: Import with a saved configuration that has `dd/MM/yyyy`, using a file with amounts `1.234,56`, and check the date format is not asked or re-detected and the amounts import as 1234.56.

**Acceptance Scenarios**:

1. **Given** a saved configuration, **When** the user selects it, **Then** its stored date format is used and shown, and the number format is worked out from the file.
2. **Given** a saved configuration, **When** the user changes its date column, **Then** the date format is worked out again from the new column.
3. **Given** an existing configuration saved with a number format, **When** the migration runs, **Then** the number format is removed from it and every other mapping value is unchanged.
4. **Given** a configuration whose removed number format was decimal ".", **When** a file with amounts `1.234,56` is imported with it, **Then** the amounts are read with decimal "," and import as 1234.56.

### Edge Cases

- Date column, or all mapped amount and balance columns, with no values → no format is determined and nothing is offered; for dates the existing required-format rule stops the import until a column with values is mapped, and rows without an amount are refused by the existing amount rules.
- Empty cells in optional columns (e.g. an outgoing amount left blank on an incoming row) → ignored for detection, as they are for validation today.
- Currency codes beside amounts (`AUD 12.50`) → ignored for detection, as today.
- Month names in any letter case (`aug`, `AUGUST`) → read as the month.
- Misspelt or non-English month names (`Agu`, `Août`) → fit no date format.
- Invalid calendar dates (`30-Feb-2026`, `29/02/2025`) → that value does not fit the format.
- Unpadded day or month with a separator (`4-Aug-26`, `4/8/2026`) → fits, as today.
- Date formats without a separator (`20260814`, `260814`, `2026Aug14`) → numeric day and month must be two digits, as today.
- Large files → every value in the mapped columns is checked, as the existing browser check does.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The supported date formats MUST be every combination of: date order (Year-Month-Day, Day-Month-Year, Month-Day-Year); separator (`-`, `/`, `.`, a single space, or none, the same one in both places); month style (number, three-letter English name, full English name); and year length (four digits, two digits).
- **FR-002**: The supported number formats MUST be those the account currency supports today.
- **FR-003**: When the date column is picked or changed, the import MUST determine which supported date formats fit every date in it. When the amount mapping, an amount column or the balance column is picked or changed, the import MUST determine which supported number formats fit every value in the mapped amount and balance columns.
- **FR-004**: If exactly one format fits, or every fitting format reads every value the same, the import MUST use it (the default where several fit) without asking, showing the date format only. The default date format is the first fitting one in FR-001 order with day before month; the default number format is the currency's first format.
- **FR-005**: If fitting date formats would read some date differently, the import MUST ask the user to choose, offering every fitting format that reads some value differently, however many there are, and no other format, each labelled with its pattern and how the first value that differs would read under it.- **FR-006**: If no format fits, the import MUST say the values could not be read and name the first row that fits no format.
- **FR-007**: The user MUST NOT be shown the full list of supported date formats, nor be shown or asked to choose a number format.
- **FR-008**: Month names MUST be matched regardless of letter case. A two-digit year MUST be read as the latest year that is not after the current year (in 2026: `26` → 2026, `27` → 1927, `99` → 1999). The browser and the server MUST apply the same rule.
- **FR-009**: The determined or chosen date format MUST be stored in the CSV file configuration and validated as today. The server MUST accept every supported date format and refuse a value that does not match the stored format with the existing error.
- **FR-010**: A saved configuration's stored date format MUST be used without detection until its date column changes.
- **FR-011**: The number format MUST NOT be stored in the CSV file configuration. On every import the server MUST work out the number format from the mapped amount and balance values using the rules in FR-003, FR-004 and FR-006, and refuse the file, naming the first row that fits no format, when none fits.
- **FR-012**: A migration MUST remove the stored number format from every existing CSV file configuration and leave every other mapping value unchanged.
- **FR-013**: A system CSV file configuration named "Macquarie Bank" MUST be available to every user: date column 1, description 2, `dd MMM yyyy`, outgoing amount column 8, incoming 9, balance 10. The same migration adds it, first renaming a user configuration of that name to "Macquarie Bank (yours)", numbered where its owner already has that name.

### Constitution Scope

- [x] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [ ] Creates or reads audit records (AUD-001)
- [x] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [x] Handles personal, payment or financial data (SEC-003)
- [x] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: For a file whose values decide the formats, a new configuration needs no date-format or number-format choice from the user.
- **SC-002**: When the user is asked for the date format, every offered format fits every date, and no non-fitting format is offered.
- **SC-003**: `14-Aug-2026` and `14-August-2026` both import as 14 August 2026, and `1.234,56` imports as 1234.56, without the user choosing a format. A file with `14-Aug-26` asks which of the two readings is meant.
- **SC-004**: Every existing saved configuration reads dates exactly as before, and reads every amount its removed number format could read to the same value.
- **SC-005**: After the migration, no CSV file configuration holds a number format.

## Out Of Scope

- Asking the user to choose a number format. With the supported currencies (at most two minor units) amounts always fit one number format or none; revisit if a currency with three minor units is added.

## Assumptions

- Date and amount validation, their errors, unpadded day/month acceptance and amount rules (sign, currency code, minor units, thousands groups of three) are settled behaviour (`src/Clutch.API/Infrastructure/Imports/CsvImportParser.cs`, `src/clutch-web/src/features/imports/importContentValidation.ts`, `src/Clutch.API/Application/Imports/ImportMappingValidator.cs`); this feature extends them.
- Number formats per currency come from the existing registry (`CurrencyAmountFormatRegistry`, today decimal "." / thousands "," and decimal "," / thousands "." for every currency); no new number formats are added.
- Configurations are saved at confirm as today (`src/Clutch.API/Application/Imports/ConfirmImportService.cs`); the date format stays a text value in the mapping, and the mapping's optional number format (`ImportMapping.NumberFormat`) is no longer written.
- Detection happens where the file is already read in the browser before review; the server keeps validating the stored date format and works out the number format itself (FR-011).
- When fitting date formats all read the file the same, the default is stored; a later file for that configuration that needs another date format is refused as today, and the user can change the column to re-detect.
- Because amounts always fit one number format or none, removing stored number formats cannot change how any amount an existing configuration could read is read; a file it would have refused for using the other separators is now accepted.
- Month names are English only, matching the invariant culture used to read import files.
- Imported transactions are past dates and never over 100 years old, which is why two-digit years map to the 100 years ending with the current year (FR-008).
- The legacy accepted date formats `d/M/yyyy` and `M/d/yyyy` stay accepted for existing configurations.

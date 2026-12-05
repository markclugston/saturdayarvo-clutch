# Research: Import Date and Number Format Detection

Resolves the NEEDS CLARIFICATION items in `plan.md` Technical Context, from the code.

## R1 Reading month names and two-digit years identically in browser and server

- **Decision**: One explicit token matcher per side (`ImportDateFormat.cs` on the server, `importDateFormats.ts` in the browser) that reads the format strings in `data-model.md`, instead of `DateOnly.TryParseExact`. Held equal by parity samples (`importDateSamples.json`).
- **Rationale**: `TryParseExact` reads `yy` with the culture's `TwoDigitYearMax` (2049), not FR-008, and its digit and name rules have no browser equivalent; the browser already uses its own regex matcher (`importContentValidation.ts` `isDate`). The server keeps its legacy unpadded acceptance (`CsvImportParser.AcceptedDateFormats`) inside the matcher.
- **Alternatives**: `TryParseExact` with a cloned culture whose `TwoDigitYearMax` is the current year (fixes the century, but leaves digit-count and name matching rules undefined for the browser copy).

## R2 "Current year" for two-digit years

- **Decision**: UTC year on both sides: server `TimeProvider.GetUtcNow().Year` (`TimeProvider` is registered in `Infrastructure/DependencyInjection.cs`), browser `new Date().getUTCFullYear()`.
- **Rationale**: A local browser year and a UTC server year differ around New Year, which would make the browser accept a date the server reads a century earlier.

## R3 Server number format detection without a second file pass

- **Decision**: `CsvImportParser` keeps the currency's formats as a candidate set while it reads rows in order, drops each format that fails a mapped amount or balance value (amount columns before balance, as mapped), and refuses the row where the set becomes empty with the existing `InvalidAmount` error and row number. Values are read with the first remaining format.
- **Rationale**: Every supported currency has at most two minor units (`Domain/Shared/Currency.cs`), so a value both registry formats accept reads the same under both; a value read before a format was dropped never changes. A unit test over `Currency.All` holds that invariant.
- **Alternatives**: Buffer every row and parse after detection (a second pass over up to the row limit for no difference in result).

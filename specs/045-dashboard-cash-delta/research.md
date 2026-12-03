# Research: Dashboard Cash At Bank Delta

## R1 Which date ends the current month

- **Decision**: The browser sends its local date as `asOf`; the server uses it to find the current month, which has not ended and is not charted. The server accepts only a valid date within the time-zone window already used for available amounts (UTC−12 to UTC+14 today, `AvailableBalanceValidator.cs`).
- **Rationale**: "Today" is the user's day (spec Edge Cases, Current month). A server clock alone would add or drop a month around midnight for users away from UTC.
- **Alternatives considered**: Server date at UTC+14 (wrong month for some users on the 1st); computing in the browser (would load every transaction of every account).

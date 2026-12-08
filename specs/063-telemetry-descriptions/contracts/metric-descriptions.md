# Contract: Metric Descriptions

The description exported with each metric (R1). Names, units and splits are unchanged (FR-005) and are listed only to show what each description covers. Rules: spec FR-001 to FR-004. Wording may be polished during implementation within those rules; once built, the code is the source of truth.


## Accounts (`Clutch.API.Accounts`)

| Metric | Unit | Splits | Description |
|---|---|---|---|
| clutch.account.delete.outcomes | {delete} | outcome | Counts each attempt to delete an account. Split by outcome: whether it succeeded or why it did not, such as an import still running. A rise in failures means people cannot remove accounts. |
| clutch.account.delete.duration | ms | outcome | How long deleting an account takes, in milliseconds. Split by outcome. Slow deletes show the account and its transactions are expensive to remove. |

## Assets (`Clutch.API.Assets`)

| Metric | Unit | Splits | Description |
|---|---|---|---|
| clutch.asset.save.outcomes | {save} | operation, outcome | Counts each attempt to save an asset. Operation says whether it was a new asset (create) or a change (update); outcome says whether it succeeded or why not. Failures mean people's asset changes are being lost. |
| clutch.asset.save.duration | ms | operation, outcome | How long saving an asset takes, in milliseconds, split by create or update and by outcome. Shows whether saving feels slow. |
| clutch.asset.delete.outcomes | {delete} | operation, outcome | Counts each attempt to delete an asset, split by outcome. Failures mean people cannot remove assets. |
| clutch.asset.delete.duration | ms | operation, outcome | How long deleting an asset takes, in milliseconds, split by outcome. |
| clutch.asset.edit.acquire.outcomes | {operation} | operation, outcome | Counts each request to start editing an asset, which reserves it so two people cannot change it at once. Split by outcome, including when someone else already holds it. Many refusals mean people are blocked from editing. |
| clutch.asset.edit.acquire.duration | ms | operation, outcome | How long a request to start editing an asset takes, in milliseconds, split by outcome. |
| clutch.asset.edit.end.outcomes | {operation} | operation, outcome | Counts each request to finish editing an asset and release the reservation, split by outcome. Failures can leave an asset locked until its reservation expires. |
| clutch.asset.edit.end.duration | ms | operation, outcome | How long finishing an asset edit takes, in milliseconds, split by outcome. |
| clutch.asset.edit.status.outcomes | {operation} | operation, outcome | Counts each check of whether an asset is free to edit or reserved by someone, split by outcome. Shows how often the page polls and whether those checks fail. |
| clutch.asset.edit.status.duration | ms | operation, outcome | How long checking an asset's edit reservation takes, in milliseconds, split by outcome. |
| clutch.asset.edit.expired | {edit} | operation, outcome | Counts asset edit reservations found to have timed out without being finished. Operation says whether this was found when someone tried to start editing (acquire) or to finish (release). A rise means people are leaving edits open or losing their connection. |

## Available balances (`Clutch.API.AvailableBalances`)

| Metric | Unit | Splits | Description |
|---|---|---|---|
| clutch.available_balance.create.outcomes | {create} | outcome | Counts each attempt to record an account's available balance, split by outcome. Failures mean balance figures are not being kept. |
| clutch.available_balance.create.duration | ms | outcome | How long recording an available balance takes, in milliseconds, split by outcome. |
| clutch.available_balance.delete.outcomes | {delete} | outcome | Counts each attempt to delete a recorded available balance, split by outcome. |
| clutch.available_balance.delete.duration | ms | outcome | How long deleting an available balance takes, in milliseconds, split by outcome. |

## Dashboard (`Clutch.API.Dashboard`)

| Metric | Unit | Splits | Description |
|---|---|---|---|
| clutch.dashboard.cash_delta.outcomes | {read} | outcome | Counts each time the dashboard asks for the change in cash at bank over a period, split by outcome. Failures mean the dashboard figure is missing. |
| clutch.dashboard.cash_delta.duration | ms | outcome | How long working out the change in cash at bank takes, in milliseconds, split by outcome. Slow reads make the dashboard slow to load. |

## Imports (`Clutch.API.Imports`)

| Metric | Unit | Splits | Description |
|---|---|---|---|
| clutch.import.outcomes | {import} | outcome | Counts each confirmed bank file import, split into success or failure. The main signal that people can bring their transactions in. |
| clutch.import.failures | {import} | operation | Counts import work that failed, split by the step that failed: confirming an import, or creating, updating or deleting a saved file layout. Use it to alert on any import problem. |
| clutch.import.transactions | {transaction} | none | Counts transactions added by successful imports. Shows how much data people are bringing in. |
| clutch.import.duration | ms | outcome | How long confirming an import takes, in milliseconds, split by outcome. Long imports keep people waiting. |
| clutch.import.transactions_per_minute | transaction/min | outcome | How many transactions a successful import adds per minute. A drop means imports are getting slower for the same amount of data. |
| clutch.import.configuration_create.outcomes | {configuration} | outcome | Counts each attempt to save a new bank file layout (which columns hold the date, amount and so on), split by outcome, such as the name already being taken. |
| clutch.import.configuration_create.duration | ms | outcome | How long saving a new bank file layout takes, in milliseconds, split by outcome. |
| clutch.import.configuration_update.outcomes | {configuration} | outcome | Counts each attempt to change a saved bank file layout, split by outcome. |
| clutch.import.configuration_update.duration | ms | outcome | How long changing a saved bank file layout takes, in milliseconds, split by outcome. |
| clutch.import.configuration_delete.outcomes | {configuration} | outcome | Counts each attempt to delete a saved bank file layout, split by outcome. |
| clutch.import.configuration_delete.duration | ms | outcome | How long deleting a saved bank file layout takes, in milliseconds, split by outcome. |
| clutch.import.coordination.outcomes | {operation} | operation, outcome | Counts the checks that stop two imports into the same account at once. Operation is checking whether an import is in progress (status), taking the account for an import (claim) or finishing it (end); outcome says whether it succeeded, was blocked, or why it failed, such as the import having expired. |
| clutch.import.coordination.failures | {operation} | operation, outcome | Counts only the import coordination checks above that did not succeed, with the same splits. Use it to alert when imports are being blocked or lost. |
| clutch.import.coordination.duration | ms | operation, outcome | How long each import coordination check takes, in milliseconds, with the same splits. |

## Mortgages (`Clutch.API.Mortgages`)

| Metric | Unit | Splits | Description |
|---|---|---|---|
| clutch.mortgage.save.outcomes | {save} | operation, outcome | Counts each attempt to save a mortgage. Operation says create or update; outcome says whether it succeeded or why not, such as someone else changing it first. |
| clutch.mortgage.save.duration | ms | operation, outcome | How long saving a mortgage takes, in milliseconds, with the same splits. |
| clutch.mortgage.delete.outcomes | {delete} | outcome | Counts each attempt to delete a mortgage, split by outcome. |
| clutch.mortgage.delete.duration | ms | outcome | How long deleting a mortgage takes, in milliseconds, split by outcome. |
| clutch.mortgage.balances.outcomes | {read} | mode, outcome | Counts each request for a loan's balance over time. Mode says whether the balances came from the loan's mortgage schedule (mortgage) or, with no schedule, from its transactions alone (fallback); outcome says whether it succeeded or why not. |
| clutch.mortgage.balances.duration | ms | mode, outcome | How long working out a loan's balances takes, in milliseconds, with the same splits. Slow reads delay the loan charts. |

## Preferences (`Clutch.API.Preferences`)

| Metric | Unit | Splits | Description |
|---|---|---|---|
| clutch.preference.navigation.save.outcomes | {save} | outcome | Counts each attempt to save a person's navigation menu preference, split by outcome. Failures mean the menu does not stay as they left it. |
| clutch.preference.navigation.save.duration | ms | outcome | How long saving the navigation preference takes, in milliseconds, split by outcome. |
| clutch.preference.loan_payoff_timeline.save.outcomes | {save} | outcome | Counts each attempt to save a person's loan payoff timeline settings, split by outcome, including when a newer save replaced it (superseded). |
| clutch.preference.loan_payoff_timeline.save.duration | ms | outcome | How long saving the loan payoff timeline settings takes, in milliseconds, split by outcome. |

## Security (`Clutch.API.Security`)

| Metric | Unit | Splits | Description |
|---|---|---|---|
| clutch.security.rate_limit.rejections | {request} | endpoint | Counts requests refused because too many came in a short time. Endpoint says whether it was sign-in or registration. A spike can mean someone is guessing passwords or creating accounts in bulk. |

## Transactions (`Clutch.API.Transactions`)

| Metric | Unit | Splits | Description |
|---|---|---|---|
| clutch.transaction.delete.outcomes | {delete} | outcome | Counts each attempt to delete a transaction, split by outcome. Failures mean people cannot correct their transaction list. |
| clutch.transaction.delete.duration | ms | outcome | How long deleting a transaction takes, in milliseconds, split by outcome. |

Total: 46 metrics in 9 meters. Review finding (spec Edge Cases): every metric has a clear purpose; none is reported for removal.

# Mortgage UI Contract

## Account screen (`features/accounts/AccountDetails.tsx`)

Order: page heading block → account description group (`AccountDetailsForm`) → **Mortgage Details** group → transactions and available balances row.

Mortgage Details group (a card, heading styled as today's "Details", text "Mortgage Details"):

| Element | Behaviour |
|---|---|
| Opening Balance, Disbursal Date, Duration, Payment Frequency | As `LoanDetailsForm.tsx` today, including the disbursal lock hint |
| Interest Rates button and dialog | Black (secondary) button on the Payment Frequency line, with Save beside it; no Current Interest Rate display |
| Save | Primary button beside Interest Rates; sends the account's mortgage version; no Cancel button |
| Not present | Name field, Mortgage Account drop-down |
| States | Loading line while the details load; load failure with Retry; conflict with Reload; save failed; session expired dialog — as today's form |
| Toast | "Mortgage saved" on save |

Saving or removing invalidates `GET /api/mortgages` and the period balances.

## Mortgages dashboard tab (`features/mortgages/MortgagesPage.tsx`)

- No mortgage tabs, no Add Mortgage tab, no Details group.
- One `LoanPayoffTimeline` card per item of `GET /api/mortgages`, in response order, each fed from that item and its account's period balances.
- Card heading: `<accountName> Amortization Schedule`; each card's heading id is unique; the switch button and its label are unchanged.
- One view for all cards from the saved preference; switching any card switches all.
- Burndown view: each chart keeps its standard size; cards stack and the page scrolls.
- Schedule view: each card is as tall as its list needs, with the list standard's pinned scrolling (§12); later cards follow below.
- Empty (no complete mortgage account): a card with one secondary sentence, "Set up a mortgage on an account's Mortgage Details to see its Amortization Schedule here."
- Loading and load failure with Retry: as today.

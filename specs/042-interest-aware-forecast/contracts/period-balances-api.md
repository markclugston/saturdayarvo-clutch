# Contract: `GET /api/mortgages/period-balances`

Query parameters, authentication, ownership and errors are unchanged (`src/Clutch.API/Api/Endpoints/MortgageEndpoints.cs`). One field is added to the 200 response.

```jsonc
{
  "currencyCode": "AUD",
  "periodCount": 360,
  "balances": ["500000.00", null, "498100.00"],
  // NEW: index i is the payment total of period i + 1 (data-model.md).
  // Same length as balances in mortgage mode; [] in fallback mode.
  "payments": ["2600.00", "0.00", "2600.00"]
}
```

| Field | Server | Client schema (`PeriodBalancesSchema`) |
|---|---|---|
| `payments` | `string[]`, invariant decimal with the currency's minor units, never null, never negative | `z.array(z.string().regex(/^[0-9]+(\.[0-9]+)?$/))`, required |

The UI contract of the Forecast Balance column and chart series is unchanged ([027 contract](../../027-forecast-balance/contracts/forecast-balance-ui.md)); only the values differ.

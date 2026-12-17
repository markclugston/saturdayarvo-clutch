using Clutch.API.Application.Accounts;
using Clutch.API.Application.Assets;
using Clutch.API.Application.AvailableBalances;
using Clutch.API.Application.Budget;
using Clutch.API.Application.Categorisation;
using Clutch.API.Application.Dashboard;
using Clutch.API.Application.Imports;
using Clutch.API.Application.Mortgages;
using Clutch.API.Application.Preferences;
using Clutch.API.Application.Security;
using Clutch.API.Application.Transactions;

namespace Clutch.API.Application;

// The only list of exported meters: a meter left out of it is not exported.
public static class TelemetryMeters
{
    public static readonly string[] Names =
    [
        AccountMetrics.MeterName,
        ImportMetrics.MeterName,
        TransactionMetrics.MeterName,
        MortgageMetrics.MeterName,
        PreferenceMetrics.MeterName,
        AssetMetrics.MeterName,
        AvailableBalanceMetrics.MeterName,
        SecurityMetrics.MeterName,
        DashboardMetrics.MeterName,
        BalanceSheetMetrics.MeterName,
        BudgetReviewMetrics.MeterName,
        CategorisationMetrics.MeterName,
    ];
}

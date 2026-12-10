using Clutch.API.Domain.Dashboard;
using Clutch.API.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Clutch.API.Application.Dashboard;

public sealed record MonthEndAccount(Guid Id, string Description, string CurrencyCode);

public sealed record MonthEndAsset(Guid Id, string Name, string CurrencyCode);

// Everything a month-end calculation reads, as of one date.
public sealed record MonthEndRows(
    IReadOnlyList<MonthEndAccount> Accounts,
    IReadOnlyList<CashBalance> Balances,
    IReadOnlyList<CashAvailable> Available,
    IReadOnlyList<MonthEndAsset> Assets,
    IReadOnlyList<NetPositionValuation> Valuations);

// The owner-scoped reads shared by the Dashboard and the Balance Sheet, so both read the same rows. Read-only.
public sealed class MonthEndData(AppDbContext dbContext)
{
    public async Task<MonthEndRows> ReadAsync(string ownerUserId, DateOnly date, CancellationToken cancellationToken)
    {
        var owned = dbContext.Accounts
            .AsNoTracking()
            .Where(account => account.OwnerUserId == ownerUserId);
        var accounts = await owned
            .Select(account => new MonthEndAccount(account.Id, account.Description, account.CurrencyCode))
            .ToListAsync(cancellationToken);
        var balances = await dbContext.Transactions
            .AsNoTracking()
            .Where(transaction => transaction.Balance != null
                && transaction.TransactionDate <= date
                && owned.Any(account => account.Id == transaction.AccountId))
            .Select(transaction => new CashBalance(
                transaction.AccountId,
                transaction.TransactionDate,
                transaction.Sequence,
                transaction.Balance!.Value))
            .ToListAsync(cancellationToken);
        var available = await dbContext.AccountAvailableBalances
            .AsNoTracking()
            .Where(balance => balance.BalanceDate <= date
                && owned.Any(account => account.Id == balance.AccountId))
            .Select(balance => new CashAvailable(balance.AccountId, balance.BalanceDate, balance.Amount))
            .ToListAsync(cancellationToken);

        var ownedAssets = dbContext.Assets
            .AsNoTracking()
            .Where(asset => asset.OwnerUserId == ownerUserId);
        var assets = await ownedAssets
            .Select(asset => new MonthEndAsset(asset.Id, asset.Name, asset.CurrencyCode))
            .ToListAsync(cancellationToken);
        var valuations = await dbContext.AssetValuations
            .AsNoTracking()
            .Where(valuation => valuation.ValuationDate <= date
                && ownedAssets.Any(asset => asset.Id == valuation.AssetId))
            .Select(valuation => new NetPositionValuation(
                valuation.AssetId,
                valuation.ValuationDate,
                valuation.Value))
            .ToListAsync(cancellationToken);

        return new MonthEndRows(accounts, balances, available, assets, valuations);
    }
}

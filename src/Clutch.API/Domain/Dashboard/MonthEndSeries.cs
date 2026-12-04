namespace Clutch.API.Domain.Dashboard;

// Date-ordered points read forwards: each call must ask for a later date than the last.
internal sealed class MonthEndSeries(IReadOnlyList<(DateOnly Date, decimal Value)> points)
{
    private int _next;

    public DateOnly? First => points.Count == 0 ? null : points[0].Date;

    public decimal? ValueAt(DateOnly end)
    {
        while (_next < points.Count && points[_next].Date <= end)
        {
            _next++;
        }

        return _next == 0 ? null : points[_next - 1].Value;
    }
}

namespace Clutch.API.Domain.Mortgages;

public static class RepaymentDates
{
    // The date repayment `periods` is taken: its scheduled date, or the following Monday when that is a Saturday
    // or Sunday (public holidays are not considered). The scheduled date is the calculated date, except that a
    // monthly disbursal day missing from the month (clamped by FinalRepaymentDate) rolls to the 1st of the next
    // month. Each repayment moves on its own. Null exactly when the calculated date is; neither the roll (at most
    // 1 Dec 9999) nor the move passes 31 Dec 9999, a Friday.
    public static DateOnly? RepaymentDate(
        DateOnly disbursalDate,
        long periods,
        PaymentFrequency frequency)
    {
        if (FinalRepaymentDate(disbursalDate, periods, frequency) is not { } date)
        {
            return null;
        }

        if (frequency == PaymentFrequency.Monthly && date.Day != disbursalDate.Day)
        {
            date = new DateOnly(date.Year, date.Month, 1).AddMonths(1);
        }

        return date.DayOfWeek switch
        {
            DayOfWeek.Saturday => date.AddDays(2),
            DayOfWeek.Sunday => date.AddDays(1),
            _ => date,
        };
    }

    // Calculated date of repayment `periods` (the last of `periods` repayments): the disbursal date plus
    // `periods` payment intervals, so repayment 1 is one interval after disbursal. Null when it would be later
    // than 31 Dec 9999 or `periods` is below 1. Monthly dates are anchored on the disbursal day and clamp to the
    // end of the month.
    public static DateOnly? FinalRepaymentDate(
        DateOnly disbursalDate,
        long periods,
        PaymentFrequency frequency)
    {
        if (periods < 1)
        {
            return null;
        }

        var steps = periods;
        if (frequency == PaymentFrequency.Monthly)
        {
            var maxMonthIndex = (DateOnly.MaxValue.Year * 12L) + (DateOnly.MaxValue.Month - 1);
            var firstMonthIndex = (disbursalDate.Year * 12L) + (disbursalDate.Month - 1);
            if (steps > maxMonthIndex - firstMonthIndex)
            {
                return null;
            }

            var monthIndex = firstMonthIndex + steps;
            var year = (int)(monthIndex / 12);
            var month = (int)(monthIndex % 12) + 1;
            var day = Math.Min(disbursalDate.Day, DateTime.DaysInMonth(year, month));
            return new DateOnly(year, month, day);
        }

        var daysPerPeriod = frequency == PaymentFrequency.Weekly ? 7L : 14L;
        var availableDays = DateOnly.MaxValue.DayNumber - (long)disbursalDate.DayNumber;
        if (steps > availableDays / daysPerPeriod)
        {
            return null;
        }

        return DateOnly.FromDayNumber((int)(disbursalDate.DayNumber + (steps * daysPerPeriod)));
    }
}

using System;
using System.Collections.Generic;

namespace TrafficView
{
    internal struct UsageDateRange
    {
        public DateTime Start;
        public DateTime End;

        public UsageDateRange(DateTime start, DateTime end)
        {
            this.Start = start;
            this.End = end;
        }
    }

    /// <summary>
    /// Reine Zeitraumlogik fuer die monatliche Abrechnung (lokal, testbar).
    /// </summary>
    internal static class UsagePeriodMath
    {
        internal static DateTime GetMonthStart(DateTime local)
        {
            return new DateTime(local.Year, local.Month, 1);
        }

        internal static DateTime GetMonthEnd(DateTime local)
        {
            return GetMonthStart(local).AddMonths(1).AddDays(-1);
        }

        /// <summary>
        /// Kalenderwochen (Montag bis Sonntag), begrenzt auf den Monat.
        /// Angebrochene Wochen am Monatsanfang/-ende werden beschnitten.
        /// </summary>
        internal static List<UsageDateRange> GetWeekRanges(DateTime monthStart, DateTime monthEnd)
        {
            List<UsageDateRange> ranges = new List<UsageDateRange>();
            DateTime monthFirst = GetMonthStart(monthStart);
            DateTime monthLast = monthEnd.Date;
            DateTime cursor = monthFirst;
            while (cursor <= monthLast)
            {
                DateTime weekStart = MathHelpers.GetStartOfWeek(cursor);
                DateTime rangeStart = weekStart < monthFirst ? monthFirst : weekStart;
                DateTime rangeEnd = weekStart.AddDays(6);
                if (rangeEnd > monthLast)
                {
                    rangeEnd = monthLast;
                }

                ranges.Add(new UsageDateRange(rangeStart, rangeEnd));
                cursor = rangeEnd.AddDays(1);
            }

            return ranges;
        }
    }
}

const MONTH_NAMES = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec']

/** `2026-11` -> `Nov 2026`. */
export function monthText(month: string): string {
  return `${MONTH_NAMES[Number(month.slice(5)) - 1]} ${month.slice(0, 4)}`
}

/** `2026-11` -> `30 Nov 2026`: the last day of the month. */
export function monthEndText(month: string): string {
  // Day 0 of the next month is the last day of this one.
  const lastDay = new Date(Date.UTC(Number(month.slice(0, 4)), Number(month.slice(5)), 0)).getUTCDate()
  return `${lastDay} ${monthText(month)}`
}

/** `2026-11` -> `As of 30 Nov 2026` (051). */
export function asOfText(month: string): string {
  return `As of ${monthEndText(month)}`
}

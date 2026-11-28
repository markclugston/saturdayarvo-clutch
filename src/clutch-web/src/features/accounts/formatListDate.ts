/** How the account lists show a `yyyy-MM-dd` date. */
export function formatListDate(date: string): string {
  return new Intl.DateTimeFormat(undefined, { dateStyle: 'medium' })
    .format(new Date(`${date}T00:00:00`))
}

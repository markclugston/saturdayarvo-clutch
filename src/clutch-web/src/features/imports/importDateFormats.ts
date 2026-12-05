// The browser copy of the server's date formats (ImportDateFormat), both tested on
// src/test/importDateSamples.json, and the detection of a column's format.

const months = [
  'January', 'February', 'March', 'April', 'May', 'June',
  'July', 'August', 'September', 'October', 'November', 'December',
]

// Y, M and D stand for the year, month and day tokens. Every order comes with every separator, so
// the file decides both. The list's order picks the default among formats that read alike.
const orders = [
  'Y-M-D', 'D/M/Y', 'M/D/Y', 'D-M-Y', 'M-D-Y', 'D.M.Y', 'M.D.Y', 'Y/M/D', 'Y.M.D',
  'Y M D', 'D M Y', 'M D Y', 'YMD', 'DMY', 'MDY',
]
const parts: Record<string, string> = { Y: 'Year', M: 'Month', D: 'Day' }

const labels = new Map<string, string>()

/** Every order, month style and year length. The first that fits is the default. */
export const importDateFormats: readonly string[] = orders.flatMap((order) =>
  ['MM', 'MMM', 'MMMM'].flatMap((month) => ['yyyy', 'yy'].map((year) => {
    const format = order.replace(/[YMD]/g, (part) =>
      part === 'Y' ? year : part === 'M' ? month : 'dd')
    labels.set(format, order.replace(/[YMD]/g, (part) => parts[part]!))
    return format
  })))

// Saved by earlier versions: still read, never detected or offered.
labels.set('d/M/yyyy', 'Day/Month/Year')
labels.set('M/d/yyyy', 'Month/Day/Year')

export function isSupportedDateFormat(format: string): boolean {
  return labels.has(format)
}

export function dateFormatLabel(format: string): string {
  const label = labels.get(format)
  return label ? `${label} (${format.replace(/[dy]/g, (part) => part.toUpperCase())})` : format
}

export type CalendarDate = { year: number; month: number; day: number }

/** As in `3 April 2026`. */
export function describeDate({ year, month, day }: CalendarDate): string {
  return `${day} ${months[month - 1]} ${year}`
}

export function currentImportYear(): number {
  return new Date().getUTCFullYear()
}

type Matcher = (value: string, currentYear: number) => CalendarDate | null

const matchers = new Map<string, Matcher>()

// Built from a supported format only, never from file or user text.
function matcherFor(format: string): Matcher {
  let matcher = matchers.get(format)
  if (matcher) {
    return matcher
  }

  // Without separators, unpadded days and months would be ambiguous.
  const digits = /[-/. ]/.test(format) ? '{1,2}' : '{2}'
  const pattern = new RegExp(`^${format.replace(/y+|M+|d+|\./g, (token) => {
    if (token === '.') return '\\.'
    if (token === 'yyyy') return '(?<y>[0-9]{4})'
    if (token === 'yy') return '(?<y>[0-9]{2})'
    if (token === 'MMMM') return `(?<name>${months.join('|')})`
    if (token === 'MMM') return `(?<name>${months.map((name) => name.slice(0, 3)).join('|')})`
    return `(?<${token[0]}>[0-9]${digits})`
  })}$`, 'i')
  const shortYear = !format.includes('yyyy')

  matcher = (value, currentYear) => {
    const parts = pattern.exec(value)?.groups
    if (!parts) {
      return null
    }

    let year = Number(parts.y)
    if (shortYear) {
      year += currentYear - (currentYear % 100)
      year -= year > currentYear ? 100 : 0
    }

    const name = parts.name?.slice(0, 3).toLowerCase()
    const month = name === undefined
      ? Number(parts.M)
      : months.findIndex((full) => full.slice(0, 3).toLowerCase() === name) + 1
    const day = Number(parts.d)
    const leap = year % 4 === 0 && (year % 100 !== 0 || year % 400 === 0)
    const days = [31, leap ? 29 : 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31]
    return year >= 1 && month >= 1 && month <= 12 && day >= 1 && day <= days[month - 1]!
      ? { year, month, day }
      : null
  }
  matchers.set(format, matcher)
  return matcher
}

/** Null when the format is not supported or the value does not fit it. */
export function readImportDate(
  value: string,
  format: string,
  currentYear = currentImportYear(),
): CalendarDate | null {
  return isSupportedDateFormat(format) ? matcherFor(format)(value, currentYear) : null
}

export type DateFormatOption = {
  format: string
  /** The first value the offered formats read differently, and how this one reads it. */
  value: string
  date: CalendarDate
}

export type DateDetection =
  | { kind: 'none' }
  | { kind: 'determined'; format: string }
  | { kind: 'ambiguous'; options: DateFormatOption[] }
  | { kind: 'unreadable'; rowNumber: number }

/**
 * The format of a column's values, given in row order. Empty values are ignored. Every value is
 * checked, and a format is determined only when all that still fit read the whole column alike.
 */
export function detectDateFormat(
  values: readonly { value: string; rowNumber: number }[],
  currentYear = currentImportYear(),
): DateDetection {
  let candidates = importDateFormats.map((format) => ({ format, readings: [] as CalendarDate[] }))
  const read: string[] = []
  for (const { value, rowNumber } of values) {
    if (value === '') {
      continue
    }

    candidates = candidates.filter((candidate) => {
      const date = matcherFor(candidate.format)(value, currentYear)
      if (date) {
        candidate.readings.push(date)
      }

      return date !== null
    })
    if (candidates.length === 0) {
      return { kind: 'unreadable', rowNumber }
    }

    read.push(value)
  }

  if (read.length === 0) {
    return { kind: 'none' }
  }

  const key = ({ year, month, day }: CalendarDate) => year * 10_000 + month * 100 + day
  // The first format in order stands for every format that reads the column alike.
  const groups = new Map<string, (typeof candidates)[number]>()
  for (const candidate of candidates) {
    const reading = candidate.readings.map(key).join()
    if (!groups.has(reading)) {
      groups.set(reading, candidate)
    }
  }

  const offered = [...groups.values()]
  if (offered.length === 1) {
    return { kind: 'determined', format: offered[0]!.format }
  }

  const differs = read.findIndex((_value, index) =>
    new Set(offered.map((candidate) => key(candidate.readings[index]!))).size > 1)
  return {
    kind: 'ambiguous',
    options: offered.map(({ format, readings }) =>
      ({ format, value: read[differs]!, date: readings[differs]! })),
  }
}

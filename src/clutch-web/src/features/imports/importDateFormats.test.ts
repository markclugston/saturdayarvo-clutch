import { describe, expect, it } from 'vitest'
import samples from '@/test/importDateSamples.json'
import {
  dateFormatLabel,
  detectDateFormat,
  importDateFormats,
  isSupportedDateFormat,
  readImportDate,
} from './importDateFormats'

const iso = (date: ReturnType<typeof readImportDate>) => date && [
  String(date.year).padStart(4, '0'),
  String(date.month).padStart(2, '0'),
  String(date.day).padStart(2, '0'),
].join('-')

const rows = (...values: string[]) => values.map((value, index) => ({ value, rowNumber: index + 2 }))
const detect = (...values: string[]) => detectDateFormat(rows(...values), 2026)
const offered = (...values: string[]) => {
  const result = detect(...values)
  return result.kind === 'ambiguous' ? result.options.map((option) => option.format) : result
}

describe('date formats', () => {
  it('lists the 90 supported formats in order', () => {
    expect(new Set(importDateFormats).size).toBe(90)
    expect(importDateFormats.slice(0, 3)).toEqual(['yyyy-MM-dd', 'yy-MM-dd', 'yyyy-MMM-dd'])
    expect(importDateFormats.at(-1)).toBe('MMMMddyy')
  })

  it('supports the legacy formats without listing them', () => {
    expect(isSupportedDateFormat('d/M/yyyy')).toBe(true)
    expect(isSupportedDateFormat('M/d/yyyy')).toBe(true)
    expect(isSupportedDateFormat('yyyy_MM_dd')).toBe(false)
    expect(importDateFormats).not.toContain('d/M/yyyy')
    expect(isSupportedDateFormat('yyyy/MM-dd')).toBe(false)
  })

  it.each([
    ['dd-MMM-yy', 'Day-Month-Year (DD-MMM-YY)'],
    ['yyyyMMMMdd', 'YearMonthDay (YYYYMMMMDD)'],
    ['d/M/yyyy', 'Day/Month/Year (D/M/YYYY)'],
    ['other', 'other'],
  ])('labels %s', (format, label) => {
    expect(dateFormatLabel(format)).toBe(label)
  })

  it.each(samples)('reads the shared sample $value as $format', ({ format, value, expected }) => {
    expect(iso(readImportDate(value, format, 2026))).toBe(expected)
  })
})

describe('detectDateFormat', () => {
  it.each([
    [['14-Aug-2026', '03-Sep-2026'], 'dd-MMM-yyyy'],
    [['14-August-2026'], 'dd-MMMM-yyyy'],
    [['14/08/2026', '25/12/2026'], 'dd/MM/yyyy'],
    [['05/05/2026'], 'dd/MM/yyyy'],
    [['', '14/08/2026', ''], 'dd/MM/yyyy'],
  ])('determines %j', (values, format) => {
    expect(detect(...values)).toEqual({ kind: 'determined', format })
  })

  it('determines nothing from an empty column', () => {
    expect(detect('', '')).toEqual({ kind: 'none' })
    expect(detect()).toEqual({ kind: 'none' })
  })

  it('offers only the formats that read the dates differently, with the first that does', () => {
    expect(detect('03/03/2026', '03/04/2026', '05/06/2026')).toEqual({
      kind: 'ambiguous',
      options: [
        { format: 'dd/MM/yyyy', value: '03/04/2026', date: { year: 2026, month: 4, day: 3 } },
        { format: 'MM/dd/yyyy', value: '03/04/2026', date: { year: 2026, month: 3, day: 4 } },
      ],
    })
  })

  it('offers year first and day first for two-digit years', () => {
    expect(offered('26-08-14')).toEqual(['yy-MM-dd', 'dd-MM-yy'])
  })

  it.each([
    [['14-Aug-26']],
    // Read year first these are years apart, which is unlikely but not impossible.
    [['14-Aug-26', '03-Sep-26']],
    [['28-Dec-25', '03-Jan-26']],
  ])('asks when every row still fits two readings %j', (values) => {
    expect(offered(...values)).toEqual(['yy-MMM-dd', 'dd-MMM-yy'])
  })

  it('uses a later row that only one reading fits', () => {
    expect(detect('03/04/2026', '05/06/2026', '25/06/2026'))
      .toEqual({ kind: 'determined', format: 'dd/MM/yyyy' })
  })

  it('never settles day against month by how close the dates are', () => {
    expect(offered('01/02/2026', '01/03/2026', '01/04/2026')).toEqual(['dd/MM/yyyy', 'MM/dd/yyyy'])
  })

  it('offers three or more formats when they all differ', () => {
    expect(offered('01-02-03')).toEqual(['yy-MM-dd', 'dd-MM-yy', 'MM-dd-yy'])
  })

  it('offers a list for space-separated short month names with two-digit years', () => {
    expect(offered('14 Aug 26', '03 Sep 26')).toEqual(['yy MMM dd', 'dd MMM yy'])
    expect(detect('14 Aug 26', '3 Sep 26')).toEqual({ kind: 'determined', format: 'dd MMM yy' })
  })

  it.each([
    [['Coffee'], 2],
    [['14/08/2026', 'Coffee'], 3],
    // Each row fits one order only.
    [['14/08/2026', '08/14/2026'], 3],
  ])('names the first row that fits no format in %j', (values, rowNumber) => {
    expect(detect(...values)).toEqual({ kind: 'unreadable', rowNumber })
  })
})

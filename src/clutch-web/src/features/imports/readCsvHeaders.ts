import { checkHeader } from './importContentValidation'
import { csvRecords, decodeCsv } from './parseCsv'

/** Enough for any header the rules allow, so a large file is not read twice over. */
const headerSliceBytes = 256 * 1024

/** The header names the server would read, or its reason for refusing them. */
export async function readCsvHeaders(file: File): Promise<string[]> {
  let record = await firstRecord(file.slice(0, headerSliceBytes))
  // Cut off by the slice, so only the whole file can say.
  if (file.size > headerSliceBytes && !record?.terminated) {
    record = await firstRecord(file)
  }

  const header = checkHeader(record?.fields)
  if (!Array.isArray(header)) {
    throw new Error(header.message)
  }

  return header
}

async function firstRecord(contents: Blob) {
  let bytes: Uint8Array
  try {
    bytes = new Uint8Array(await contents.arrayBuffer())
  } catch {
    throw new Error('The selected file could not be read.')
  }

  // Bad bytes are reported when the whole file is checked.
  return csvRecords(decodeCsv(bytes, true)!).next().value ?? undefined
}

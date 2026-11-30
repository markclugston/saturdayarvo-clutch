// The browser copy of how the server reads an import file (CsvImportParser: a StreamReader, then
// CsvHelper in RFC 4180 mode with trimming). The server reads the file again.

export type CsvRecord = {
  /** Null when the record is malformed, after which nothing more can be read. */
  fields: string[] | null
  /** Whether a line break ended it, rather than the end of the text. */
  terminated: boolean
}

/**
 * The text of a file: UTF-8, or the encoding its byte order mark names. Null when a file without
 * a mark is not valid UTF-8; with `lenient`, bad bytes are replaced instead.
 */
export function decodeCsv(bytes: Uint8Array, lenient = false): string | null {
  const [first, second, third, fourth] = bytes
  if (first === 0xff && second === 0xfe) {
    return third === 0 && fourth === 0
      ? decodeUtf32(bytes.subarray(4), true)
      : new TextDecoder('utf-16le').decode(bytes)
  }

  if (first === 0xfe && second === 0xff) {
    return new TextDecoder('utf-16be').decode(bytes)
  }

  if (first === 0 && second === 0 && third === 0xfe && fourth === 0xff) {
    return decodeUtf32(bytes.subarray(4), false)
  }

  // A marked UTF-8 file has bad bytes replaced rather than refused.
  const marked = first === 0xef && second === 0xbb && third === 0xbf
  try {
    return new TextDecoder('utf-8', { fatal: !marked && !lenient }).decode(bytes)
  } catch {
    return null
  }
}

function decodeUtf32(bytes: Uint8Array, littleEndian: boolean): string {
  const view = new DataView(bytes.buffer, bytes.byteOffset, bytes.byteLength)
  const characters: string[] = []
  for (let index = 0; index + 4 <= bytes.length; index += 4) {
    const code = view.getUint32(index, littleEndian)
    const valid = code <= 0x10ffff && (code < 0xd800 || code > 0xdfff)
    characters.push(String.fromCodePoint(valid ? code : 0xfffd))
  }

  if (bytes.length % 4 !== 0) {
    characters.push('�')
  }

  return characters.join('')
}

/**
 * The records of a file. Empty lines are skipped; only spaces are trimmed, outside quotes; a quote
 * anywhere but around a whole field makes the record malformed.
 */
export function* csvRecords(text: string): Generator<CsvRecord> {
  // The next delimiter, line break or quote.
  const special = /[,\r\n"]/g
  let position = 0
  const skipSpaces = () => {
    while (text[position] === ' ') {
      position++
    }
  }

  while (position < text.length) {
    if (text[position] === '\r' || text[position] === '\n') {
      position++
      continue
    }

    const fields: string[] = []
    for (;;) {
      skipSpaces()
      if (text[position] === '"') {
        const parts: string[] = []
        let from = position + 1
        for (;;) {
          const quote = text.indexOf('"', from)
          if (quote < 0) {
            // Never closed. The server still reads the field when the text ends with a doubled
            // quote, dropping that quote.
            if (from > position + 1 && text[from - 1] === '"' && /^ *$/.test(text.slice(from))) {
              parts[parts.length - 1] = parts.at(-1)!.slice(0, -1)
              position = text.length
              break
            }

            yield { fields: null, terminated: false }
            return
          }

          if (text[quote + 1] !== '"') {
            parts.push(text.slice(from, quote))
            position = quote + 1
            break
          }

          parts.push(text.slice(from, quote + 1))
          from = quote + 2
        }

        fields.push(parts.join(''))
        skipSpaces()
      } else {
        special.lastIndex = position
        const end = special.exec(text)?.index ?? text.length
        let last = end
        while (last > position && text[last - 1] === ' ') {
          last--
        }

        fields.push(text.slice(position, last))
        position = end
      }

      const next = text[position]
      if (next === ',') {
        position++
        continue
      }

      if (next !== undefined && next !== '\r' && next !== '\n') {
        yield { fields: null, terminated: false }
        return
      }

      // A carriage return and line feed end one line; the second is skipped as an empty line.
      position++
      yield { fields, terminated: next !== undefined }
      break
    }
  }
}

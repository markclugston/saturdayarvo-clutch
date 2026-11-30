// The browser copy of the rule for names that must be unique (NameKey on the server): two clash
// exactly when they differ only by letter case. Both are tested on
// src/test/categoryNameSamples.json. The server enforces it again.

/** Equal for two names exactly when the server's keys for them are. Trim them first. */
export function nameKey(name: string): string {
  // The server raises one character at a time: a character never becomes several.
  return Array.from(name, (character) => {
    const code = character.codePointAt(0)!
    if (isLeftAlone(code)) {
      return character
    }

    const single = singleUpperOfIotaSubscript(code)
    if (single !== undefined) {
      return String.fromCodePoint(single)
    }

    const upper = character.toUpperCase()
    return upper.length === character.length ? upper : character
  }).join('')
}

// Lower-case letters the server does not raise: the dotless i, the long s, and those whose capitals
// arrived in Unicode 16 or later, which its casing does not know.
function isLeftAlone(code: number): boolean {
  return [0x131, 0x17f, 0x19b, 0x264, 0x1c8a, 0xa7cd, 0xa7cf, 0xa7d3, 0xa7d5, 0xa7db].includes(code)
    || (code >= 0x10d70 && code <= 0x10d8f)
    || (code >= 0x16ebb && code <= 0x16ed8)
}

// Greek letters with iota subscript, which toUpperCase writes as two letters, each have a single
// capital that the server uses.
function singleUpperOfIotaSubscript(code: number): number | undefined {
  if (code >= 0x1f80 && code <= 0x1faf && (code & 0xf) < 8) {
    return code + 8
  }

  return [0x1fb3, 0x1fc3, 0x1ff3].includes(code) ? code + 9 : undefined
}

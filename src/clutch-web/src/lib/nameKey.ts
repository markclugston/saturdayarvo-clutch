// The browser copy of the rule for names that must be unique (NameKey on the server): two clash
// exactly when they differ only by letter case. Both are tested on
// src/test/categoryNameSamples.json. The server enforces it again.
import capitals from './nameKeyCapitals.json'

// The capital of each letter the key raises, pinned and shared with the server, so no browser's
// own casing changes a key.
const capitalOf = new Map(capitals.map(([letter, capital]) => [letter, capital]))

/** Equal for two names exactly when the server's keys for them are. Trim them first. */
export function nameKey(name: string): string {
  return Array.from(name, (character) => {
    const capital = capitalOf.get(character.codePointAt(0)!)
    return capital === undefined ? character : String.fromCodePoint(capital)
  }).join('')
}

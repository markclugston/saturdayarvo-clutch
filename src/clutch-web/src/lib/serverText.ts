// What the server counts as white space (.NET), which differs from String.prototype.trim: it
// includes U+0085 and excludes U+FEFF.
export const serverSpace = String.raw`\t-\r\x85\p{Z}`

const surroundingSpace = new RegExp(`^[${serverSpace}]+|(?<![${serverSpace}])[${serverSpace}]+$`, 'gu')

/** The value as the server trims it. */
export function trimLikeServer(value: string): string {
  return value.replace(surroundingSpace, '')
}

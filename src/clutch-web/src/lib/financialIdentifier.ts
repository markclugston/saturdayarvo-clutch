// The browser copy of the account and card number rule (AccountDescriptionValidator on the
// server). Both are tested on src/test/financialIdentifierSamples.json.
import { serverSpace } from './serverText'

const cardDigitGroups = /(?<![\p{L}\p{N}])[0-9]+(?:[ -]+[0-9]+)*(?![\p{L}\p{N}])/gu
const accountLabels = new RegExp(
  String.raw`(?<![\p{L}\p{N}])(?:account(?:[${serverSpace}]*(?:number|no\.?|#))?|acct(?:[${serverSpace}]*(?:number|no\.?|#))?|bsb[${serverSpace}]*/[${serverSpace}]*(?:account|acct)|(?:account|acct)[${serverSpace}]*/[${serverSpace}]*bsb|bsb)[${serverSpace}]*[:#-]?[${serverSpace}]*([0-9][0-9${serverSpace}.,/-]*[0-9])`,
  'giu',
)
const cardLabels = new RegExp(
  String.raw`(?<![\p{L}\p{N}])(?:card(?:holder)?(?:[${serverSpace}]*(?:number|no\.?|#))?|(?:credit|debit)[${serverSpace}]+card|pan)[${serverSpace}]*[:#-]?[${serverSpace}]*([0-9][0-9 -]*[0-9])`,
  'giu',
)

export function containsFinancialIdentifier(value: string): boolean {
  const text = asTheServerMatches(value)
  const digitsOf = (match: string) => match.replace(/[^0-9]/g, '')
  return [...text.matchAll(accountLabels)].some((match) => digitsOf(match[1]!).length >= 6)
    || [...text.matchAll(cardLabels)].some((match) => {
      const length = digitsOf(match[1]!).length
      return length >= 13 && length <= 19
    })
    || [...text.matchAll(cardDigitGroups)].some((match) => isCardNumber(digitsOf(match[0])))
}

// The server matches UTF-16 units, so a character outside the basic plane is never a letter or
// digit there, and it does not treat the long s as an s.
function asTheServerMatches(value: string): string {
  return value.replace(/[\u{10000}-\u{10FFFF}]/gu, '�').replaceAll('ſ', 'x')
}

function isCardNumber(digits: string): boolean {
  if ([13, 16, 19].includes(digits.length) && digits.startsWith('4')) {
    return true
  }

  if (digits.length === 15 && /^3[47]/.test(digits)) {
    return true
  }

  if (digits.length !== 16) {
    return false
  }

  const firstTwo = Number(digits.slice(0, 2))
  const firstFour = Number(digits.slice(0, 4))
  return (firstTwo >= 51 && firstTwo <= 55) || (firstFour >= 2221 && firstFour <= 2720)
}

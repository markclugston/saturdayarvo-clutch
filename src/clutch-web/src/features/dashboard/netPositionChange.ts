export type GoodWhen = 'up' | 'down'

/** What a change means: its status colour, and the word that says its direction. */
export function changeStatus(change: string, goodWhen: GoodWhen) {
  const value = Number(change)
  if (value === 0) {
    return { status: 'warning', direction: 'No change' } as const
  }

  const status = (value > 0) === (goodWhen === 'up') ? 'success' : 'danger'
  return { status, direction: value > 0 ? 'Increase' : 'Decrease' } as const
}

/**
 * The latest amount less the prior one, and that as a percentage of the prior amount's size (none when it
 * is zero). Both amounts carry their currency's minor units, so the sums are exact in minor units.
 */
export function netPositionChange(latest: string, prior: string) {
  const decimals = latest.split('.')[1]?.length ?? 0
  const before = BigInt(prior.replace('.', ''))
  const difference = BigInt(latest.replace('.', '')) - before
  const size = difference < 0n ? -difference : difference
  const digits = String(size).padStart(decimals + 1, '0')
  const whole = digits.slice(0, digits.length - decimals)
  const fraction = decimals > 0 ? `.${digits.slice(-decimals)}` : ''
  const change = `${difference < 0n ? '-' : ''}${whole}${fraction}`

  if (before === 0n) {
    return { change, percentage: undefined }
  }

  // Tenths of a percent, rounded half up.
  const base = before < 0n ? -before : before
  const tenths = (size * 2000n + base) / (base * 2n)
  const sign = difference > 0n ? '+' : difference < 0n ? '−' : ''
  return { change, percentage: `${sign}${tenths / 10n}.${tenths % 10n}%` }
}

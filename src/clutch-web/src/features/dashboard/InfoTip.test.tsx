import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { InfoTip } from './InfoTip'

const TEXT = 'The running total of cash invested, by month.'
const popup = () => document.querySelector('[data-slot="tooltip-popup"]')

const show = () => render(
  <>
    <InfoTip heading="Cash Invested Over Time" text={TEXT} />
    <button type="button">Elsewhere</button>
  </>,
)

const trigger = () => screen.getByRole('button', { name: 'About Cash Invested Over Time' })

describe('InfoTip', () => {
  it('is a named button described by its text', () => {
    show()

    expect(trigger()).toHaveAttribute('type', 'button')
    expect(trigger()).toHaveAccessibleDescription(TEXT)
  })

  it('shows on hover and closes on leave', async () => {
    const user = userEvent.setup()
    show()

    await user.hover(trigger())
    await waitFor(() => expect(popup()).toHaveTextContent(TEXT))
    await user.unhover(trigger())
    await user.hover(screen.getByRole('button', { name: 'Elsewhere' }))
    await waitFor(() => expect(popup()).not.toBeInTheDocument())
  })

  it('shows on keyboard focus and closes on Escape', async () => {
    const user = userEvent.setup()
    show()

    await user.tab()
    await waitFor(() => expect(popup()).toHaveTextContent(TEXT))
    await user.keyboard('{Escape}')
    await waitFor(() => expect(popup()).not.toBeInTheDocument())
    expect(trigger()).toHaveFocus()
  })
})

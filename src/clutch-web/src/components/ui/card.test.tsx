import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { Card, CardDescription, CardHeader } from './card'

describe('CardDescription', () => {
  it('is a paragraph in the secondary text colour, merging extra classes', () => {
    render(<CardDescription className="mt-1">As of 30 Nov 2026</CardDescription>)

    const description = screen.getByText('As of 30 Nov 2026')
    expect(description.tagName).toBe('P')
    expect(description).toHaveClass('text-sm', 'text-fg-secondary', 'mt-1')
    expect(description.className).not.toMatch(/danger|warning|success|fg-muted/)
  })
})

describe('Card', () => {
  it('has the standard card padding, and lets a caller name its slot', () => {
    render(<Card as="section" aria-label="Loan" data-slot="amortization-card" />)

    const card = screen.getByRole('region', { name: 'Loan' })
    expect(card).toHaveClass('rounded-card', 'bg-card', 'p-3', 'xl:p-5')
    expect(card).toHaveAttribute('data-slot', 'amortization-card')
  })
})

describe('CardHeader', () => {
  it('stacks the title and subtitle, with the action top right and level with the title', () => {
    render(
      <CardHeader
        action={<button type="button">Switch</button>}
        as="h2"
        description="Your Mortgage Balance Over Time"
        title="Home Amortization Schedule"
        titleId="home-heading"
      />,
    )

    const title = screen.getByRole('heading', { level: 2, name: 'Home Amortization Schedule' })
    expect(title).toHaveClass('text-base', 'font-semibold')
    expect(title).toHaveAttribute('id', 'home-heading')
    expect(title.nextElementSibling).toHaveTextContent('Your Mortgage Balance Over Time')
    expect(title.nextElementSibling).toHaveClass('text-sm', 'text-fg-secondary')

    const header = title.closest('[data-slot="card-header"]')
    expect(header).toHaveClass('flex', 'items-start', 'justify-between')
    expect(header?.lastElementChild).toContainElement(screen.getByRole('button', { name: 'Switch' }))
  })

  it('shows only the title when there is no subtitle or action', () => {
    render(<CardHeader as="h3" title="Cash at Bank" />)

    const title = screen.getByRole('heading', { level: 3, name: 'Cash at Bank' })
    expect(title.nextElementSibling).toBeNull()
    expect(title.closest('[data-slot="card-header"]')?.children).toHaveLength(1)
  })
})

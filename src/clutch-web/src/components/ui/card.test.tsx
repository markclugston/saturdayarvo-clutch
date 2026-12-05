import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { CardDescription } from './card'

describe('CardDescription', () => {
  it('is a paragraph in the secondary text colour, merging extra classes', () => {
    render(<CardDescription className="mt-1">As of 30 Nov 2026</CardDescription>)

    const description = screen.getByText('As of 30 Nov 2026')
    expect(description.tagName).toBe('P')
    expect(description).toHaveClass('text-sm', 'text-fg-secondary', 'mt-1')
    expect(description.className).not.toMatch(/danger|warning|success|fg-muted/)
  })
})

import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { AllocationConfidence } from './AllocationConfidence'

describe('AllocationConfidence', () => {
  it('shows an automatic allocation as a percentage', () => {
    render(<AllocationConfidence allocation="Automatic" confidencePercent={87} />)

    expect(screen.getByText('87%')).toBeInTheDocument()
  })

  it('marks a manual allocation as made by the user', () => {
    render(<AllocationConfidence allocation="Manual" confidencePercent={null} />)

    expect(screen.getByRole('img', { name: 'Allocated by you' })).toHaveAttribute('tabindex', '0')
  })

  it.each([
    [null, null],
    ['Automatic', null],
  ] as const)('is empty for allocation %s with confidence %s', (allocation, confidencePercent) => {
    const { container } = render(<AllocationConfidence allocation={allocation} confidencePercent={confidencePercent} />)

    expect(container).toBeEmptyDOMElement()
  })
})

import { render, screen } from '@testing-library/react'
import { expect, it } from 'vitest'
import { ContentPanel } from './content-panel'

it('is a positioned flex column that scrolls its own content', () => {
  render(<ContentPanel>Content</ContentPanel>)

  expect(screen.getByRole('main')).toHaveClass('relative', 'flex', 'min-h-0', 'flex-col', 'overflow-y-auto')
})

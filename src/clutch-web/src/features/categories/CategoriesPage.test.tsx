import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '@/lib/api/client'
import { renderWithQueryClient } from '@/test/renderWithQueryClient'
import {
  categoryNodesQueryKey,
  createCategoryNode,
  deleteCategoryNode,
  getCategoryNodes,
  getDeletionImpact,
  renameCategoryNode,
} from './api'
import { AddCategoryForm } from './AddCategoryForm'
import { CategoriesPage } from './CategoriesPage'

vi.mock('./api', () => ({
  categoryNodesQueryKey: ['category-nodes'],
  createCategoryNode: vi.fn(),
  deleteCategoryNode: vi.fn(),
  getCategoryNodes: vi.fn(),
  getDeletionImpact: vi.fn(),
  renameCategoryNode: vi.fn(),
}))

const food = { id: 'g1', parentId: null, name: 'Food', depth: 0 }
const groceries = { id: 'c1', parentId: 'g1', name: 'Groceries', depth: 1 }
const tree = [
  food,
  groceries,
  { id: 'c2', parentId: 'c1', name: 'Produce', depth: 2 },
  { id: 'g2', parentId: null, name: 'Home', depth: 0 },
]

describe('CategoriesPage', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    vi.mocked(getCategoryNodes).mockResolvedValue(tree)
  })

  it('shows an empty state when there are no items', async () => {
    vi.mocked(getCategoryNodes).mockResolvedValue([])
    renderWithQueryClient(<CategoriesPage />)
    expect(await screen.findByText(/no groups or categories yet/i)).toBeInTheDocument()
  })

  it('renders groups larger than categories, indented, with gaps between groups', async () => {
    renderWithQueryClient(<CategoriesPage />)

    const grid = within(await screen.findByRole('group', { name: 'Groups and categories' }))
    const group = grid.getByText('Food')
    const category = grid.getByText('Groceries')
    expect(group).toHaveClass('text-xl')
    expect(category).not.toHaveClass('text-xl')
    // Each top-level group sits in its own table.
    expect(grid.getAllByRole('table')).toHaveLength(2)
    expect(grid.getByText('Home').closest('table')).not.toBe(group.closest('table'))
    expect(category.closest('table')).toBe(group.closest('table'))
    expect(grid.getByText('Produce').closest('td')).toHaveStyle({ paddingLeft: 'calc(0.75rem + 3rem)' })
  })

  it('offers an indented parent dropdown with a none option and creates a group', async () => {
    const user = userEvent.setup()
    vi.mocked(createCategoryNode).mockResolvedValue(food)
    renderWithQueryClient(<AddCategoryForm />)

    const select = await screen.findByLabelText('Parent')
    await screen.findByRole('option', { name: /Produce/ })
    const options = Array.from(select.querySelectorAll('option')).map((option) => option.value)
    expect(options).toEqual(['', 'g1', 'c1', 'c2', 'g2'])
    expect(select.querySelector('option')).toHaveTextContent('None (create a group)')

    await user.type(screen.getByLabelText('Name'), 'Travel')
    await user.click(screen.getByRole('button', { name: 'Add' }))
    await waitFor(() => expect(createCategoryNode).toHaveBeenCalledWith('Travel', null))
    await waitFor(() => expect(screen.getByLabelText('Name')).toHaveValue(''))
  })

  async function renderAddForm() {
    const user = userEvent.setup()
    renderWithQueryClient(<AddCategoryForm />)
    await screen.findByRole('option', { name: /Food/ })
    return {
      user,
      name: screen.getByLabelText('Name'),
      parent: screen.getByLabelText('Parent'),
      add: screen.getByRole('button', { name: 'Add' }),
    }
  }

  it.each([
    ['', '', 'Enter a name of 1 to 100 characters'],
    ['', '   ', 'Enter a name of 1 to 100 characters'],
    ['', 'a'.repeat(101), 'Enter a name of 1 to 100 characters'],
    ['', 'food', 'Another item in the same place already has this name'],
    ['g1', 'groceries', 'Another item in the same place already has this name'],
  ])('rejects a new name under "%s" on the field and sends nothing: %j', async (parentId, typed, message) => {
    const { user, name, parent, add } = await renderAddForm()
    await user.selectOptions(parent, parentId)
    // Set directly, as `maxLength` stops typing past 100 characters.
    fireEvent.change(name, { target: { value: typed } })

    await user.click(add)

    expect(name).toHaveAccessibleDescription(message)
    expect(name).toBeInvalid()
    expect(name).toHaveFocus()
    expect(name).toHaveValue(typed)
    expect(createCategoryNode).not.toHaveBeenCalled()
  })

  it('clears the name error when the name or the parent changes', async () => {
    const { user, name, parent, add } = await renderAddForm()
    await user.type(name, 'Food')
    await user.click(add)
    expect(name).toBeInvalid()

    await user.selectOptions(parent, 'g1')
    expect(name).not.toBeInvalid()

    await user.selectOptions(parent, '')
    await user.click(add)
    await user.type(name, 's')
    expect(name).not.toBeInvalid()
    expect(createCategoryNode).not.toHaveBeenCalled()
  })

  it('accepts a name used under another parent', async () => {
    vi.mocked(createCategoryNode).mockResolvedValue(groceries)
    const { user, name, parent, add } = await renderAddForm()
    await user.selectOptions(parent, 'g2')
    await user.type(name, 'Groceries')

    await user.click(add)

    await waitFor(() => expect(createCategoryNode).toHaveBeenCalledWith('Groceries', 'g2'))
  })

  it.each([
    [400, 'Enter a name of 1 to 100 characters.'],
    [409, 'Another item in the same place already has this name.'],
  ])('shows the server’s %i name error on the field when adding', async (status, message) => {
    vi.mocked(createCategoryNode).mockRejectedValue(new ApiError(status, {
      status,
      detail: 'The request was refused.',
      errors: { name: [message] },
    }))
    const { user, name, parent, add } = await renderAddForm()
    await user.selectOptions(parent, 'g1')
    await user.type(name, 'Takeaway')

    await user.click(add)

    await waitFor(() => expect(name).toHaveAccessibleDescription(message))
    expect(name).toBeInvalid()
    expect(name).toHaveFocus()
    expect(name).toHaveValue('Takeaway')
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('shows an add failure that names no field for the whole form', async () => {
    vi.mocked(createCategoryNode).mockRejectedValue(new ApiError(404, {
      detail: 'The parent does not exist or is not available to this user.',
    }))
    const { user, name, add } = await renderAddForm()
    await user.type(name, 'Travel')

    await user.click(add)

    expect(await screen.findByRole('alert')).toHaveTextContent('The parent does not exist')
    expect(name).not.toBeInvalid()
    expect(name).toHaveValue('Travel')
  })

  async function startRename() {
    const user = userEvent.setup()
    renderWithQueryClient(<CategoriesPage />)
    await user.click(await screen.findByRole('button', { name: 'Rename Home' }))
    return {
      user,
      input: screen.getByLabelText('New name for Home'),
      save: screen.getByRole('button', { name: 'Save' }),
    }
  }

  it.each([
    ['', 'Enter a name of 1 to 100 characters'],
    ['   ', 'Enter a name of 1 to 100 characters'],
    ['a'.repeat(101), 'Enter a name of 1 to 100 characters'],
    ['FOOD', 'Another item in the same place already has this name'],
  ])('rejects the rename %j on the field and sends nothing', async (typed, message) => {
    const { user, input, save } = await startRename()
    fireEvent.change(input, { target: { value: typed } })

    await user.click(save)

    expect(input).toHaveAccessibleDescription(message)
    expect(input).toBeInvalid()
    expect(input).toHaveFocus()
    expect(input).toHaveValue(typed)
    expect(renameCategoryNode).not.toHaveBeenCalled()

    fireEvent.change(input, { target: { value: 'Garden' } })
    expect(input).not.toBeInvalid()
    expect(input).not.toHaveAccessibleDescription()
  })

  it('allows an item to keep its own name in another case', async () => {
    vi.mocked(renameCategoryNode).mockResolvedValue(groceries)
    const { user, input, save } = await startRename()
    await user.clear(input)
    await user.type(input, 'HOME')

    await user.click(save)

    await waitFor(() => expect(renameCategoryNode).toHaveBeenCalledWith('g2', 'HOME'))
  })

  it.each([
    [400, 'Enter a name of 1 to 100 characters.'],
    [409, 'Another item in the same place already has this name.'],
  ])('shows the server’s %i name error on the field when renaming', async (status, message) => {
    vi.mocked(renameCategoryNode).mockRejectedValue(new ApiError(status, {
      status,
      detail: 'The request was refused.',
      errors: { name: [message] },
    }))
    const { user, input, save } = await startRename()
    await user.clear(input)
    await user.type(input, 'House')

    await user.click(save)

    await waitFor(() => expect(input).toHaveAccessibleDescription(message))
    expect(input).toBeInvalid()
    expect(input).toHaveFocus()
    expect(input).toHaveValue('House')
    expect(screen.getAllByRole('alert')).toHaveLength(1)

    await user.click(screen.getByRole('button', { name: 'Cancel' }))
    await user.click(screen.getByRole('button', { name: 'Rename Home' }))
    expect(screen.getByLabelText('New name for Home')).not.toBeInvalid()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('shows a rename failure that names no field for the whole editor', async () => {
    vi.mocked(renameCategoryNode).mockRejectedValue(new ApiError(404, {
      detail: 'The item does not exist or is not available to this user.',
    }))
    const { user, input, save } = await startRename()
    await user.type(input, 's')

    await user.click(save)

    expect(await screen.findByRole('alert')).toHaveTextContent('The item does not exist')
    expect(input).not.toBeInvalid()
    expect(input).toHaveValue('Homes')
  })

  it('renames an item', async () => {
    const user = userEvent.setup()
    vi.mocked(renameCategoryNode).mockResolvedValue(groceries)
    renderWithQueryClient(<CategoriesPage />)

    await user.click(await screen.findByRole('button', { name: 'Rename Groceries' }))
    const input = screen.getByLabelText('New name for Groceries')
    await user.clear(input)
    await user.type(input, 'Supermarket')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(renameCategoryNode).toHaveBeenCalledWith('c1', 'Supermarket'))
  })

  it('manages focus for the delete dialog and Escape', async () => {
    const user = userEvent.setup()
    vi.mocked(getDeletionImpact).mockResolvedValue({ itemCount: 3 })
    renderWithQueryClient(<CategoriesPage />)

    const trigger = await screen.findByRole('button', { name: 'Delete Food' })
    await user.click(trigger)
    const cancel = await screen.findByRole('button', { name: 'Cancel' })
    // The dialog moves focus after it renders.
    await waitFor(() => expect(cancel).toHaveFocus())

    await user.keyboard('{Escape}')
    expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument()
    expect(trigger).toHaveFocus()

    await user.click(trigger)
    await user.click(await screen.findByRole('button', { name: 'Cancel' }))
    expect(trigger).toHaveFocus()
  })

  it('returns focus to the Rename button after saving or cancelling a rename', async () => {
    const user = userEvent.setup()
    vi.mocked(renameCategoryNode).mockResolvedValue(groceries)
    renderWithQueryClient(<CategoriesPage />)

    await user.click(await screen.findByRole('button', { name: 'Rename Groceries' }))
    await user.click(screen.getByRole('button', { name: 'Cancel' }))
    expect(screen.getByRole('button', { name: 'Rename Groceries' })).toHaveFocus()

    await user.click(screen.getByRole('button', { name: 'Rename Groceries' }))
    await user.click(screen.getByRole('button', { name: 'Save' }))
    await waitFor(() =>
      expect(screen.getByRole('button', { name: 'Rename Groceries' })).toHaveFocus())
  })

  it('returns to the empty state after deleting the last group', async () => {
    const user = userEvent.setup()
    const onlyGroup = { id: 'g9', parentId: null, name: 'Solo', depth: 0 }
    vi.mocked(getCategoryNodes)
      .mockResolvedValueOnce([onlyGroup])
      .mockResolvedValue([])
    vi.mocked(getDeletionImpact).mockResolvedValue({ itemCount: 1 })
    vi.mocked(deleteCategoryNode).mockResolvedValue(undefined)
    renderWithQueryClient(<CategoriesPage />)

    await user.click(await screen.findByRole('button', { name: 'Delete Solo' }))
    expect(await screen.findByRole('alertdialog')).toHaveTextContent('This will permanently delete Solo.')
    await user.click(screen.getByRole('button', { name: 'Delete' }))

    expect(await screen.findByText(/no groups or categories yet/i)).toBeInTheDocument()
    expect(deleteCategoryNode).toHaveBeenCalledWith('g9')
  })

  it('warns before deleting, naming descendants, and only deletes after confirmation', async () => {
    const user = userEvent.setup()
    vi.mocked(getDeletionImpact).mockResolvedValue({ itemCount: 3 })
    vi.mocked(deleteCategoryNode).mockResolvedValue(undefined)
    renderWithQueryClient(<CategoriesPage />)

    await user.click(await screen.findByRole('button', { name: 'Delete Food' }))
    const dialog = await screen.findByRole('alertdialog')
    expect(await screen.findByText(/and 2 categories inside it/)).toBeInTheDocument()
    expect(dialog).toHaveTextContent('Do you want to continue?')
    expect(deleteCategoryNode).not.toHaveBeenCalled()

    await user.click(screen.getByRole('button', { name: 'Cancel' }))
    expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument()
    expect(deleteCategoryNode).not.toHaveBeenCalled()

    await user.click(screen.getByRole('button', { name: 'Delete Food' }))
    await screen.findByText(/and 2 categories inside it/)
    await user.click(screen.getByRole('button', { name: 'Delete' }))
    await waitFor(() => expect(deleteCategoryNode).toHaveBeenCalledWith('g1'))
    expect(categoryNodesQueryKey).toEqual(['category-nodes'])
  })
})

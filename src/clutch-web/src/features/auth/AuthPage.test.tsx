import { fireEvent, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, expect, it, vi } from 'vitest'
import { ApiError } from '@/lib/api/client'
import { renderWithQueryClient } from '@/test/renderWithQueryClient'
import { register, signIn } from './api'
import { AuthPage } from './AuthPage'

vi.mock('./api', () => ({
  register: vi.fn(),
  signIn: vi.fn(),
}))

const requirements = 'Use at least 12 characters, including an uppercase letter, a lowercase letter, a number, and a symbol.'
const emailMessage = 'Enter a valid email address of up to 256 characters'
const password = 'Test-only!Password-123'

beforeEach(() => {
  vi.resetAllMocks()
})

it('says on the Email field that an account already exists, and offers sign-in', async () => {
  vi.mocked(register).mockRejectedValue(new ApiError(400, {
    title: 'The registration details are invalid.',
    detail: 'Correct the highlighted fields and try again.',
    errors: { email: ['An account with this email already exists.'] },
  }))
  const { user, email, secret, submit } = await setup()
  await user.type(email, 'user@example.com')
  await user.type(secret, password)

  await user.click(submit)

  await waitFor(() =>
    expect(email).toHaveAccessibleDescription('An account with this email already exists.'))
  expect(email).toHaveAttribute('aria-invalid', 'true')
  expect(email).toHaveFocus()
  expect(email).toHaveValue('user@example.com')
  expect(secret).toHaveValue(password)
  expect(screen.queryByText('Correct the highlighted fields and try again.')).not.toBeInTheDocument()
  expect(signIn).not.toHaveBeenCalled()
  expect(screen.getByRole('button', { name: 'Already Registered? Sign In' })).toBeInTheDocument()
})

async function setup({ registering = true } = {}) {
  const user = userEvent.setup()
  renderWithQueryClient(<AuthPage />)
  if (registering) {
    await user.click(screen.getByRole('button', { name: 'New Here? Create an Account' }))
  }
  return {
    user,
    email: screen.getByLabelText('Email'),
    secret: screen.getByLabelText('Password'),
    submit: screen.getByRole('button', { name: registering ? 'Create Account' : 'Sign In' }),
  }
}

it('describes the password requirements when creating an account', async () => {
  const user = userEvent.setup()
  renderWithQueryClient(<AuthPage />)

  expect(screen.getByLabelText('Password')).not.toHaveAccessibleDescription()
  await user.click(screen.getByRole('button', { name: 'New Here? Create an Account' }))

  expect(screen.getByLabelText('Password')).toHaveAccessibleDescription(requirements)

  await user.click(screen.getByRole('button', { name: 'Already Registered? Sign In' }))
  expect(screen.getByLabelText('Password')).not.toHaveAccessibleDescription()
})

it.each([
  ['', emailMessage],
  ['not-an-address', emailMessage],
  ["o'brien@example.com", emailMessage],
])('rejects the email "%s" on its field and sends nothing', async (typed, message) => {
  const { user, email, secret, submit } = await setup()
  fireEvent.change(email, { target: { value: typed } })
  await user.type(secret, password)

  await user.click(submit)

  expect(email).toHaveAccessibleDescription(message)
  expect(email).toBeInvalid()
  expect(email).toHaveFocus()
  expect(email).toHaveValue(typed)
  expect(secret).not.toBeInvalid()
  expect(register).not.toHaveBeenCalled()
  expect(signIn).not.toHaveBeenCalled()
})

it.each([
  ['Abcdefgh1!a', 'Use at least 12 characters'],
  ['alllowercase1!', 'Include an uppercase letter'],
  ['ALLUPPERCASE1!', 'Include a lowercase letter'],
  ['NoNumbersHere!', 'Include a number'],
  ['NoSymbolsHere1', 'Include a symbol'],
  [`Aa1!${'a'.repeat(253)}`, 'Use at most 256 characters'],
  ['abc', 'Use at least 12 characters. Include an uppercase letter. Include a number. Include a symbol'],
])('names every rule the password %s breaks and sends nothing', async (typed, message) => {
  const { user, email, secret, submit } = await setup()
  await user.type(email, 'user@example.com')
  // Set directly, as `maxLength` stops typing past 256 characters.
  fireEvent.change(secret, { target: { value: typed } })

  await user.click(submit)

  expect(secret).toHaveAccessibleDescription(`${requirements} ${message}`)
  expect(secret).toBeInvalid()
  expect(secret).toHaveFocus()
  expect(secret).toHaveValue(typed)
  expect(email).not.toBeInvalid()
  expect(register).not.toHaveBeenCalled()
})

it('shows both fields at once, focuses the first and clears each when its field changes', async () => {
  const { user, email, secret, submit } = await setup()

  await user.click(submit)

  // `aria-invalid` rather than `toBeInvalid`, which also counts the browser's own checks.
  expect(email).toHaveAttribute('aria-invalid', 'true')
  expect(secret).toHaveAttribute('aria-invalid', 'true')
  expect(email).toHaveFocus()
  await user.type(email, 'u')
  expect(email).not.toHaveAttribute('aria-invalid')
  expect(secret).toHaveAttribute('aria-invalid', 'true')
  await user.type(secret, 'a')
  expect(secret).not.toHaveAttribute('aria-invalid')
})

it('registers and signs in when both fields pass', async () => {
  vi.mocked(register).mockResolvedValue({ id: 'user-id', roles: [] })
  vi.mocked(signIn).mockResolvedValue()
  const { user, email, secret, submit } = await setup()
  await user.type(email, 'user@example.com')
  await user.type(secret, password)

  await user.click(submit)

  await waitFor(() => expect(signIn).toHaveBeenCalledWith('user@example.com', password))
  expect(register).toHaveBeenCalledWith('user@example.com', password)
})

it('shows the server’s errors on their fields and keeps what was typed', async () => {
  vi.mocked(register).mockRejectedValue(new ApiError(400, {
    title: 'The registration details are invalid.',
    detail: 'Correct the highlighted fields and try again.',
    errors: {
      email: ['Enter a valid email address of up to 256 characters.'],
      password: ['Include a number.', 'Include a symbol.'],
    },
  }))
  const { user, email, secret, submit } = await setup()
  await user.type(email, 'user@example.com')
  await user.type(secret, password)

  await user.click(submit)

  await waitFor(() => expect(email).toHaveAccessibleDescription(`${emailMessage}.`))
  expect(secret).toHaveAccessibleDescription(`${requirements} Include a number. Include a symbol.`)
  expect(email).toHaveFocus()
  expect(email).toHaveValue('user@example.com')
  expect(secret).toHaveValue(password)
  expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  expect(signIn).not.toHaveBeenCalled()
})

it('shows a registration rejection that names no field for the whole form', async () => {
  vi.mocked(register).mockRejectedValue(new ApiError(400, {
    title: 'The account could not be created.',
    detail: 'Check that your password meets the requirements, or try signing in if you already have an account.',
  }))
  const { user, email, secret, submit } = await setup()
  await user.type(email, 'user@example.com')
  await user.type(secret, password)

  await user.click(submit)

  expect(await screen.findByRole('alert')).toHaveTextContent('Check that your password meets the requirements')
  expect(email).not.toBeInvalid()
  expect(secret).not.toBeInvalid()
})

it.each([
  ['', password, emailMessage, undefined],
  ['not-an-address', password, emailMessage, undefined],
  ['user@example.com', '', undefined, 'Enter your password'],
  ['user@example.com', '   ', undefined, 'Enter your password'],
  ['user@example.com', 'p'.repeat(257), undefined, 'Use at most 256 characters'],
])('at sign-in, refuses "%s" with "%s" on the field and sends nothing', async (
  typedEmail, typedPassword, emailError, passwordError,
) => {
  const { user, email, secret, submit } = await setup({ registering: false })
  fireEvent.change(email, { target: { value: typedEmail } })
  // Set directly, as `maxLength` stops typing past 256 characters.
  fireEvent.change(secret, { target: { value: typedPassword } })

  await user.click(submit)

  for (const [field, message] of [[email, emailError], [secret, passwordError]] as const) {
    if (message) {
      expect(field).toHaveAccessibleDescription(message)
      expect(field).toHaveAttribute('aria-invalid', 'true')
    } else {
      expect(field).not.toHaveAttribute('aria-invalid')
    }
  }
  expect(emailError ? email : secret).toHaveFocus()
  expect(signIn).not.toHaveBeenCalled()
})

it('shows the server’s sign-in errors on their fields and keeps what was typed', async () => {
  vi.mocked(signIn).mockRejectedValue(new ApiError(400, {
    title: 'The sign-in details are invalid.',
    detail: 'Correct the highlighted fields and try again.',
    errors: {
      email: ['Enter a valid email address of up to 256 characters.'],
      password: ['Enter your password.'],
    },
  }))
  const { user, email, secret, submit } = await setup({ registering: false })
  await user.type(email, 'user@example.com')
  await user.type(secret, password)

  await user.click(submit)

  await waitFor(() => expect(email).toHaveAccessibleDescription(`${emailMessage}.`))
  expect(secret).toHaveAccessibleDescription('Enter your password.')
  expect(email).toHaveFocus()
  expect(email).toHaveValue('user@example.com')
  expect(secret).toHaveValue(password)
  expect(screen.queryByText('Correct the highlighted fields and try again.')).not.toBeInTheDocument()
})

it('keeps sign-in failures non-specific and checks no registration rule', async () => {
  vi.mocked(signIn).mockRejectedValue(new ApiError(401, { title: 'The sign-in details are invalid.' }))
  const { user, email, secret, submit } = await setup({ registering: false })
  await user.type(email, 'user@example.com')
  await user.type(secret, 'x')

  await user.click(submit)

  expect(await screen.findByRole('alert')).toHaveTextContent('The sign-in details are invalid.')
  expect(email).not.toBeInvalid()
  expect(secret).not.toBeInvalid()
  expect(secret).not.toHaveAccessibleDescription()
  expect(signIn).toHaveBeenCalledWith('user@example.com', 'x')
})

it('drops field errors when switching between sign-in and registration', async () => {
  const { user, submit } = await setup()
  await user.click(submit)

  await user.click(screen.getByRole('button', { name: 'Already Registered? Sign In' }))

  expect(screen.getByLabelText('Email')).not.toHaveAttribute('aria-invalid')
  expect(screen.getByLabelText('Password')).not.toHaveAttribute('aria-invalid')
})

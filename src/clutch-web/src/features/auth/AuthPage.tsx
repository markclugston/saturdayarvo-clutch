import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { flushSync } from 'react-dom'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { ContentPanel } from '@/components/ui/content-panel'
import { ErrorMessage } from '@/components/ui/error-message'
import { FloatingField } from '@/components/ui/floating-field'
import { ApiError } from '@/lib/api/client'
import { register, signIn } from './api'
import { maximumCredentialLength, validateEmail, validatePassword } from './registrationValidation'

type FieldErrors = { email?: string; password?: string }

export function AuthPage({ inert = false }: { inert?: boolean }) {
  const queryClient = useQueryClient()
  const [isRegistering, setIsRegistering] = useState(false)
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [errors, setErrors] = useState<FieldErrors>({})
  const authMutation = useMutation({
    mutationFn: async () => {
      if (isRegistering) {
        await register(email, password)
      }

      await signIn(email, password)
    },
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['session'] })
    },
  })

  /** Shows the errors and moves to the first failing field, which then reads its message out. */
  function showErrors(form: HTMLFormElement, found: FieldErrors) {
    // Rendered first, so the field is already described by its message when it takes focus.
    flushSync(() => setErrors(found))
    form.querySelector<HTMLElement>('[aria-invalid="true"]')?.focus()
  }

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (authMutation.isPending) {
      return
    }

    // Sign-in checks no registration rule and stays non-specific.
    if (!isRegistering) {
      authMutation.mutate()
      return
    }

    const form = event.currentTarget
    const found: FieldErrors = {
      email: validateEmail(email),
      password: joined(validatePassword(password), '. '),
    }
    showErrors(form, found)
    if (found.email || found.password) {
      authMutation.reset()
      return
    }

    authMutation.mutate(undefined, {
      onError: (error) => showErrors(form, serverFieldErrors(error)),
    })
  }

  return (
    <div className="flex min-h-svh bg-canvas">
      <ContentPanel inert={inert}>
        {/* Auto margins centre the card in the panel's full-height column and never push its top off a short screen. */}
        <Card
          aria-labelledby="auth-heading"
          as="section"
          className="m-auto w-full max-w-md space-y-6 p-6"
        >
          <div>
            <h1
              className="text-2xl font-semibold"
              id="auth-heading"
            >
              {isRegistering ? 'Create Your Account' : 'Sign In'}
            </h1>
            <p className="mt-2 text-sm text-fg-secondary">
              Your account and transaction data are private to you.
            </p>
          </div>
          {/* Registration shows its own field errors; sign-in keeps the browser's checks. */}
          <form className="space-y-4" noValidate={isRegistering} onSubmit={submit}>
            <FloatingField
              autoComplete="email"
              error={errors.email}
              id="email"
              label="Email"
              maxLength={maximumCredentialLength}
              onChange={(event) => {
                setEmail(event.currentTarget.value)
                setErrors((current) => ({ ...current, email: undefined }))
              }}
              required
              type="email"
              value={email}
            />
            <FloatingField
              autoComplete={isRegistering ? 'new-password' : 'current-password'}
              description={isRegistering
                ? {
                  id: 'password-requirements',
                  text: 'Use at least 12 characters, including an uppercase letter, a lowercase letter, a number, and a symbol.',
                }
                : undefined}
              error={errors.password}
              id="password"
              label="Password"
              maxLength={maximumCredentialLength}
              onChange={(event) => {
                setPassword(event.currentTarget.value)
                setErrors((current) => ({ ...current, password: undefined }))
              }}
              required
              type="password"
              value={password}
            />
            <Button
              className="w-full"
              disabled={authMutation.isPending}
              type="submit"
            >
              {authMutation.isPending
                ? 'Please wait…'
                : isRegistering
                  ? 'Create Account'
                  : 'Sign In'}
            </Button>
            {authMutation.isError && namesNoField(authMutation.error) && (
              <ErrorMessage>{getErrorMessage(authMutation.error)}</ErrorMessage>
            )}
          </form>
          <Button
            onClick={() => {
              authMutation.reset()
              setErrors({})
              setIsRegistering(!isRegistering)
            }}
            type="button"
            variant="tertiary"
          >
            {isRegistering ? 'Already Registered? Sign In' : 'New Here? Create an Account'}
          </Button>
        </Card>
      </ContentPanel>
    </div>
  )
}

/** A field's messages as one, or undefined when there are none. */
function joined(messages: string[] | undefined, separator: string): string | undefined {
  return messages?.length ? messages.join(separator) : undefined
}

// The server's messages end with a full stop.
function serverFieldErrors(error: Error): FieldErrors {
  const errors = error instanceof ApiError ? error.problem.errors : undefined
  return {
    email: joined(errors?.email, ' '),
    password: joined(errors?.password, ' '),
  }
}

/** Whether any part of a rejection has no field to show it, so the form must. */
function namesNoField(error: Error): boolean {
  const keys = error instanceof ApiError ? Object.keys(error.problem.errors ?? {}) : []
  return keys.length === 0 || keys.some((key) => key !== 'email' && key !== 'password')
}

function getErrorMessage(error: Error): string {
  return error instanceof ApiError
    ? error.problem.detail ?? error.problem.title ?? 'The request could not be completed.'
    : 'The request could not be completed.'
}

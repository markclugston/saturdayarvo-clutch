import { ApiError } from '@/lib/api/client'

export function getErrorMessage(error: Error): string {
  return error instanceof ApiError
    ? error.problem.detail ?? error.problem.title ?? 'The request could not be completed.'
    : 'The request could not be completed.'
}

/** The server's message for the name field, if the rejection has one. */
export function getNameError(error: Error): string | undefined {
  return error instanceof ApiError ? error.problem.errors?.name?.[0] : undefined
}

/** Whether any part of a rejection has no field to show it, so the form must. */
export function namesNoField(error: Error): boolean {
  const keys = error instanceof ApiError ? Object.keys(error.problem.errors ?? {}) : []
  return keys.length === 0 || keys.some((key) => key !== 'name')
}

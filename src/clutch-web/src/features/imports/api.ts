import { z } from 'zod'
import { ApiError, apiRequest } from '@/lib/api/client'
import {
  ConfirmImportResponseSchema,
  AccountCsvFileConfigurationsSchema,
  ImportFileSizeLimitSchema,
  ImportReviewSchema,
  ImportStatusSchema,
  TransactionPageSchema,
  type ImportReview,
  type TransactionPage,
} from '@/lib/api/schemas'

export type ImportMapping = {
  dateColumn: number
  descriptionColumn: number
  dateFormat: string
  amountMode: 'Signed' | 'SeparateIncomingOutgoing' | 'AmountWithDirection'
  signedAmountColumn?: number | null
  incomingAmountColumn?: number | null
  outgoingAmountColumn?: number | null
  amountColumn?: number | null
  directionColumn?: number | null
  incomingSign?: 'Positive' | 'Negative' | null
  incomingDirectionValue?: string | null
  outgoingDirectionValue?: string | null
  numberFormat: string
  balanceColumn?: number | null
}

/**
 * An unchanged saved configuration is sent by ID only; the server loads its values. A name with
 * values asks the server to save them: as a new configuration, or, with a user configuration's ID
 * and the version they were changed from, as an update of it.
 */
export type CsvFileConfigurationSelection =
  | { configurationId: string }
  | {
    configurationName: string
    mapping: ImportMapping
    configurationId?: string
    configurationVersion?: number
  }

const EmptyResponseSchema = z.undefined()

export function getImportStatus(accountId: string, reviewId?: string, signal?: AbortSignal) {
  const query = reviewId ? `?${new URLSearchParams({ reviewId })}` : ''
  return apiRequest(
    `/api/accounts/${encodeURIComponent(accountId)}/import-status${query}`,
    ImportStatusSchema.refine((status) =>
      status.accountId === accountId
      && (reviewId ? status.watchedImport?.id === reviewId : status.watchedImport === null)),
    { signal, cache: 'no-store' },
  )
}

export async function createImportReview(
  accountId: string,
  file: File,
  selection: CsvFileConfigurationSelection,
): Promise<ImportReview> {
  const formData = new FormData()
  formData.append('file', file)
  if (selection.configurationId !== undefined) {
    formData.append('configurationId', selection.configurationId)
  }
  if ('configurationName' in selection) {
    if (selection.configurationVersion !== undefined) {
      formData.append('configurationVersion', String(selection.configurationVersion))
    }
    formData.append('configurationName', selection.configurationName)
    formData.append('mapping', JSON.stringify(selection.mapping))
  }
  try {
    return await apiRequest(
      `/api/accounts/${encodeURIComponent(accountId)}/import-reviews`,
      ImportReviewSchema,
      { method: 'POST', body: formData },
    )
  } catch (error) {
    if (error instanceof ApiError && error.status === 201) {
      const match = error.location?.match(
        /^\/api\/import-reviews\/([0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12})$/i,
      )
      const parsedId = z.uuid().safeParse(match?.[1])
      const reviewId = parsedId.success ? parsedId.data : undefined
      if (reviewId) {
        try {
          await cancelImportReview(reviewId)
        } catch {
          throw new ApiError(201, {
            title: 'The review response was invalid and the review could not be cancelled. Use the recovery option below.',
            status: 201,
          })
        }
      }
    }
    throw error
  }
}

export function getImportFileSizeLimit() {
  return apiRequest('/api/import-limits/file-size', ImportFileSizeLimitSchema)
}

export function getAccountCsvFileConfigurations(accountId: string) {
  return apiRequest(
    `/api/accounts/${encodeURIComponent(accountId)}/csv-file-configurations`,
    AccountCsvFileConfigurationsSchema,
  )
}

export function deleteCsvFileConfiguration(configurationId: string): Promise<void> {
  return apiRequest(
    `/api/csv-file-configurations/${encodeURIComponent(configurationId)}`,
    EmptyResponseSchema,
    { method: 'DELETE' },
  )
}

export function confirmImportReview(
  reviewId: string,
  confirmPossibleDuplicates: boolean,
) {
  return apiRequest(
    `/api/import-reviews/${encodeURIComponent(reviewId)}/confirm`,
    ConfirmImportResponseSchema,
    {
      method: 'POST',
      body: JSON.stringify({ confirmPossibleDuplicates }),
    },
  )
}

export function cancelImportReview(reviewId: string): Promise<void> {
  return apiRequest(
    `/api/import-reviews/${encodeURIComponent(reviewId)}`,
    EmptyResponseSchema,
    { method: 'DELETE' },
  )
}

export async function cancelActiveImportReview(accountId: string, reviewId: string): Promise<void> {
  const target = z.uuid().parse(reviewId)
  return apiRequest(
    `/api/accounts/${encodeURIComponent(accountId)}/active-import-review?${new URLSearchParams({ reviewId: target })}`,
    EmptyResponseSchema,
    { method: 'DELETE' },
  )
}

export function getTransactions(
  accountId: string,
  cursor?: string,
  pageSize = 50,
): Promise<TransactionPage> {
  const query = new URLSearchParams({ pageSize: String(pageSize) })
  if (cursor) {
    query.set('cursor', cursor)
  }

  return apiRequest(
    `/api/accounts/${encodeURIComponent(accountId)}/transactions?${query.toString()}`,
    TransactionPageSchema,
  )
}

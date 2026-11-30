import { afterEach, expect, it, vi } from 'vitest'
import { clearCsrfToken } from '@/lib/api/client'
import {
  confirmImportReview,
  cancelActiveImportReview,
  createImportReview,
  deleteCsvFileConfiguration,
  getAccountCsvFileConfigurations,
  getImportStatus,
  getImportUploadLimits,
  type ImportMapping,
} from './api'

const reviewId = '550e8400-e29b-41d4-a716-446655440002'
const accountId = '550e8400-e29b-41d4-a716-446655440000'
const configurationId = '6f0d8c0e-2b1a-4c55-9d53-0a6b4f0b7a11'
const mapping: ImportMapping = {
  dateColumn: 0,
  descriptionColumn: 1,
  dateFormat: 'yyyy-MM-dd',
  amountMode: 'Signed',
  signedAmountColumn: 2,
  incomingSign: 'Positive',
  numberFormat: 'dot-decimal-comma-grouping',
}

afterEach(() => {
  clearCsrfToken()
  vi.unstubAllGlobals()
})

const available = { accountId, availability: 'Available', activeImport: null, watchedImport: null }
const expiresAtUtc = '2026-11-17T09:00:00Z'

it.each([
  available,
  ...(['Preview', 'Processing', 'Unknown'] as const).map((stage) => ({
    ...available, availability: 'Blocked',
    activeImport: { id: reviewId, stage, canEnd: stage === 'Preview', expiresAtUtc: stage === 'Preview' ? expiresAtUtc : null },
  })),
])('reads validated availability: %j', async (status) => {
  const controller = new AbortController()
  const fetchMock = vi.fn(async () => Response.json(status))
  vi.stubGlobal('fetch', fetchMock)
  await expect(getImportStatus(accountId, undefined, controller.signal)).resolves.toEqual(status)
  expect(fetchMock).toHaveBeenCalledWith(
    `/api/accounts/${accountId}/import-status`,
    expect.objectContaining({ signal: controller.signal, cache: 'no-store' }),
  )
})

it.each([
  { id: reviewId, state: 'Ready', expiresAtUtc },
  { id: reviewId, state: 'Processing' },
  { id: reviewId, state: 'Ended', endedAtUtc: expiresAtUtc, endedBy: { userId: 'owner', userName: 'owner@example.test' } },
  { id: reviewId, state: 'Expired' },
  { id: reviewId, state: 'Unavailable' },
])('reads the exact watched state: %j', async (watchedImport) => {
  vi.stubGlobal('fetch', vi.fn(async () => Response.json({ ...available, watchedImport })))
  await expect(getImportStatus(accountId, reviewId)).resolves.toMatchObject({ watchedImport })
})

it.each([
  { ...available, activeImport: { id: reviewId, stage: 'Preview', canEnd: true, expiresAtUtc } },
  { ...available, availability: 'Blocked' },
  { ...available, availability: 'Maybe' },
  { ...available, accountId: reviewId },
  { ...available, watchedImport: { id: reviewId, state: 'Unknown' } },
  ...([
    { id: 'invalid', stage: 'Preview', canEnd: true, expiresAtUtc },
    { id: reviewId, stage: 'Processing', canEnd: true, expiresAtUtc: null },
    { id: reviewId, stage: 'Preview', canEnd: true, expiresAtUtc: 'invalid' },
    { id: reviewId, stage: 'Unknown', canEnd: false, expiresAtUtc },
  ]).map((activeImport) => ({ ...available, availability: 'Blocked', activeImport })),
])('rejects invalid availability instead of enabling a new import: %j', async (status) => {
  vi.stubGlobal('fetch', vi.fn(async () => Response.json(status)))
  await expect(getImportStatus(accountId)).rejects.toThrow('invalid response')
})

it.each([
  null,
  { id: accountId, state: 'Expired' },
  { id: reviewId, state: 'Ready', expiresAtUtc: 'not-a-date' },
  { id: reviewId, state: 'Ended', endedAtUtc: expiresAtUtc, endedBy: { userId: 'owner', userName: '  ' } },
])('rejects missing or invalid watched identity: %j', async (watchedImport) => {
  vi.stubGlobal('fetch', vi.fn(async () => Response.json({ ...available, watchedImport })))
  await expect(getImportStatus(accountId, reviewId)).rejects.toThrow('invalid response')
})

it('preserves status errors and cancellation instead of reporting availability', async () => {
  vi.stubGlobal('fetch', vi.fn(async () => Response.json({ title: 'Status failed' }, { status: 503 })))
  await expect(getImportStatus(accountId)).rejects.toMatchObject({ status: 503 })
  vi.stubGlobal('fetch', vi.fn(async (_input, init?: RequestInit) => {
    init?.signal?.throwIfAborted()
    throw new Error('Expected an aborted read')
  }))
  const controller = new AbortController()
  controller.abort(new DOMException('Timed out', 'TimeoutError'))
  await expect(getImportStatus(accountId, undefined, controller.signal)).rejects.toMatchObject({ name: 'TimeoutError' })
})

it('ends only the exact required review target', async () => {
  const fetchMock = vi.fn(async (input: RequestInfo | URL) =>
    String(input) === '/api/security/csrf-token'
      ? Response.json({ requestToken: 'token' })
      : new Response(null, { status: 204 }))
  vi.stubGlobal('fetch', fetchMock)
  await cancelActiveImportReview(accountId, reviewId)
  expect(fetchMock).toHaveBeenCalledWith(
    `/api/accounts/${accountId}/active-import-review?reviewId=${reviewId}`,
    expect.objectContaining({ method: 'DELETE' }),
  )
})

it('refuses an invalid end target without an account-only request', async () => {
  const fetchMock = vi.fn()
  vi.stubGlobal('fetch', fetchMock)
  await expect(cancelActiveImportReview(accountId, '')).rejects.toThrow()
  expect(fetchMock).not.toHaveBeenCalled()
})

it.each([204, 500])('cancels the specific review after an invalid 201 response (cleanup %s)', async (cleanupStatus) => {
  const requests: string[] = []
  vi.stubGlobal('fetch', vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
    const path = String(input)
    requests.push(`${init?.method ?? 'GET'} ${path}`)
    if (path === '/api/security/csrf-token') {
      return Response.json({ requestToken: 'token' })
    }
    if (path === `/api/accounts/${accountId}/import-reviews`) {
      return Response.json({ invalid: true }, {
        status: 201,
        headers: { Location: `/api/import-reviews/${reviewId}` },
      })
    }
    if (path === `/api/import-reviews/${reviewId}`) {
      return cleanupStatus === 204
        ? new Response(null, { status: 204 })
        : Response.json({ title: 'Cleanup failed' }, { status: 500 })
    }
    throw new Error(`Unexpected request: ${path}`)
  }))

  await expect(createImportReview(accountId, new File(['csv'], 'file.csv'), { configurationId }))
    .rejects.toThrow(cleanupStatus === 204 ? 'invalid response' : 'could not be cancelled')
  expect(requests).toContain(`DELETE /api/import-reviews/${reviewId}`)
})

it('does not cancel an arbitrary location from an invalid response', async () => {
  const requests: string[] = []
  vi.stubGlobal('fetch', vi.fn(async (input: RequestInfo | URL) => {
    const path = String(input)
    requests.push(path)
    if (path === '/api/security/csrf-token') {
      return Response.json({ requestToken: 'token' })
    }
    return Response.json({}, { status: 201, headers: { Location: '/api/import-reviews/not-a-guid' } })
  }))

  await expect(createImportReview(accountId, new File(['csv'], 'file.csv'), { configurationId }))
    .rejects.toThrow('invalid response')
  expect(requests).toHaveLength(2)
})

it.each([
  { rememberedConfigurationId: null, configurations: [] },
  {
    rememberedConfigurationId: configurationId,
    configurations: [{ id: configurationId, name: 'Bankwest', isSystem: true, version: 1, mapping }],
  },
])('retrieves a validated list of the account’s configurations: %j', async (list) => {
  const fetchMock = vi.fn(async () => Response.json(list))
  vi.stubGlobal('fetch', fetchMock)

  await expect(getAccountCsvFileConfigurations(accountId)).resolves.toEqual(list)
  expect(fetchMock).toHaveBeenCalledWith(
    `/api/accounts/${accountId}/csv-file-configurations`,
    expect.objectContaining({ method: 'GET' }),
  )
})

it('preserves a configuration retrieval problem as an ApiError', async () => {
  vi.stubGlobal('fetch', vi.fn(async () => Response.json({
    status: 500,
    title: 'An unexpected error occurred.',
  }, { status: 500, headers: { 'Content-Type': 'application/problem+json' } })))

  await expect(getAccountCsvFileConfigurations(accountId)).rejects.toMatchObject({
    name: 'ApiError',
    status: 500,
  })
})

it('rejects malformed saved configurations instead of treating them as empty', async () => {
  vi.stubGlobal('fetch', vi.fn(async () => Response.json({ mapping: { dateColumn: -1 } })))

  await expect(getAccountCsvFileConfigurations(accountId)).rejects.toThrow('invalid response')
})

async function postedReviewForm(selection: Parameters<typeof createImportReview>[2]) {
  let body: FormData | undefined
  vi.stubGlobal('fetch', vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
    if (String(input) === '/api/security/csrf-token') {
      return Response.json({ requestToken: 'token' })
    }

    body = init?.body as FormData
    return Response.json({ title: 'Stop here' }, { status: 400 })
  }))
  await expect(createImportReview(accountId, new File(['csv'], 'file.csv'), selection)).rejects.toThrow()
  return body!
}

it('sends only the ID of a saved configuration with the file', async () => {
  const form = await postedReviewForm({ configurationId })

  expect(form.has('file')).toBe(true)
  expect(form.get('configurationId')).toBe(configurationId)
  expect(form.has('configurationName')).toBe(false)
  expect(form.has('mapping')).toBe(false)
})

it.each([
  ['a new configuration', {}, ['configurationName', 'file', 'mapping']],
  [
    'changes from a system configuration',
    { configurationId },
    ['configurationId', 'configurationName', 'file', 'mapping'],
  ],
  [
    'changes from a user configuration',
    { configurationId, configurationVersion: 3 },
    ['configurationId', 'configurationName', 'configurationVersion', 'file', 'mapping'],
  ],
])('sends the name and values of %s with the file', async (_case, source, fields) => {
  const form = await postedReviewForm({ ...source, configurationName: 'My Bank', mapping })

  const sent: string[] = []
  form.forEach((_value, key) => sent.push(key))
  expect(sent.sort()).toEqual(fields)
  expect(form.get('configurationName')).toBe('My Bank')
  expect(JSON.parse(String(form.get('mapping')))).toEqual(mapping)
  if ('configurationId' in source) {
    expect(form.get('configurationId')).toBe(configurationId)
  }
  if ('configurationVersion' in source) {
    expect(form.get('configurationVersion')).toBe('3')
  }
})

it('reads the ID of the configuration the review used or saved', async () => {
  const review = {
    id: reviewId,
    accountId,
    currencyCode: 'AUD',
    rowCount: 1,
    importRowCount: 1,
    duplicateConfirmationRequired: false,
    expiresAtUtc,
    configurationId,
    rows: [{
      sourceRowNumber: 2,
      transactionDate: '2025-01-15',
      description: 'Market',
      amount: '10',
      direction: 'Outgoing',
      isPossibleDuplicate: false,
      isExcluded: false,
    }],
  }
  vi.stubGlobal('fetch', vi.fn(async (input: RequestInfo | URL) =>
    String(input) === '/api/security/csrf-token'
      ? Response.json({ requestToken: 'token' })
      : Response.json(review, { status: 201 })))

  await expect(createImportReview(accountId, new File(['csv'], 'file.csv'), { configurationId }))
    .resolves.toMatchObject({ configurationId })
})

it('deletes one configuration by its ID', async () => {
  const fetchMock = vi.fn(async (input: RequestInfo | URL) =>
    String(input) === '/api/security/csrf-token'
      ? Response.json({ requestToken: 'token' })
      : new Response(null, { status: 204 }))
  vi.stubGlobal('fetch', fetchMock)

  await expect(deleteCsvFileConfiguration(configurationId)).resolves.toBeUndefined()
  expect(fetchMock).toHaveBeenCalledWith(
    `/api/csv-file-configurations/${configurationId}`,
    expect.objectContaining({ method: 'DELETE' }),
  )
})

it('reads the upload limits', async () => {
  const limits = { maxFileSizeBytes: 10485760, maxRowsPerImport: 10000 }
  const fetchMock = vi.fn(async () => Response.json(limits))
  vi.stubGlobal('fetch', fetchMock)

  await expect(getImportUploadLimits()).resolves.toEqual(limits)
  expect(fetchMock).toHaveBeenCalledWith(
    '/api/import-limits/upload',
    expect.objectContaining({ method: 'GET', credentials: 'same-origin' }),
  )
})

it('refuses upload limits it cannot use', async () => {
  vi.stubGlobal('fetch', vi.fn(async () => Response.json({ maxFileSizeBytes: 0 })))

  await expect(getImportUploadLimits()).rejects.toMatchObject({
    problem: { title: 'The server returned an invalid response.' },
  })
})

it('preserves why a configuration could not be deleted', async () => {
  vi.stubGlobal('fetch', vi.fn(async (input: RequestInfo | URL) =>
    String(input) === '/api/security/csrf-token'
      ? Response.json({ requestToken: 'token' })
      : Response.json({ errors: { code: ['CsvFileConfigurationUnavailable'] } }, { status: 404 })))

  await expect(deleteCsvFileConfiguration(configurationId)).rejects.toMatchObject({
    status: 404,
    problem: { errors: { code: ['CsvFileConfigurationUnavailable'] } },
  })
})

it('reads a successful confirmation', async () => {
  vi.stubGlobal('fetch', vi.fn(async (input: RequestInfo | URL) => {
    if (String(input) === '/api/security/csrf-token') {
      return Response.json({ requestToken: 'token' })
    }

    return Response.json({ importedCount: 1, completedAtUtc: '2025-01-15T13:50:00.000Z' })
  }))

  await expect(confirmImportReview(reviewId, false)).resolves.toEqual({
    importedCount: 1,
    completedAtUtc: '2025-01-15T13:50:00.000Z',
  })
})

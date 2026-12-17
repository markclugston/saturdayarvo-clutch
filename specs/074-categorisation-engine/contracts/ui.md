# Contract: Budget Page Refresh (FR-071, FR-066)

No component, text, layout or style changes (FR-070). Budget queries refetch when the server says
categorisations changed. Design: [research.md](../research.md) R5.

## Endpoint

`GET /api/budget-review/events`, `text/event-stream`, in the authorised `/api/budget-review` group (Identity
cookie). Its only input is the optional `Last-Event-ID` header. The response is not compressed, and it ends when the client disconnects or the instance
stops.

| Line | When |
|---|---|
| `id: {revision}` `event: categorised` `data: {revision}` | On connect (the current revision, `0` when the user has none), then each time the caller's `ViewRevision` rises |
| `: keep-alive` | Every 15 s with no event |

- With a `Last-Event-ID` header, the first event is sent only if the revision is newer than that id.
- `Last-Event-ID` is validated on the server (SEC-001): it is accepted only as a non-negative integer of at
  most 19 digits. Any other value is ignored, as though the header were absent; it is never echoed back.
- At most 5 open streams per user per instance, and at most 1,000 per instance from all users. Beyond
  either, a new stream gets `429` in the existing ProblemDetails form.
- A stream never outlives the sign-in that opened it (SEC-001). It ends normally when the sign-in
  expires, when the user signs out on this instance, and in any case after 10 minutes. `EventSource`
  then reconnects with `Last-Event-ID` and is authorised again, so a sign-out on another instance ends
  access within 10 minutes, and a reconnect after sign-out gets `401`.
- Opening or reopening the stream never renews the sign-in (SEC-001), so an idle open page does not
  keep its user signed in.
- The revision is the only value sent. It carries no transaction or category data (SEC-003).

## Web

| Piece | Change |
|---|---|
| `useCategorisationEvents()` (new, `useCategorisationEvents.ts`) | opens one `EventSource('/api/budget-review/events')` while the Budget page is mounted, closes it on unmount, and tracks the latest revision |
| `useCategorisationEvents()` after an error response | when the browser gives up on the stream (`readyState` `CLOSED`, as after `429`, `502` or `503`), opens a new one after 5 s, doubling to 60 s until an event arrives |
| `useBudgetReview(month)`, `useBudgetTransactions(month, category)` | refetch when the revision rises above the one the page last refetched for |

- The first event after the page mounts sets the baseline and refetches once, keeping previous data on
  screen and held like any refetch during a bulk selection, so changes saved between the page's first fetch
  and the stream opening are shown.
- "Bulk selection active" means the page's `selected` list is non-empty (`BudgetPage` → `CategoryDetail`).
  While it is active, a newer revision does not refetch, so rows are never removed from under the
  selection. Once the selection is cleared, the page refetches if the revision rose meanwhile. The user's
  own allocation still refetches as today (`useInvalidateMonth`).
- A refetch keeps previous data on screen (no loading state). A dropped stream or a failed background
  refetch shows no error while data is shown, and `EventSource` reconnects by itself.
- Navigation, month change and allocation refetch as today.

import { useMutation, useQueryClient } from '@tanstack/react-query'
import { DeleteDialog } from '@/components/ui/delete-dialog'
import { useToast } from '@/components/ui/toast'
import { ApiError } from '@/lib/api/client'
import { deleteCsvFileConfiguration } from './api'

const DELETE_FAILED_MESSAGE = 'The CSV file configuration could not be deleted. Please try again.'
const DELETE_GONE_MESSAGE = 'This CSV file configuration no longer exists.'

type DeleteCsvFileConfigurationDialogProps = {
  configuration: { id: string; name: string }
  /** Closed with the configuration still there. */
  onClose: () => void
  /** The configuration no longer exists, whether this dialog deleted it or not. */
  onRemoved: () => void
}

export function DeleteCsvFileConfigurationDialog({
  configuration, onClose, onRemoved,
}: DeleteCsvFileConfigurationDialogProps) {
  const queryClient = useQueryClient()
  const toast = useToast()
  // Any account may remember the configuration, so every account's list is stale.
  const refresh = () =>
    queryClient.invalidateQueries({ queryKey: ['accountCsvFileConfigurations'] })
  const deletion = useMutation({
    mutationFn: () => deleteCsvFileConfiguration(configuration.id),
    onSuccess: () => {
      toast.show(`“${configuration.name}” was deleted.`)
      void refresh()
      onRemoved()
    },
    onError: (error) => {
      if (isGone(error)) {
        void refresh()
      }
    },
  })
  const gone = isGone(deletion.error)

  return (
    <DeleteDialog
      busy={deletion.isPending}
      description={`This permanently deletes “${configuration.name}”. Accounts using it will need a new selection. This cannot be undone.`}
      gone={gone}
      message={deletion.isError ? (gone ? DELETE_GONE_MESSAGE : DELETE_FAILED_MESSAGE) : null}
      onClose={gone ? onRemoved : onClose}
      onConfirm={() => deletion.mutate()}
      title="Delete CSV File Configuration"
    />
  )
}

function isGone(error: Error | null): boolean {
  return error instanceof ApiError && error.status === 404
}

import { useMutation, useQueryClient } from '@tanstack/react-query'
import { DeleteDialog } from '@/components/ui/delete-dialog'
import { useToast } from '@/components/ui/toast'
import { ApiError } from '@/lib/api/client'
import { deleteImportSetting } from './api'

const DELETE_FAILED_MESSAGE = 'The import setting could not be deleted. Please try again.'
const DELETE_GONE_MESSAGE = 'This import setting no longer exists.'

type DeleteImportSettingDialogProps = {
  setting: { id: string; name: string }
  /** Closed with the setting still there. */
  onClose: () => void
  /** The setting no longer exists, whether this dialog deleted it or not. */
  onRemoved: () => void
}

export function DeleteImportSettingDialog({
  setting, onClose, onRemoved,
}: DeleteImportSettingDialogProps) {
  const queryClient = useQueryClient()
  const toast = useToast()
  // Any account may remember the setting, so every account's settings are stale.
  const refresh = () => queryClient.invalidateQueries({ queryKey: ['accountImportSettings'] })
  const deletion = useMutation({
    mutationFn: () => deleteImportSetting(setting.id),
    onSuccess: () => {
      toast.show(`“${setting.name}” was deleted.`)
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
      description={`This permanently deletes “${setting.name}”. Accounts using it will need a new selection. This cannot be undone.`}
      gone={gone}
      message={deletion.isError ? (gone ? DELETE_GONE_MESSAGE : DELETE_FAILED_MESSAGE) : null}
      onClose={gone ? onRemoved : onClose}
      onConfirm={() => deletion.mutate()}
      title="Delete Import Setting"
    />
  )
}

function isGone(error: Error | null): boolean {
  return error instanceof ApiError && error.status === 404
}

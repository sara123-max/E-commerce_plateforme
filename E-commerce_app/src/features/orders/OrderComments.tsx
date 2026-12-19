import { useState, type FormEvent } from 'react'
import { Loader2 } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { FormAlert } from '@/components/shared/FormAlert'
import { cn } from '@/lib/utils'
import { formatDateTime } from './order-labels'
import { useAddOrderComment, useOrderComments } from './orders-api'

const TEXT_MAX = 1000

/** Internal comments of the team on an order (US-023): dated, signed, never shown to the customer. */
export function OrderComments({
  number,
  canComment,
}: {
  number: number
  canComment: boolean
}) {
  const comments = useOrderComments(number)
  const add = useAddOrderComment(number)
  const [text, setText] = useState('')
  const [error, setError] = useState<string | null>(null)

  async function submit(event: FormEvent) {
    event.preventDefault()
    const value = text.trim()
    if (!value) {
      setError('Écrivez un commentaire.')
      return
    }
    setError(null)
    try {
      await add.mutateAsync(value)
      setText('')
    } catch (caught) {
      setError(caught instanceof Error ? caught.message : 'Envoi impossible.')
    }
  }

  return (
    <div className="space-y-4">
      {comments.isPending ? (
        <p
          role="status"
          className="text-muted-foreground flex items-center gap-2 text-sm"
        >
          <Loader2 className="size-4 animate-spin" aria-hidden />
          Chargement…
        </p>
      ) : comments.isError ? (
        <FormAlert>{comments.error.message}</FormAlert>
      ) : comments.data.length === 0 ? (
        <p className="text-muted-foreground text-sm">
          Aucun commentaire. Notez ici ce que l'équipe doit savoir (appel au
          client, demande spéciale…).
        </p>
      ) : (
        <ul className="space-y-3">
          {comments.data.map((comment) => (
            <li
              key={comment.id}
              className={cn(
                'rounded-xl p-3 text-sm',
                comment.isMine ? 'bg-primary/5' : 'bg-[#F5F6FA]'
              )}
            >
              <p className="text-muted-foreground mb-1 text-xs">
                <span className="text-foreground font-semibold">
                  {comment.isMine ? 'Vous' : comment.authorName}
                </span>
                {' · '}
                {formatDateTime(comment.createdAt)}
              </p>
              <p className="whitespace-pre-line">{comment.text}</p>
            </li>
          ))}
        </ul>
      )}

      {canComment ? (
        <form onSubmit={submit} className="space-y-2" noValidate>
          <label htmlFor={`comment-${number}`} className="sr-only">
            Nouveau commentaire
          </label>
          <textarea
            id={`comment-${number}`}
            value={text}
            maxLength={TEXT_MAX}
            onChange={(event) => setText(event.target.value)}
            placeholder="Ajouter un commentaire pour l'équipe…"
            aria-invalid={error ? true : undefined}
            className="border-input placeholder:text-muted-foreground focus-visible:border-ring focus-visible:ring-ring/50 min-h-20 w-full rounded-lg border bg-transparent px-2.5 py-2 text-sm outline-none focus-visible:ring-3"
          />
          {error ? (
            <p role="alert" className="text-destructive text-sm">
              {error}
            </p>
          ) : null}
          <div className="flex items-center justify-between gap-2">
            <p className="text-muted-foreground text-xs">
              Jamais visible par le client.
            </p>
            <Button
              type="submit"
              disabled={add.isPending}
              aria-busy={add.isPending || undefined}
            >
              {add.isPending ? (
                <Loader2 className="animate-spin" aria-hidden />
              ) : null}
              Ajouter
            </Button>
          </div>
        </form>
      ) : null}
    </div>
  )
}

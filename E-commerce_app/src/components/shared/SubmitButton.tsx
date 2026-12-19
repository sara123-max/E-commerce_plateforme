import type { ComponentProps } from 'react'
import { Loader2 } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { cn } from '@/lib/utils'

type SubmitButtonProps = ComponentProps<typeof Button> & {
  loading?: boolean
  /** Text while loading, e.g. "Connexion…". */
  loadingText?: string
}

/** Full-width submit button that is disabled and shows a spinner while the request runs. */
export function SubmitButton({
  loading = false,
  loadingText,
  children,
  className,
  disabled,
  ...props
}: SubmitButtonProps) {
  return (
    <Button
      type="submit"
      disabled={disabled || loading}
      aria-busy={loading || undefined}
      className={cn('h-10 w-full text-sm font-semibold', className)}
      {...props}
    >
      {loading ? (
        <>
          <Loader2 className="animate-spin" aria-hidden />
          {loadingText ?? children}
        </>
      ) : (
        children
      )}
    </Button>
  )
}

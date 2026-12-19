import { useId, useState, type ComponentProps, type ReactNode } from 'react'
import { Eye, EyeOff } from 'lucide-react'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { cn } from '@/lib/utils'

type PasswordFieldProps = Omit<ComponentProps<typeof Input>, 'id' | 'type'> & {
  label: string
  error?: string
  hint?: string
  /** Shown at the right of the label, e.g. a "Mot de passe oublié ?" link. */
  labelAction?: ReactNode
}

/**
 * Password input with a show/hide button. Works with React Hook Form like TextField:
 * <PasswordField label="Mot de passe" {...register('password')} error={errors.password?.message} />
 */
export function PasswordField({
  label,
  error,
  hint,
  labelAction,
  className,
  ...inputProps
}: PasswordFieldProps) {
  const id = useId()
  const descriptionId = `${id}-description`
  const description = error ?? hint
  const [visible, setVisible] = useState(false)

  return (
    <div className="space-y-2">
      <div className="flex items-center justify-between gap-2">
        <Label htmlFor={id}>{label}</Label>
        {labelAction}
      </div>
      <div className="relative">
        <Input
          id={id}
          type={visible ? 'text' : 'password'}
          aria-invalid={error ? true : undefined}
          aria-describedby={description ? descriptionId : undefined}
          className={cn('pr-10', className)}
          {...inputProps}
        />
        <button
          type="button"
          onClick={() => setVisible((v) => !v)}
          aria-label={
            visible ? 'Masquer le mot de passe' : 'Afficher le mot de passe'
          }
          aria-pressed={visible}
          className="text-muted-foreground hover:text-foreground focus-visible:ring-ring/50 absolute inset-y-0 right-0 flex w-10 items-center justify-center rounded-r-lg outline-none focus-visible:ring-3"
        >
          {visible ? (
            <EyeOff className="size-4" aria-hidden />
          ) : (
            <Eye className="size-4" aria-hidden />
          )}
        </button>
      </div>
      {error ? (
        <p id={descriptionId} role="alert" className="text-destructive text-sm">
          {error}
        </p>
      ) : hint ? (
        <p id={descriptionId} className="text-muted-foreground text-sm">
          {hint}
        </p>
      ) : null}
    </div>
  )
}

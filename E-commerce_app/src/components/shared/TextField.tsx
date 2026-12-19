import { useId, type ComponentProps } from 'react'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'

type TextFieldProps = Omit<ComponentProps<typeof Input>, 'id'> & {
  label: string
  /** Validation message (e.g. from React Hook Form + Zod). */
  error?: string
  /** Help text shown under the field when there is no error. */
  hint?: string
}

/**
 * Accessible labelled input. Works directly with React Hook Form:
 * <TextField label="E-mail" {...register('email')} error={errors.email?.message} />
 */
export function TextField({
  label,
  error,
  hint,
  ...inputProps
}: TextFieldProps) {
  const id = useId()
  const descriptionId = `${id}-description`
  const description = error ?? hint

  return (
    <div className="space-y-2">
      <Label htmlFor={id}>{label}</Label>
      <Input
        id={id}
        aria-invalid={error ? true : undefined}
        aria-describedby={description ? descriptionId : undefined}
        {...inputProps}
      />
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

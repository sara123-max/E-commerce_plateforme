import { cn } from '@/lib/utils'

/** Figma step bar of the sign-up (3 segments). The step is also written in the eyebrow text. */
export function StepProgress({
  step,
  total = 3,
}: {
  step: number
  total?: number
}) {
  return (
    <div className="flex gap-2" aria-hidden>
      {Array.from({ length: total }, (_, i) => (
        <span
          key={i}
          className={cn(
            'h-1.5 flex-1 rounded-full transition-colors',
            i < step ? 'bg-primary' : 'bg-muted'
          )}
        />
      ))}
    </div>
  )
}

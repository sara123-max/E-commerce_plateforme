import { useEffect, useRef } from 'react'
import { Check } from 'lucide-react'
import { StatusPill } from '@/components/shared/StatusPill'
import { GOVERNORATES, GOVERNORATE_REGIONS } from '@/lib/governorates'
import { cn } from '@/lib/utils'

/**
 * Where a delivery method delivers: one box per region (Grand Tunis, Sahel, Sfax, others). Ticking the region
 * selects all its governorates; each governorate can also be chosen on its own.
 */
export function ZonePicker({
  value,
  onChange,
  error,
  disabled,
}: {
  value: string[]
  onChange: (next: string[]) => void
  error?: string
  disabled?: boolean
}) {
  const selected = new Set(value)
  const set = (governorates: readonly string[], on: boolean) => {
    const next = new Set(selected)
    governorates.forEach((g) => (on ? next.add(g) : next.delete(g)))
    onChange(GOVERNORATES.filter((g) => next.has(g)))
  }
  const allSelected = selected.size === GOVERNORATES.length

  return (
    <fieldset
      disabled={disabled}
      aria-describedby={error ? 'zones-error' : undefined}
      className="min-w-0 space-y-3"
    >
      <legend className="sr-only">Gouvernorats desservis</legend>
      <div className="flex flex-wrap items-center justify-between gap-2 text-sm">
        <p className="text-muted-foreground">
          {selected.size} gouvernorat{selected.size > 1 ? 's' : ''} sur{' '}
          {GOVERNORATES.length}
        </p>
        <button
          type="button"
          className="text-primary font-medium hover:underline"
          onClick={() => set(GOVERNORATES, !allSelected)}
        >
          {allSelected ? 'Tout désélectionner' : 'Toute la Tunisie'}
        </button>
      </div>

      <div className="divide-y rounded-xl border">
        {GOVERNORATE_REGIONS.map((region) => {
          const count = region.governorates.filter((g) =>
            selected.has(g)
          ).length
          const state =
            count === 0
              ? 'none'
              : count === region.governorates.length
                ? 'all'
                : 'some'
          return (
            <div key={region.id} className="space-y-3 p-4">
              <div className="flex items-start justify-between gap-3">
                <label className="flex min-w-0 cursor-pointer items-start gap-3">
                  <RegionCheckbox
                    state={state}
                    onChange={(on) => set(region.governorates, on)}
                  />
                  <span className="min-w-0">
                    <span className="block font-semibold">{region.name}</span>
                    {region.governorates.length > 1 &&
                    region.governorates.length <= 4 ? (
                      <span className="text-muted-foreground block text-xs">
                        {region.governorates.join(' · ')}
                      </span>
                    ) : null}
                  </span>
                </label>
                <StatusPill
                  tone={state === 'none' ? 'neutral' : 'success'}
                  className="shrink-0"
                >
                  {state === 'all'
                    ? 'Sélectionné'
                    : state === 'some'
                      ? `${count} sur ${region.governorates.length}`
                      : 'Non sélectionné'}
                </StatusPill>
              </div>
              {region.governorates.length > 1 ? (
                <div className="flex flex-wrap gap-2 pl-7">
                  {region.governorates.map((g) => {
                    const on = selected.has(g)
                    return (
                      <label
                        key={g}
                        className={cn(
                          'focus-within:ring-ring/50 inline-flex cursor-pointer items-center gap-1.5 rounded-full border px-3 py-1 text-xs font-medium transition-colors focus-within:ring-3',
                          on
                            ? 'border-primary bg-primary/10 text-primary'
                            : 'text-muted-foreground hover:bg-muted'
                        )}
                      >
                        <input
                          type="checkbox"
                          className="sr-only"
                          checked={on}
                          onChange={(e) => set([g], e.target.checked)}
                        />
                        {on ? <Check className="size-3" aria-hidden /> : null}
                        {g}
                      </label>
                    )
                  })}
                </div>
              ) : null}
            </div>
          )
        })}
      </div>
      {error ? (
        <p id="zones-error" role="alert" className="text-destructive text-sm">
          {error}
        </p>
      ) : null}
    </fieldset>
  )
}

/** The region's box: ticked, empty, or "partly" (some of its governorates). */
function RegionCheckbox({
  state,
  onChange,
}: {
  state: 'all' | 'some' | 'none'
  onChange: (on: boolean) => void
}) {
  const ref = useRef<HTMLInputElement>(null)
  useEffect(() => {
    if (ref.current) ref.current.indeterminate = state === 'some'
  }, [state])
  return (
    <input
      ref={ref}
      type="checkbox"
      className="accent-primary mt-0.5 size-4 shrink-0"
      checked={state === 'all'}
      aria-checked={state === 'some' ? 'mixed' : state === 'all'}
      onChange={() => onChange(state !== 'all')}
    />
  )
}

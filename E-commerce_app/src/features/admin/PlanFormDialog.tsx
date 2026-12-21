import { useState } from 'react'
import { Loader2 } from 'lucide-react'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog'
import { TextField } from '@/components/shared/TextField'
import { ApiError } from '@/lib/api-client'
import { amountToText, parseAmount } from '@/lib/money'
import { useAdminMutations, type AdminPlan, type PlanInput } from './admin-api'

type Errors = Partial<
  Record<
    | 'name'
    | 'monthlyPrice'
    | 'yearlyPrice'
    | 'maxProducts'
    | 'maxUsers'
    | 'sortOrder',
    string
  >
>

/** Reads a limit: empty = unlimited (null), else a whole number ≥ 1; NaN when invalid. */
function parseLimit(text: string): number | null {
  const cleaned = text.trim()
  if (!cleaned) return null
  return /^\d+$/.test(cleaned) && Number(cleaned) >= 1
    ? Number(cleaned)
    : Number.NaN
}

/**
 * Create or change a plan (D42). Changing a plan never changes the subscriptions already requested or paid: each one
 * keeps a copy of the name, price and limits.
 */
export function PlanFormDialog({
  plan,
  onClose,
}: {
  /** undefined: closed; null: new plan. */
  plan: AdminPlan | null | undefined
  onClose: () => void
}) {
  return (
    <Dialog
      open={plan !== undefined}
      onOpenChange={(open) => !open && onClose()}
    >
      <DialogContent className="sm:max-w-lg">
        {plan !== undefined ? (
          <PlanForm
            key={plan?.plan.id ?? 'new'}
            plan={plan}
            onClose={onClose}
          />
        ) : null}
      </DialogContent>
    </Dialog>
  )
}

function PlanForm({
  plan,
  onClose,
}: {
  plan: AdminPlan | null
  onClose: () => void
}) {
  const { createPlan, updatePlan } = useAdminMutations()
  const current = plan?.plan
  const [name, setName] = useState(current?.name ?? '')
  const [monthly, setMonthly] = useState(amountToText(current?.monthlyPrice))
  const [yearly, setYearly] = useState(amountToText(current?.yearlyPrice))
  const [maxProducts, setMaxProducts] = useState(
    current?.maxProducts?.toString() ?? ''
  )
  const [maxUsers, setMaxUsers] = useState(current?.maxUsers?.toString() ?? '')
  const [sortOrder, setSortOrder] = useState(String(current?.sortOrder ?? 1))
  const [isActive, setIsActive] = useState(current?.isActive ?? true)
  const [errors, setErrors] = useState<Errors>({})
  const pending = createPlan.isPending || updatePlan.isPending

  async function submit(event: React.FormEvent) {
    event.preventDefault()
    const monthlyPrice = parseAmount(monthly)
    const yearlyPrice = parseAmount(yearly)
    const products = parseLimit(maxProducts)
    const users = parseLimit(maxUsers)
    const order = Number(sortOrder)
    const found: Errors = {}
    if (name.trim().length < 2)
      found.name = 'Le nom doit faire au moins 2 caractères.'
    if (
      monthlyPrice === null ||
      Number.isNaN(monthlyPrice) ||
      monthlyPrice <= 0
    )
      found.monthlyPrice = 'Indiquez un prix positif (3 décimales au plus).'
    if (yearlyPrice === null || Number.isNaN(yearlyPrice) || yearlyPrice <= 0)
      found.yearlyPrice = 'Indiquez un prix positif (3 décimales au plus).'
    if (Number.isNaN(products))
      found.maxProducts = 'Un nombre entier, au moins 1 (vide = illimité).'
    if (Number.isNaN(users))
      found.maxUsers = 'Un nombre entier, au moins 1 (vide = illimité).'
    if (!Number.isInteger(order)) found.sortOrder = 'Un nombre entier.'
    setErrors(found)
    if (Object.keys(found).length > 0) return

    const input: PlanInput = {
      name: name.trim(),
      monthlyPrice: monthlyPrice!,
      yearlyPrice: yearlyPrice!,
      maxProducts: products,
      maxUsers: users,
      sortOrder: order,
      isActive,
    }
    try {
      if (current) {
        await updatePlan.mutateAsync({ id: current.id, input })
        toast.success(`Formule ${input.name} modifiée.`)
      } else {
        await createPlan.mutateAsync(input)
        toast.success(`Formule ${input.name} créée.`)
      }
      onClose()
    } catch (caught) {
      if (
        caught instanceof ApiError &&
        Object.keys(caught.fieldErrors).length > 0
      ) {
        const fromServer: Errors = {}
        for (const [field, messages] of Object.entries(caught.fieldErrors)) {
          fromServer[field as keyof Errors] = messages[0]
        }
        setErrors(fromServer)
      } else {
        toast.error(
          caught instanceof Error
            ? caught.message
            : 'Enregistrement impossible.'
        )
      }
    }
  }

  return (
    <form onSubmit={submit} className="space-y-4" noValidate>
      <DialogHeader>
        <DialogTitle>
          {current ? `Modifier ${current.name}` : 'Nouvelle formule'}
        </DialogTitle>
        <DialogDescription>
          Les abonnements déjà demandés ou payés gardent leurs conditions.
        </DialogDescription>
      </DialogHeader>
      <TextField
        label="Nom"
        value={name}
        onChange={(e) => setName(e.target.value)}
        error={errors.name}
      />
      <div className="grid gap-4 sm:grid-cols-2">
        <TextField
          label="Prix mensuel (DT)"
          inputMode="decimal"
          value={monthly}
          onChange={(e) => setMonthly(e.target.value)}
          error={errors.monthlyPrice}
        />
        <TextField
          label="Prix annuel (DT)"
          inputMode="decimal"
          value={yearly}
          onChange={(e) => setYearly(e.target.value)}
          error={errors.yearlyPrice}
        />
        <TextField
          label="Produits maximum"
          inputMode="numeric"
          value={maxProducts}
          onChange={(e) => setMaxProducts(e.target.value)}
          error={errors.maxProducts}
          hint="Vide = illimité"
        />
        <TextField
          label="Utilisateurs maximum"
          inputMode="numeric"
          value={maxUsers}
          onChange={(e) => setMaxUsers(e.target.value)}
          error={errors.maxUsers}
          hint="Vide = illimité"
        />
        <TextField
          label="Ordre d'affichage"
          inputMode="numeric"
          value={sortOrder}
          onChange={(e) => setSortOrder(e.target.value)}
          error={errors.sortOrder}
        />
      </div>
      <label className="flex items-center gap-2 text-sm">
        <input
          type="checkbox"
          checked={isActive}
          onChange={(e) => setIsActive(e.target.checked)}
          className="size-4"
        />
        Proposée aux boutiques
      </label>
      <DialogFooter>
        <Button type="button" variant="outline" size="lg" onClick={onClose}>
          Annuler
        </Button>
        <Button
          type="submit"
          size="lg"
          disabled={pending}
          aria-busy={pending || undefined}
        >
          {pending ? <Loader2 className="animate-spin" aria-hidden /> : null}
          Enregistrer
        </Button>
      </DialogFooter>
    </form>
  )
}

import { Button } from '@/components/ui/button'
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog'
import { formatPrice } from '@/lib/money'
import type { CouponPreview } from '../orders/orders-api'

/**
 * Shown when the customer typed a valid promo code but clicked "Confirmer la commande" without "Appliquer":
 * apply it and order, order without it, or close to go back to the page (nothing is placed).
 */
export function TypedCouponDialog({
  coupon,
  discount,
  total,
  onApply,
  onIgnore,
  onClose,
}: {
  /** The checked code; null = closed. */
  coupon: CouponPreview | null
  /** Discount and total to pay with the code (delivery fee recomputed after the discount). */
  discount: number
  total: number
  onApply: () => void
  onIgnore: () => void
  onClose: () => void
}) {
  return (
    <Dialog open={coupon !== null} onOpenChange={(open) => !open && onClose()}>
      <DialogContent className="rounded-2xl sm:max-w-md">
        <DialogHeader>
          <DialogTitle>Appliquer le code {coupon?.code} ?</DialogTitle>
          <DialogDescription>
            Vous avez saisi ce code promo sans cliquer sur « Appliquer ».
          </DialogDescription>
        </DialogHeader>
        <dl className="space-y-2 rounded-xl bg-black/5 p-4 text-sm">
          <div className="flex justify-between">
            <dt className="text-black/60">Réduction</dt>
            <dd className="font-medium text-[#047857]">
              −{formatPrice(discount)}
            </dd>
          </div>
          <div className="flex justify-between font-semibold">
            <dt>Nouveau total</dt>
            <dd>{formatPrice(total)}</dd>
          </div>
        </dl>
        <DialogFooter className="gap-2 sm:flex-col">
          <Button
            type="button"
            onClick={onApply}
            className="h-11 w-full rounded-full bg-black text-white hover:bg-black/80"
          >
            Appliquer et commander · {formatPrice(total)}
          </Button>
          <Button
            type="button"
            variant="outline"
            onClick={onIgnore}
            className="h-11 w-full rounded-full"
          >
            Commander sans le code
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}

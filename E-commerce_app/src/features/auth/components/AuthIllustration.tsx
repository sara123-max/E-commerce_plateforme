import shopperUrl from '@/assets/auth/shopper.png'
import cartUrl from '@/assets/auth/cart.png'
import leafUrl from '@/assets/auth/leaf.png'

/**
 * Figma illustration of the authentication pages (shopper + cart + leaf), cut into three
 * transparent layers so each one moves on its own: the group floats, the cart rocks on its
 * wheels, the shopper sways gently and the leaf waves. Positions are percentages of the
 * original 608×555 drawing, so the layers stay aligned at every size.
 * Animations stop when the user asks the system for reduced motion.
 */
export function AuthIllustration() {
  return (
    <div
      aria-hidden
      className="animate-auth-float pointer-events-none absolute bottom-[6%] left-0 z-10 aspect-[608/555] w-[72%] max-w-[36rem] -translate-x-[8%] select-none motion-reduce:animate-none xl:-translate-x-[26%]"
    >
      <img
        src={cartUrl}
        alt=""
        width={313}
        height={305}
        draggable={false}
        className="animate-auth-cart absolute top-[44.5%] left-[18.09%] w-[51.48%] origin-[45%_95%] motion-reduce:animate-none"
      />
      <img
        src={shopperUrl}
        alt=""
        width={173}
        height={555}
        draggable={false}
        className="animate-auth-shopper absolute top-0 left-[62.34%] w-[28.45%] origin-bottom motion-reduce:animate-none"
      />
      <img
        src={leafUrl}
        alt=""
        width={61}
        height={62}
        draggable={false}
        className="animate-auth-leaf absolute top-[88.29%] left-0 w-[10.03%] origin-[70%_100%] motion-reduce:animate-none"
      />
    </div>
  )
}

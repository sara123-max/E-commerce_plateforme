import { Outlet } from 'react-router'
import { AuthIllustration } from '@/features/auth/components/AuthIllustration'

/**
 * Layout of the authentication pages (Figma): form card on the left, blue panel covering the
 * right half with the shopper and cart floating over it (slightly overlapping its left edge).
 * On small screens only the form is shown.
 */
export function AuthLayout() {
  return (
    <div className="bg-background flex min-h-screen">
      <main className="flex flex-1 items-center justify-center px-4 py-10 sm:px-8">
        <div className="w-full max-w-md">
          <Outlet />
        </div>
      </main>
      <aside className="bg-brand-panel relative hidden w-[45%] rounded-l-[2.5rem] lg:block">
        <AuthIllustration />
      </aside>
    </div>
  )
}

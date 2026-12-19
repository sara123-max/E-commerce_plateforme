import { useState } from 'react'
import { useNavigate } from 'react-router'
import { Popover } from 'radix-ui'
import { Bell, CheckCheck, Loader2, ShoppingBag } from 'lucide-react'
import { formatDateTime } from '@/features/orders/order-labels'
import { cn } from '@/lib/utils'
import {
  useLatestNotifications,
  useNotificationActions,
  useUnreadNotificationCount,
  type AppNotification,
} from './notifications-api'

/**
 * The bell of the dashboard's top bar (D32): number of unread notifications (refreshed every 30 s) and,
 * when opened, the 10 latest. Opening one marks it read and goes to its page.
 */
export function NotificationBell() {
  const [open, setOpen] = useState(false)
  const navigate = useNavigate()
  const unread = useUnreadNotificationCount()
  const latest = useLatestNotifications(open)
  const { markRead, markAllRead } = useNotificationActions()
  const count = unread.data?.count ?? 0

  function openNotification(notification: AppNotification) {
    if (!notification.isRead) markRead.mutate(notification.id)
    setOpen(false)
    if (notification.link) navigate(notification.link)
  }

  return (
    <Popover.Root open={open} onOpenChange={setOpen}>
      <Popover.Trigger
        aria-label={
          count > 0
            ? `Notifications, ${count} non lue${count > 1 ? 's' : ''}`
            : 'Notifications'
        }
        className="text-muted-foreground hover:bg-muted hover:text-foreground focus-visible:ring-ring/50 relative rounded-lg p-2 outline-none focus-visible:ring-3"
      >
        <Bell className="size-5" aria-hidden />
        {count > 0 ? (
          <span
            aria-hidden
            className="absolute top-0.5 right-0.5 flex h-4 min-w-4 items-center justify-center rounded-full bg-[#EF3826] px-1 text-[10px] font-bold text-white tabular-nums"
          >
            {count > 99 ? '99+' : count}
          </span>
        ) : null}
      </Popover.Trigger>
      <Popover.Portal>
        <Popover.Content
          align="end"
          sideOffset={8}
          aria-label="Notifications"
          className="data-[state=open]:animate-in data-[state=closed]:animate-out data-[state=closed]:fade-out-0 data-[state=open]:fade-in-0 z-50 w-[min(24rem,calc(100vw-2rem))] rounded-2xl border bg-white shadow-xl"
        >
          <div className="flex items-center justify-between gap-2 border-b px-4 py-3">
            <p className="font-semibold">Notifications</p>
            {count > 0 ? (
              <button
                type="button"
                onClick={() => markAllRead.mutate()}
                disabled={markAllRead.isPending}
                className="text-primary hover:bg-primary/10 focus-visible:ring-ring/50 inline-flex items-center gap-1 rounded-md px-2 py-1 text-xs font-medium outline-none focus-visible:ring-3 disabled:opacity-50"
              >
                <CheckCheck className="size-4" aria-hidden />
                Tout marquer comme lu
              </button>
            ) : null}
          </div>

          <div className="max-h-[70vh] overflow-y-auto">
            {latest.isPending ? (
              <p
                role="status"
                className="text-muted-foreground flex items-center justify-center gap-2 py-8 text-sm"
              >
                <Loader2 className="size-4 animate-spin" aria-hidden />
                Chargement…
              </p>
            ) : latest.isError ? (
              <p role="alert" className="text-destructive px-4 py-6 text-sm">
                {latest.error.message}
              </p>
            ) : latest.data.items.length === 0 ? (
              <p className="text-muted-foreground px-4 py-8 text-center text-sm">
                Aucune notification.
              </p>
            ) : (
              <ul>
                {latest.data.items.map((notification) => (
                  <li
                    key={notification.id}
                    className="border-b last:border-b-0"
                  >
                    <button
                      type="button"
                      onClick={() => openNotification(notification)}
                      className={cn(
                        'hover:bg-muted/60 focus-visible:bg-muted/60 flex w-full items-start gap-3 px-4 py-3 text-left outline-none',
                        !notification.isRead && 'bg-primary/5'
                      )}
                    >
                      <span className="bg-primary/10 text-primary mt-0.5 flex size-8 shrink-0 items-center justify-center rounded-full">
                        <ShoppingBag className="size-4" aria-hidden />
                      </span>
                      <span className="min-w-0 flex-1 text-sm">
                        <span
                          className={cn(
                            'block',
                            !notification.isRead && 'font-semibold'
                          )}
                        >
                          {notification.title}
                          {notification.isRead ? null : (
                            <span className="sr-only"> (non lue)</span>
                          )}
                        </span>
                        <span className="text-muted-foreground block truncate text-xs">
                          {notification.body}
                        </span>
                        <span className="text-muted-foreground block text-xs">
                          {formatDateTime(notification.createdAt)}
                        </span>
                      </span>
                      {notification.isRead ? null : (
                        <span
                          aria-hidden
                          className="bg-primary mt-2 size-2 shrink-0 rounded-full"
                        />
                      )}
                    </button>
                  </li>
                ))}
              </ul>
            )}
          </div>
        </Popover.Content>
      </Popover.Portal>
    </Popover.Root>
  )
}

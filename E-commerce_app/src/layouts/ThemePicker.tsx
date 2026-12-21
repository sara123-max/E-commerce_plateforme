import { cn } from '@/lib/utils'
import { dashboardThemeLabels, type DashboardTheme } from './dashboard-theme'

/**
 * Top bar switch choosing the dashboard colours (D54): blue with the knob on the right (default), grey with the
 * knob on the left. The switch itself takes the colour of the theme it shows.
 */
export function ThemePicker({
  theme,
  onChange,
}: {
  theme: DashboardTheme
  onChange: (theme: DashboardTheme) => void
}) {
  const blue = theme === 'blue'
  return (
    <button
      type="button"
      role="switch"
      aria-checked={blue}
      aria-label="Thème bleu"
      title={`Thème : ${dashboardThemeLabels[theme]} (cliquer pour passer au ${blue ? 'gris' : 'bleu'})`}
      onClick={() => onChange(blue ? 'grey' : 'blue')}
      className={cn(
        'focus-visible:ring-ring/50 relative inline-flex h-7 w-12 shrink-0 items-center rounded-full transition-colors duration-300 outline-none focus-visible:ring-3',
        blue ? 'bg-[#4F94EF]' : 'bg-[#808080]'
      )}
    >
      <span
        aria-hidden
        className={cn(
          'absolute top-1 left-1 size-5 rounded-full bg-[#F5F5F5] shadow-sm transition-transform duration-300 ease-out',
          blue ? 'translate-x-5' : 'translate-x-0'
        )}
      />
    </button>
  )
}

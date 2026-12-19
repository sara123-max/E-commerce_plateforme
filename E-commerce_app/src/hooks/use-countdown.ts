import { useEffect, useState } from 'react'

/** Whole seconds left until `target` (a timestamp in ms; 0 when reached or null). Ticks every second. */
export function useCountdown(target: number | null) {
  const [now, setNow] = useState(() => Date.now())

  useEffect(() => {
    if (target === null) {
      return
    }
    let timer = 0
    const tick = () => {
      const current = Date.now()
      setNow(current)
      if (current >= target) {
        window.clearInterval(timer)
      }
    }
    const first = window.setTimeout(tick, 0) // new target: refresh "now" at once
    timer = window.setInterval(tick, 1000)
    return () => {
      window.clearTimeout(first)
      window.clearInterval(timer)
    }
  }, [target])

  return target === null ? 0 : Math.max(0, Math.ceil((target - now) / 1000))
}

/** 75 → "1:15". */
export function formatSeconds(seconds: number) {
  const minutes = Math.floor(seconds / 60)
  return `${minutes}:${String(seconds % 60).padStart(2, '0')}`
}

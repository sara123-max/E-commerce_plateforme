import { env } from '@/lib/env'

/**
 * Address of an uploaded file. The API returns "/media/…" (served by the API itself) or an absolute
 * address when a CDN is configured; a relative one is completed with the API's origin.
 */
export function mediaUrl(url: string): string {
  return new URL(url, new URL(env.apiBaseUrl).origin).href
}

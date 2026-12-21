import { env } from '@/lib/env'

/** Names that are never shops (same list as the API's Store.ReservedSubdomains). */
const RESERVED = new Set([
  'www',
  'api',
  'app',
  'admin',
  'superadmin',
  'dashboard',
  'mail',
  'smtp',
  'static',
  'cdn',
  'assets',
  'help',
  'support',
  'status',
  'tunishop',
])

const SUBDOMAIN = /^[a-z0-9](?:[a-z0-9-]*[a-z0-9])?$/

/**
 * The shop of an address, like the API does it (SubdomainParser): "fashion.localhost" → "fashion".
 * Null on the platform itself ("localhost"), for a reserved name ("www.…"), a deeper name
 * ("a.b.localhost") or another domain. The API checks again: this only chooses which app to show.
 */
export function shopSubdomainOf(
  hostname: string,
  rootDomains: readonly string[] = env.rootDomains
): string | null {
  const host = hostname.trim().replace(/\.+$/, '').toLowerCase()

  for (const root of rootDomains) {
    const suffix = `.${root}`
    if (!host.endsWith(suffix)) continue

    const label = host.slice(0, -suffix.length)
    if (label.length === 0 || label.includes('.')) return null
    return SUBDOMAIN.test(label) && label.length <= 63 && !RESERVED.has(label)
      ? label
      : null
  }

  return null
}

/**
 * API address of a shop's storefront: the shop's own address, so the API knows the shop from the
 * request host (never from an id sent by the browser).
 */
export function storefrontApiBaseUrl(
  shop: string,
  config: { apiBaseUrl: string; template?: string } = {
    apiBaseUrl: env.apiBaseUrl,
    template: env.storefrontApiUrlTemplate,
  }
): string {
  if (config.template) {
    return config.template.replace('{shop}', shop)
  }

  const url = new URL(config.apiBaseUrl)
  url.hostname = `${shop}.${url.hostname}`
  return url.href.replace(/\/+$/, '')
}

/**
 * Public address of a shop's storefront, from the platform's own address: the dashboard runs on the root domain
 * ("localhost:5173", "tunishop.com"), the shop on "<subdomain>.<root>" ("fashion.localhost:5173").
 */
export function storefrontUrl(
  subdomain: string,
  location: Pick<Location, 'protocol' | 'host'> = window.location
): string {
  return `${location.protocol}//${subdomain}.${location.host}/`
}

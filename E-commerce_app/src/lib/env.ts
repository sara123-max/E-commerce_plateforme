import { z } from 'zod'

const envSchema = z.object({
  VITE_API_BASE_URL: z.url(),
  VITE_ROOT_DOMAINS: z.string().optional(),
  VITE_STOREFRONT_API_URL: z
    .string()
    .refine((value) => value.includes('{shop}'), {
      message: 'VITE_STOREFRONT_API_URL must contain {shop}',
    })
    .optional(),
})

/** Validates the build-time configuration once, so a missing value fails loudly at startup. */
function readEnv() {
  const parsed = envSchema.safeParse(import.meta.env)

  if (!parsed.success) {
    throw new Error(
      'Configuration invalide : VITE_API_BASE_URL est manquante ou incorrecte (voir .env.example).'
    )
  }

  const rootDomains = (parsed.data.VITE_ROOT_DOMAINS ?? 'localhost')
    .split(',')
    .map((domain) =>
      domain
        .trim()
        .replace(/^\.+|\.+$/g, '')
        .toLowerCase()
    )
    .filter((domain) => domain.length > 0)

  return {
    apiBaseUrl: parsed.data.VITE_API_BASE_URL.replace(/\/+$/, ''),
    rootDomains,
    storefrontApiUrlTemplate: parsed.data.VITE_STOREFRONT_API_URL?.replace(
      /\/+$/,
      ''
    ),
  }
}

export const env = readEnv()

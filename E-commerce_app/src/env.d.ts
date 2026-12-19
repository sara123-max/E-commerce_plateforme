/// <reference types="vite/client" />

interface ImportMetaEnv {
  /** Base URL of the TuniShop API, e.g. http://localhost:5000/api/v1 */
  readonly VITE_API_BASE_URL: string
  /**
   * Root domain(s) of the platform, comma-separated (default "localhost"). An address with ONE more
   * label in front ("fashion.localhost") is a shop's storefront.
   */
  readonly VITE_ROOT_DOMAINS?: string
  /**
   * API address of a storefront, with "{shop}" for the subdomain, e.g. https://{shop}.tunishop.com/api/v1.
   * Default: the shop name in front of VITE_API_BASE_URL's host (http://fashion.localhost:5000/api/v1).
   */
  readonly VITE_STOREFRONT_API_URL?: string
}

interface ImportMeta {
  readonly env: ImportMetaEnv
}

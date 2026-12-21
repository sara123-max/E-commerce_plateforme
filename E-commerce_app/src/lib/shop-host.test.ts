import { describe, expect, it } from 'vitest'
import {
  shopSubdomainOf,
  storefrontApiBaseUrl,
  storefrontUrl,
} from '@/lib/shop-host'

describe('shopSubdomainOf', () => {
  it.each([
    ['fashion.localhost', 'fashion'],
    ['Fashion.LOCALHOST', 'fashion'],
    ['ma-boutique.tunishop.tn', 'ma-boutique'],
  ])('finds the shop of %s', (host, shop) => {
    expect(shopSubdomainOf(host, ['localhost', 'tunishop.tn'])).toBe(shop)
  })

  it.each([
    'localhost',
    'tunishop.tn',
    'www.localhost',
    'admin.localhost',
    'a.b.localhost',
    '-bad.localhost',
    'fashion.example.com',
    '127.0.0.1',
  ])('sees no shop in %s', (host) => {
    expect(shopSubdomainOf(host, ['localhost', 'tunishop.tn'])).toBeNull()
  })
})

describe('storefrontApiBaseUrl', () => {
  it('puts the shop in front of the API host by default', () => {
    expect(
      storefrontApiBaseUrl('fashion', {
        apiBaseUrl: 'http://localhost:5000/api/v1',
      })
    ).toBe('http://fashion.localhost:5000/api/v1')
  })

  it('uses the configured address when there is one', () => {
    expect(
      storefrontApiBaseUrl('fashion', {
        apiBaseUrl: 'https://api.tunishop.tn/api/v1',
        template: 'https://{shop}.tunishop.tn/api/v1',
      })
    ).toBe('https://fashion.tunishop.tn/api/v1')
  })
})

describe('storefrontUrl', () => {
  it("puts the shop in front of the platform's own address", () => {
    expect(
      storefrontUrl('fashion', { protocol: 'http:', host: 'localhost:5173' })
    ).toBe('http://fashion.localhost:5173/')
    expect(
      storefrontUrl('sara', { protocol: 'https:', host: 'tunishop.com' })
    ).toBe('https://sara.tunishop.com/')
  })
})

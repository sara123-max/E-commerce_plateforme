import { describe, expect, it } from 'vitest'
import {
  GOVERNORATES,
  GOVERNORATE_REGIONS,
  describeZones,
} from './governorates'

describe('governorates', () => {
  it('puts every governorate in exactly one region', () => {
    const all = GOVERNORATE_REGIONS.flatMap((r) => r.governorates)
    expect([...all].sort()).toEqual([...GOVERNORATES].sort())
  })

  it('describes a set of governorates in a few words', () => {
    expect(describeZones([...GOVERNORATES])).toBe('Toute la Tunisie')
    expect(describeZones(['Tunis', 'Ariana', 'Ben Arous', 'La Manouba'])).toBe(
      'Grand Tunis'
    )
    expect(
      describeZones(['Tunis', 'Ariana', 'Ben Arous', 'La Manouba', 'Sfax'])
    ).toBe('Grand Tunis, Sfax')
    expect(
      describeZones(['Tunis', 'Ariana', 'Ben Arous', 'La Manouba', 'Nabeul'])
    ).toBe('Grand Tunis + 1')
    expect(describeZones(['Nabeul', 'Bizerte'])).toBe('Nabeul, Bizerte')
    expect(describeZones(['Nabeul', 'Bizerte', 'Gafsa', 'Tozeur'])).toBe(
      '4 gouvernorats'
    )
  })
})

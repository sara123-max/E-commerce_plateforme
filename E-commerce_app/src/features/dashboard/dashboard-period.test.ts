import { describe, expect, it } from 'vitest'
import {
  chartRange,
  formatChange,
  granularityFor,
  percentChange,
  periodLength,
  presetRange,
} from './dashboard-period'

const now = new Date(2026, 11, 19, 15, 30) // 19 Dec 2026, local time

describe('dashboard periods', () => {
  it('computes the preset ranges in local days', () => {
    expect(presetRange('today', now)).toEqual({
      from: '2026-12-19',
      to: '2026-12-19',
    })
    expect(presetRange('7d', now)).toEqual({
      from: '2026-12-13',
      to: '2026-12-19',
    })
    expect(presetRange('30d', now)).toEqual({
      from: '2026-11-20',
      to: '2026-12-19',
    })
    expect(presetRange('month', now)).toEqual({
      from: '2026-12-01',
      to: '2026-12-19',
    })
  })

  it('gives the chart the last 12 weeks from a Monday, or the last 12 months', () => {
    const monday = new Date(2026, 11, 21, 10, 0)
    const sunday = new Date(2026, 11, 27, 10, 0)
    expect(chartRange('Week', monday)).toEqual({
      from: '2026-10-05',
      to: '2026-12-21',
    })
    expect(chartRange('Week', sunday)).toEqual({
      from: '2026-10-05',
      to: '2026-12-27',
    })
    expect(chartRange('Month', monday)).toEqual({
      from: '2026-01-01',
      to: '2026-12-21',
    })
  })

  it('counts days and chooses days, weeks or months for the chart', () => {
    expect(periodLength('2026-12-13', '2026-12-19')).toBe(7)
    expect(granularityFor('2026-12-06', '2026-12-19')).toBe('Day')
    expect(granularityFor('2026-11-20', '2026-12-19')).toBe('Week')
    expect(granularityFor('2026-10-01', '2026-12-31')).toBe('Week')
    expect(granularityFor('2026-01-01', '2026-12-31')).toBe('Month')
  })

  it('formats changes and refuses a change without a base', () => {
    expect(percentChange(150, 100)).toBe(50)
    expect(percentChange(5, 0)).toBeNull()
    expect(formatChange(14.2)).toBe('+14,2 %')
    expect(formatChange(-3)).toBe('−3 %')
  })
})

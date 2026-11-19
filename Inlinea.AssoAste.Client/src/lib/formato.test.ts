import { describe, expect, it } from 'vitest'
import { dataRelativa } from './formato'

const ora = new Date('2026-11-19T10:00:00Z')

describe('dataRelativa', () => {
  it('mesi', () => expect(dataRelativa('2026-09-19T10:00:00Z', ora)).toBe('2 mesi fa'))
  it('ore', () => expect(dataRelativa('2026-11-19T07:00:00Z', ora)).toBe('3 ore fa'))
  it('ieri', () => expect(dataRelativa('2026-11-18T10:00:00Z', ora)).toBe('ieri'))
  it('anni', () => expect(dataRelativa('2024-11-19T10:00:00Z', ora)).toBe('2 anni fa'))
  it('vuoto', () => expect(dataRelativa(null, ora)).toBe('—'))
})

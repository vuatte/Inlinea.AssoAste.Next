import { describe, expect, it } from 'vitest'
import { prossimoOrdinamento, versoOrdinamento } from './ordinamento'

describe('prossimoOrdinamento', () => {
  it('colonna non attiva → crescente', () => expect(prossimoOrdinamento('cliente', undefined, '-creatoIl')).toBe('cliente'))
  it('crescente → decrescente', () => expect(prossimoOrdinamento('cliente', 'cliente', '-creatoIl')).toBe('-cliente'))
  it('decrescente esplicito → predefinito', () => expect(prossimoOrdinamento('cliente', '-cliente', '-creatoIl')).toBeUndefined())
  // colonna del predefinito decrescente: senza sort è già "decrescente", il clic deve portare al crescente (non restare fermo)
  it('predefinito decrescente → crescente', () => expect(prossimoOrdinamento('creatoIl', undefined, '-creatoIl')).toBe('creatoIl'))
  it('crescente della colonna predefinita → predefinito', () => expect(prossimoOrdinamento('creatoIl', 'creatoIl', '-creatoIl')).toBeUndefined())
})

describe('versoOrdinamento', () => {
  it('predefinito', () => expect(versoOrdinamento('creatoIl', undefined, '-creatoIl')).toBe('desc'))
  it('non attiva', () => expect(versoOrdinamento('cliente', undefined, '-creatoIl')).toBeNull())
})

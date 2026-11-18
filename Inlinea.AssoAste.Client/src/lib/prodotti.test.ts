import { describe, expect, it } from 'vitest'
import type { Prodotto, ProdottoInput } from '@/api'
import { validaProdotto, valoreComponenti } from './prodotti'

const base: ProdottoInput = { nome: 'Analisi', tipoPacchetto: null, prezzo: 10, aliquotaIva: 22, attivo: true, componenti: [], richiedeBollo: false, bolloDigitale: false }
const con = (cambi: Partial<ProdottoInput>) => validaProdotto({ ...base, ...cambi })

describe('validaProdotto', () => {
  it('prodotto valido', () => expect(con({})).toBeUndefined())
  it('nome solo spazi', () => expect(con({ nome: '   ' })).toMatch(/nome/))
  it('prezzo vuoto (NaN da input number) o negativo', () => {
    expect(con({ prezzo: Number.NaN })).toMatch(/prezzo/)
    expect(con({ prezzo: -1 })).toMatch(/prezzo/)
  })
  it('prezzo zero è ammesso', () => expect(con({ prezzo: 0 })).toBeUndefined())
  it('IVA fuori da 0..100 o vuota', () => {
    expect(con({ aliquotaIva: 101 })).toMatch(/IVA/)
    expect(con({ aliquotaIva: Number.NaN })).toMatch(/IVA/)
    expect(con({ aliquotaIva: 0 })).toBeUndefined()
  })
  it('bundle: riga senza prodotto', () => expect(con({ componenti: [{ prodottoId: '', quantita: 1 }] })).toMatch(/componente/))
  it('bundle: quantità non intera, zero o vuota', () => {
    for (const quantita of [0, 1.5, Number.NaN]) expect(con({ componenti: [{ prodottoId: 'a', quantita }] })).toMatch(/quantità/)
  })
  it('bundle valido', () => expect(con({ componenti: [{ prodottoId: 'a', quantita: 2 }] })).toBeUndefined())
})

describe('valoreComponenti', () => {
  const p = (id: string, prezzo: number) => ({ ...base, id, prezzo, daCrm: false }) as Prodotto
  const perId = new Map([['a', p('a', 10)], ['b', p('b', 20)]])

  it('somma prezzo × quantità a prezzo pieno (A 10 + 2×B 20 = 50)', () => {
    expect(valoreComponenti([{ prodottoId: 'a', quantita: 1 }, { prodottoId: 'b', quantita: 2 }], perId)).toBe(50)
  })
  it('componente sconosciuto o quantità vuota non producono NaN', () => {
    expect(valoreComponenti([{ prodottoId: 'x', quantita: 1 }, { prodottoId: 'a', quantita: Number.NaN }], perId)).toBe(0)
  })
})

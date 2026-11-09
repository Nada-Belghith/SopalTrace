import { describe, it, expect } from 'vitest'
import { mesuresManquantes } from '../mesuresVerifMachine'

const lignes = [
  { isEtalon: false, groups: [{ periodiciteMachineId: 'DEM', rows: [{ id: 'p1' }] }, { periodiciteMachineId: 'FIN', rows: [{ id: 'p2' }] }] },
  { isEtalon: true, groups: [{ periodiciteMachineId: 'DEM', rows: [{ id: 'p3' }] }] }
]
const rep = (id, pressionEntree, fuiteAffichee) => ({ documentVerifMachineEcheanceId: id, pressionEntree, fuiteAffichee })

describe('mesuresManquantes', () => {
  it('pression et ΔP obligatoires sur les points du moment', () => {
    expect(mesuresManquantes(lignes, {}, ['DEM'], [rep('p1', 2.5, 10)])).toBe(1)
    expect(mesuresManquantes(lignes, {}, ['DEM'], [rep('p1', 2.5, 10), rep('p3', 3, null)])).toBe(1)
    expect(mesuresManquantes(lignes, {}, ['DEM'], [rep('p1', 2.5, 0), rep('p3', 3, 4)])).toBe(0)
  })

  it('machine sans ΔP : seule la pression est exigée ; sans pression : rien', () => {
    expect(mesuresManquantes(lignes, { sansDeltaP: true }, ['DEM'], [rep('p1', 2, null), rep('p3', 2, null)])).toBe(0)
    expect(mesuresManquantes(lignes, { sansPression: true }, null, [])).toBe(0)
  })

  it('tableaux étalon séparés : seules les lignes étalon portent les mesures', () => {
    expect(mesuresManquantes(lignes, { tablesEtalonSeparees: true }, null, [])).toBe(1)
  })
})

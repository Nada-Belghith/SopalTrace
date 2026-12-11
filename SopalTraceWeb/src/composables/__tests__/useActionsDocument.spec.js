import { describe, it, expect, beforeEach } from 'vitest'
import { setActivePinia, createPinia } from 'pinia'
import { DROITS } from '@/constants/droits'
import { useDroitsStore } from '@/stores/droitsStore'
import { useActionsDocument } from '../useActionsDocument'

const avec = (...codes) => { useDroitsStore().codes = codes }
const vm = (statut) => ({ category: 'VM', statut })

describe('useActionsDocument', () => {
  beforeEach(() => setActivePinia(createPinia()))

  it('chaque action a son propre droit', () => {
    avec(DROITS.verifMachine.modifier)
    const { peutModifier, peutArchiver, peutSupprimer } = useActionsDocument()
    expect([peutModifier(vm('ACTIF')), peutArchiver(vm('ACTIF')), peutSupprimer(vm('BROUILLON'))]).toEqual([true, false, false])
  })

  it('un brouillon se modifie avec le droit de créer, pas un document actif', () => {
    avec(DROITS.verifMachine.creer)
    const { peutModifier } = useActionsDocument()
    expect([peutModifier(vm('BROUILLON')), peutModifier(vm('ACTIF'))]).toEqual([true, false])
  })

  it('« FAB » désigne un modèle ou un plan selon l\'écran ; un type sans droit propre suit les plans de contrôle', () => {
    avec(DROITS.modelesFabrication.archiver, DROITS.plansControle.archiver)
    const fab = { category: 'FAB', statut: 'ACTIF' }
    expect(useActionsDocument('MODELE_FAB').peutArchiver(fab)).toBe(true)
    expect(useActionsDocument('PLAN_FAB').peutArchiver(fab)).toBe(false)
    expect(useActionsDocument().peutArchiver({ category: 'PF', statut: 'ACTIF' })).toBe(true)
    expect(useActionsDocument('MODELE_FAB').peutSupprimer(fab)).toBe(false)
  })
})

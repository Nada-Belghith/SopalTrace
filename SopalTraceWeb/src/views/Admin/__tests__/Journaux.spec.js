import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount, RouterLinkStub } from '@vue/test-utils'
import { debutPeriode } from '@/constants/journaux'
import journauxService from '@/services/journauxService'
import { telechargerBlob } from '@/services/rapportsService'
import JournalConnexions from '../JournalConnexions.vue'
import JournalModifications from '../JournalModifications.vue'

vi.mock('@/services/journauxService', () => ({
  default: { getModifications: vi.fn(), getModification: vi.fn(), getObjets: vi.fn(), exporterModifications: vi.fn(), getConnexions: vi.fn(), exporterConnexions: vi.fn() }
}))
vi.mock('@/services/rapportsService', () => ({ telechargerBlob: vi.fn() }))
vi.mock('@/composables/useAppToast', () => ({ useAppToast: () => ({ error: vi.fn(), success: vi.fn() }) }))

const PLAN = { id: 7, date: '2026-12-11T10:00:00', utilisateurId: '55555', utilisateur: 'Jean Dupont', action: 'UPDATE', objet: 'Document', nom: 'PAS71', fonction: 'Plans : Modifier', adresseIp: '10.0.0.1', nombreLignes: 1 }
const LIGNE = { objet: 'Ligne', nom: 'n° 2', action: 'UPDATE', champs: [{ champ: 'Instrument', avant: 'PC1', apres: 'PC2' }, { champ: 'Critique', avant: 'Non', apres: 'Oui' }] }

let wrapper
const ouvrir = async (vue) => {
  wrapper = mount(vue, { global: { stubs: { RouterLink: RouterLinkStub } } })
  await flushPromises()
}
const dernier = (appel) => appel.mock.calls.at(-1)[0]

beforeEach(() => {
  vi.clearAllMocks()
  journauxService.getModifications.mockResolvedValue({ lignes: [PLAN], total: 1, page: 1 })
  journauxService.getModification.mockResolvedValue({ operation: PLAN, lignes: [LIGNE] })
  journauxService.getObjets.mockResolvedValue([{ valeur: 'Document_Entete', libelle: 'Document' }])
  journauxService.getConnexions.mockResolvedValue({ items: [{ date: PLAN.date, matricule: '1', action: 'CONNEXION_ECHEC' }], total: 1, page: 1 })
})
afterEach(() => wrapper.unmount())

describe('journal des modifications', () => {
  it('une opération choisie montre chaque champ, avant et après', async () => {
    await ouvrir(JournalModifications)
    await wrapper.find('[data-test="ligne"]').trigger('click')
    await flushPromises()
    expect(journauxService.getModification).toHaveBeenCalledWith(7)
    expect(wrapper.findAll('.avant').map(a => a.text())).toEqual(['PC1', 'Non'])
    expect(wrapper.findAll('.apres').map(a => a.text())).toEqual(['PC2', 'Oui'])
    expect(wrapper.text().split('Ligne : n° 2')).toHaveLength(2)
  })

  it('7 derniers jours au départ ; un jour choisi remplace la période', async () => {
    await ouvrir(JournalModifications)
    expect(dernier(journauxService.getModifications)).toEqual({ du: debutPeriode('semaine'), page: 1, taillePage: 50 })
    await wrapper.find('[data-test="vue-tout"]').trigger('click')
    expect(dernier(journauxService.getModifications)).toEqual({ page: 1, taillePage: 50 })
    vi.useFakeTimers()
    await wrapper.find('[data-test="filtre-date"]').setValue('2026-12-01')
    vi.runAllTimers()
    vi.useRealTimers()
    expect(dernier(journauxService.getModifications)).toEqual({ du: '2026-12-01', au: '2026-12-01', page: 1, taillePage: 50 })
  })

  it('export : mêmes filtres que la liste', async () => {
    journauxService.exporterModifications.mockResolvedValue('xlsx')
    await ouvrir(JournalModifications)
    await wrapper.find('[data-test="action-exporter"]').trigger('click')
    await flushPromises()
    expect(journauxService.exporterModifications).toHaveBeenCalledWith({ du: debutPeriode('semaine') })
    expect(telechargerBlob).toHaveBeenCalledWith('xlsx', 'Journal des modifications.xlsx')
  })
})

describe('journal des connexions', () => {
  it('filtre par période, personne et événement', async () => {
    await ouvrir(JournalConnexions)
    expect(dernier(journauxService.getConnexions)).toEqual({ from: debutPeriode('semaine'), page: 1, pageSize: 50 })
    await wrapper.find('[data-test="matricule"]').setValue('Dupont')
    await wrapper.find('[data-test="evenement"]').setValue('CONNEXION_ECHEC')
    expect(dernier(journauxService.getConnexions)).toMatchObject({ matricule: 'Dupont', action: 'CONNEXION_ECHEC' })
    expect(wrapper.text()).toContain('Échec de connexion')
  })
})

it('période : aujourd\'hui compris, mois précédent géré', () => {
  expect(debutPeriode('jour', new Date(2026, 11, 3))).toBe('2026-12-03')
  expect(debutPeriode('semaine', new Date(2026, 11, 3))).toBe('2026-11-27')
  expect(debutPeriode('tout')).toBeUndefined()
})

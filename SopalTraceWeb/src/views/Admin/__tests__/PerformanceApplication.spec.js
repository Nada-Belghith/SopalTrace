import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount, RouterLinkStub } from '@vue/test-utils'
import performanceService from '@/services/performanceService'
import PerformanceApplication from '../PerformanceApplication.vue'

vi.mock('@/services/performanceService', () => ({ default: { getTableau: vi.fn() } }))
vi.mock('@/composables/useAppToast', () => ({ useAppToast: () => ({ error: vi.fn(), success: vi.fn() }) }))

const ind = (valeur, etat = 'ok') => ({ valeur, etat })
const ROUTE = { methode: 'GET', route: 'api/admin/users', requetes: 120, erreurs5xx: 3, erreurs4xx: 0, tauxErreur: 2.5, p50Ms: 40, p95Ms: 3200, p99Ms: 4100, maxMs: 4800, moyenneMs: 95 }
const TABLEAU = {
  periode: '1h', debut: '2026-12-14T09:00:00Z', fin: '2026-12-14T10:00:00Z', pasMinutes: 1, demarrage: '2026-12-14T08:00:00Z', version: '1.4.0', serveur: 'SRV1',
  sante: [{ nom: 'sqlserver', statut: 'Healthy', description: null, dureeMs: 12 }, { nom: 'sauvegardes', statut: 'Degraded', description: 'Dernière sauvegarde : 30 h', dureeMs: 4 }],
  indicateurs: {
    requetes: 1200, debitParMinute: 20, tauxErreur: ind(2.5, 'attention'), erreurs5xx: 30, erreurs4xx: 8, p50Ms: ind(40, ''), p95Ms: ind(3200, 'alerte'),
    p99Ms: ind(4100, ''), maxMs: 4800, moyenneMs: 95, apdex: ind(0.91), utilisateursActifs: 7
  },
  serie: [{ debut: '2026-12-14T09:00:00Z', requetes: 10, erreurs5xx: 0, p95Ms: 120, cpuPourcent: 4, memoireMo: 300 }, { debut: '2026-12-14T09:01:00Z', requetes: 12, erreurs5xx: 1, p95Ms: null, cpuPourcent: null, memoireMo: null }],
  plusLentes: [ROUTE], enErreur: [ROUTE], plusDemandees: [ROUTE],
  serveurs: [{ serveur: 'SRV1', minute: '2026-12-14T09:59:00Z', cpuPourcent: ind(12), memoireMo: 310, tasGcMo: 90, threads: 30, fileAttente: ind(0), requetesEnCours: 1 }],
  base: { donneesMo: 2048, journalMo: 120 },
  seuils: { p95AttentionMs: 1000, p95AlerteMs: 3000, cpuAlerte: 90, cpuAttention: 70 }
}

let wrapper
beforeEach(async () => {
  vi.clearAllMocks()
  performanceService.getTableau.mockResolvedValue(TABLEAU)
  wrapper = mount(PerformanceApplication, { global: { stubs: { RouterLink: RouterLinkStub } } })
  await flushPromises()
})
afterEach(() => wrapper.unmount())

describe('écran Performance', () => {
  it('dernière heure au départ ; une autre période recharge tout', async () => {
    expect(performanceService.getTableau).toHaveBeenCalledWith('1h')
    await wrapper.find('[data-test="periode"]').setValue('7j')
    await wrapper.find('[data-test="periode"]').trigger('change')
    expect(performanceService.getTableau).toHaveBeenLastCalledWith('7j')
  })

  it('un indicateur hors seuil porte son état en mots, pas seulement en couleur', () => {
    const p95 = wrapper.find('[data-test="p95"]')
    expect(p95.classes()).toContain('alerte')
    expect(p95.text()).toContain('3,2 s')
    expect(p95.text()).toContain('Alerte')
    expect(wrapper.find('[data-test="taux-erreur"]').text()).toContain('À surveiller')
  })

  it("l'état de l'application est le pire des contrôles de santé", () => {
    const sante = wrapper.find('[data-test="sante"]')
    expect(sante.text()).toContain('Dégradé')
    expect(sante.text()).toContain('sauvegardes')
  })

  it('les classements montrent chaque route avec ses temps de réponse', () => {
    const lentes = wrapper.find('[data-test="lentes"]').text()
    expect(lentes).toContain('api/admin/users')
    expect(lentes).toContain('2,5 % (3)')
    expect(lentes).toContain('4,8 s')
  })

  it('une courbe se lit au clavier, tranche par tranche', async () => {
    const courbe = wrapper.findAll('.courbe .cadre')[2]
    await courbe.trigger('keydown', { key: 'Home' })
    expect(courbe.find('.infobulle').text()).toContain('120 ms')
    await courbe.trigger('keydown', { key: 'ArrowRight' })
    expect(courbe.find('.infobulle').text()).toContain('Aucune mesure')
  })
})

import { describe, it, expect, beforeEach, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { DROITS_DE_DEPART } from '@/__tests__/droitsDeDepart'

const { loginWindows, getMiens } = vi.hoisted(() => ({ loginWindows: vi.fn(), getMiens: vi.fn() }))
vi.mock('@/services/authService', () => ({ authService: { loginWindows } }))
vi.mock('@/services/droitsService', () => ({ default: { getMiens } }))
vi.mock('@/layouts/MainLayout.vue', () => ({ default: {} }))
vi.mock('@/views/Admin/AdminDashboard.vue', () => ({ default: {} }))
vi.mock('@/views/QualityPlans/DevModelHub.vue', () => ({ default: {} }))

/** Application rouverte (F5) sur /dev/hub par un responsable DI en mode Windows ; le serveur répond avec le rôle donné. */
const rouvrir = async (roleServeur) => {
  localStorage.setItem('user', JSON.stringify({ nom: 'X', role: 'RESPONSABLE_DI', matricule: '1', methode: 'WINDOWS' }))
  loginWindows.mockResolvedValue({ nomComplet: 'X', roleApp: roleServeur, matricule: '1', compteWindows: 'SOPAL\\x' })
  getMiens.mockResolvedValue({ droits: DROITS_DE_DEPART[roleServeur] })
  vi.resetModules()
  const { createPinia: creer, setActivePinia: activer } = await import('pinia')
  activer(creer())
  const { default: router } = await import('@/router')
  await router.push('/dev/hub')
  return router.currentRoute.value.name
}

describe('routeur : rôle changé entre deux ouvertures (mode Windows)', () => {
  beforeEach(() => {
    localStorage.clear()
    setActivePinia(createPinia())
  })

  it("nouveau rôle : son espace s'ouvre, même s'il a aussi accès à l'ancienne page", async () => {
    expect(await rouvrir('ADMIN')).toBe('admin-dashboard')
  })

  it('même rôle : la page ouverte est gardée', async () => {
    expect(await rouvrir('RESPONSABLE_DI')).toBe('dev-hub')
  })
})

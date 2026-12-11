import { describe, it, expect, beforeEach, vi } from 'vitest'

const { getMiens } = vi.hoisted(() => ({ getMiens: vi.fn() }))
vi.mock('@/services/droitsService', () => ({ default: { getMiens } }))
vi.mock('@/services/authService', () => ({ authService: {} }))
vi.mock('@/layouts/MainLayout.vue', () => ({ default: {} }))

import { DROITS } from '@/constants/droits'
import { DROITS_DE_DEPART } from '@/__tests__/droitsDeDepart'
// Rôles qui ouvrent chaque page avec les droits de départ.
import ACCES_ATTENDU from './acces-par-ecran.json'

const jeton = () => `e30.${btoa(JSON.stringify({ exp: Date.now() / 1000 + 3600 }))}.s`

/** Application ouverte par un utilisateur du formulaire ; les vues ne sont pas chargées (composants remplacés). */
const ouvrir = async (role, droits) => {
  localStorage.setItem('token', jeton())
  localStorage.setItem('user', JSON.stringify({ nom: 'X', role, matricule: '1', methode: 'FORM' }))
  if (droits instanceof Error) getMiens.mockRejectedValue(droits)
  else getMiens.mockResolvedValue({ role, droits })
  vi.resetModules()
  const { createPinia, setActivePinia } = await import('pinia')
  setActivePinia(createPinia())
  const { default: router } = await import('@/router')
  router.getRoutes().forEach(r => { if (r.components) r.components = { default: { template: '<i />' } } })
  return router
}
const aller = async (router, cible) => {
  await router.push(cible)
  return router.currentRoute.value.name
}

describe('routeur : accès par droit', () => {
  beforeEach(() => {
    localStorage.clear()
    getMiens.mockReset()
  })

  it.each(Object.keys(DROITS_DE_DEPART))('%s : pages attendues avec les droits de départ', async (role) => {
    const router = await ouvrir(role, DROITS_DE_DEPART[role])
    for (const [nom, roles] of Object.entries(ACCES_ATTENDU)) {
      const route = router.getRoutes().find(r => r.name === nom)
      const params = Object.fromEntries([...route.path.matchAll(/:(\w+)/g)].map(m => [m[1], 'x']))
      const obtenu = await aller(router, { name: nom, params, query: { essai: nom } })
      if (roles.includes(role)) expect(obtenu, nom).toBe(nom)
      else expect(obtenu, nom).not.toBe(nom)
    }
  })

  it.each([
    ['ADMIN', 'admin-dashboard'], ['MAGASINIER', 'magasinier-scan-of'], ['SUPERVISEUR_QUALITE', 'superviseur-dashboard'],
    ['OPERATEUR', 'operateur-of-semi-fini'], ['RESPONSABLE_QUALITE', 'qualite-tracabilite-totale'], ['RESPONSABLE_DI', 'dev-hub'],
    ['SERVICE_DI', 'documents-externes-depot']
  ])('%s : même page d\'accueil qu\'avant', async (role, accueil) => {
    expect(await aller(await ouvrir(role, DROITS_DE_DEPART[role]), '/')).toBe(accueil)
  })

  it('sans le droit de modifier, le document s\'ouvre en lecture', async () => {
    const lecteur = await ouvrir('OPERATEUR', [DROITS.modelesFabrication.consulter])
    await lecteur.push('/dev/fab/editer/1?type=FAB&upgrade=true')
    expect(lecteur.currentRoute.value.fullPath).toBe('/dev/fab/editer/1?type=FAB&view=true')

    const redacteur = await ouvrir('OPERATEUR', [DROITS.modelesFabrication.consulter, DROITS.modelesFabrication.modifier])
    await redacteur.push('/dev/fab/editer/1?type=FAB')
    expect(redacteur.currentRoute.value.query.view).toBeUndefined()
  })

  it('page d\'accueil du rôle décochée : la première page autorisée s\'ouvre', async () => {
    expect(await aller(await ouvrir('OPERATEUR', [DROITS.magasin.expedition]), '/')).toBe('magasinier-scan-bl')
  })

  it('aucun droit, ou droits illisibles : page « aucun accès », sans boucle', async () => {
    expect(await aller(await ouvrir('OPERATEUR', []), '/operateur/of-fini')).toBe('accueil')
    expect(await aller(await ouvrir('OPERATEUR', new Error('Serveur injoignable')), '/operateur/of-fini')).toBe('accueil')
  })
})

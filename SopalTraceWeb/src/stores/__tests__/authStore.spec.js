import { describe, it, expect, beforeEach, vi } from 'vitest'
import { setActivePinia, createPinia } from 'pinia'

vi.mock('@/router', () => ({ default: { push: vi.fn() } }))
const { authServiceMock } = vi.hoisted(() => ({ authServiceMock: { loginWindows: vi.fn(), logout: vi.fn(() => Promise.resolve()) } }))
vi.mock('@/services/authService', () => ({ authService: authServiceMock }))

import { useAuthStore } from '../authStore'
import router from '@/router'

const jeton = (expDansSecondes) => {
  const b64 = (o) => btoa(JSON.stringify(o)).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '')
  return `${b64({ alg: 'HS256' })}.${b64({ exp: Math.floor(Date.now() / 1000) + expDansSecondes })}.signature`
}

describe('authStore', () => {
  beforeEach(() => {
    localStorage.clear()
    setActivePinia(createPinia())
  })

  it('isAuthenticated suit l\'expiration du jeton', () => {
    const store = useAuthStore()
    store.token = jeton(3600)
    expect(store.isAuthenticated).toBe(true)
    store.token = jeton(-10)
    expect(store.isAuthenticated).toBe(false)
    store.token = 'illisible'
    expect(store.isAuthenticated).toBe(false)
  })

  describe('connexion Windows', () => {
    const erreur = (status, data = {}) => Object.assign(new Error('http'), { response: { status, data } })

    beforeEach(() => {
      sessionStorage.clear()
      authServiceMock.loginWindows.mockReset()
    })

    const profil = (donnees = {}) => ({ nomComplet: 'Jean Dupont', roleApp: 'OPERATEUR', matricule: '4589', compteWindows: 'SOPAL\\jean.dupont', ...donnees })

    it('réussie : mode windows, sans aucun jeton (même s\'il en restait un)', async () => {
      localStorage.setItem('token', 'ancien')
      authServiceMock.loginWindows.mockResolvedValue(profil())
      const store = useAuthStore()

      expect(await store.loginWindows()).toEqual({ statut: 'connecte' })
      expect(store.user).toEqual({ nom: 'Jean Dupont', role: 'OPERATEUR', matricule: '4589', compteWindows: 'SOPAL\\jean.dupont', methode: 'WINDOWS' })
      expect(store.identifiant).toBe('SOPAL\\jean.dupont')
      expect(store.isAuthenticated).toBe(true)
      expect(store.mode).toBe('windows')
      expect(store.token).toBeNull()
      expect(localStorage.getItem('token')).toBeNull()
    })

    describe('application rouverte en mode windows', () => {
      const rouvrir = () => {
        localStorage.setItem('user', JSON.stringify({ nom: 'Jean Dupont', role: 'OPERATEUR', matricule: '4589', methode: 'WINDOWS' }))
        return useAuthStore()
      }

      it('profil relu une seule fois : le nouveau rôle est pris en compte', async () => {
        authServiceMock.loginWindows.mockResolvedValue(profil({ roleApp: 'MAGASINIER' }))
        const store = rouvrir()

        await store.actualiserProfilWindows()
        await store.actualiserProfilWindows()

        expect(store.userRole).toBe('MAGASINIER')
        expect(authServiceMock.loginWindows).toHaveBeenCalledTimes(1)
      })

      it('accès retiré : retour à la page de connexion', async () => {
        authServiceMock.loginWindows.mockRejectedValue(erreur(403, { code: 'COMPTE_DESACTIVE', message: 'Désactivé.' }))
        const store = rouvrir()

        await store.actualiserProfilWindows()

        expect(store.isAuthenticated).toBe(false)
        expect(localStorage.getItem('user')).toBeNull()
      })

      it('serveur injoignable : le profil connu est gardé', async () => {
        authServiceMock.loginWindows.mockRejectedValue(new Error('réseau'))
        const store = rouvrir()

        await store.actualiserProfilWindows()

        expect(store.isAuthenticated).toBe(true)
      })

      it('mode formulaire : aucun appel Windows', async () => {
        const store = useAuthStore()
        store.setSession({ token: jeton(3600), nomComplet: 'X', roleApp: 'OPERATEUR' }, '1', 'FORM')

        await store.actualiserProfilWindows()

        expect(store.mode).toBe('form')
        expect(authServiceMock.loginWindows).not.toHaveBeenCalled()
      })
    })

    it('aucun ticket Kerberos (401) : plus de tentative automatique sur ce poste, sans message', async () => {
      authServiceMock.loginWindows.mockRejectedValue(erreur(401))
      const store = useAuthStore()

      expect(await store.loginWindows()).toEqual({ statut: 'indisponible' })
      expect(store.error).toBeNull()
      expect(store.peutTenterWindowsAuto()).toBe(false)
    })

    it('compte non associé (403) : message affiché, nouvel essai automatique à la prochaine visite', async () => {
      authServiceMock.loginWindows.mockRejectedValue(erreur(403, { code: 'COMPTE_WINDOWS_NON_ASSOCIE', message: 'Non associé.' }))
      const store = useAuthStore()

      expect(await store.loginWindows()).toEqual({ statut: 'refuse', code: 'COMPTE_WINDOWS_NON_ASSOCIE' })
      expect(store.error).toBe('Non associé.')
      expect(store.peutTenterWindowsAuto()).toBe(true)
    })

    it('refus lié au poste (NTLM) : formulaire direct pendant 24 h, puis nouvel essai', async () => {
      authServiceMock.loginWindows.mockRejectedValue(erreur(403, { code: 'NTLM_REFUSE', message: 'Kerberos exigé.' }))
      const store = useAuthStore()

      await store.loginWindows()
      expect(store.peutTenterWindowsAuto()).toBe(false)

      localStorage.setItem('sopaltrace.windows.indisponible', String(Date.now() - 25 * 60 * 60 * 1000))
      expect(store.peutTenterWindowsAuto()).toBe(true)
    })

    it('désactivée sur le serveur (404) : bouton masqué', async () => {
      authServiceMock.loginWindows.mockRejectedValue(erreur(404))
      const store = useAuthStore()

      expect(await store.loginWindows()).toEqual({ statut: 'desactive' })
      expect(store.windowsDisponible).toBe(false)
    })

    it('utilisateur Windows : la déconnexion laisse la session Windows rouvrir son espace, une fois la déconnexion envoyée', async () => {
      authServiceMock.loginWindows.mockResolvedValue(profil())
      const store = useAuthStore()
      await store.loginWindows()
      const etapes = []
      authServiceMock.logout.mockImplementationOnce(() => new Promise(r => setTimeout(() => { etapes.push('session fermée'); r() }, 5)))
      router.push.mockImplementationOnce(() => etapes.push('page de connexion'))

      await store.logout()

      expect(etapes).toEqual(['session fermée', 'page de connexion'])
      expect(store.user).toBeNull()
      expect(store.peutTenterWindowsAuto()).toBe(true)
    })

    it.each([
      ['administrateur Windows', 'ADMIN', 'WINDOWS'],
      ['session par formulaire', 'OPERATEUR', 'FORM']
    ])('%s : la déconnexion affiche le formulaire', async (_, role, methode) => {
      const store = useAuthStore()
      expect(store.peutTenterWindowsAuto()).toBe(true)
      store.setSession({ token: methode === 'FORM' ? jeton(3600) : undefined, nomComplet: 'X', roleApp: role }, '1', methode)

      await store.logout()

      expect(store.peutTenterWindowsAuto()).toBe(false)
      expect(store.apresDeconnexionVolontaire()).toBe(true)
    })
  })
})

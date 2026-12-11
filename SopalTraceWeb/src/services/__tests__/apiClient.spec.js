import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest'
import apiClient from '../apiClient'

/** Remplace l'accès réseau : la requête reçoit directement la réponse voulue. */
const repondre = (status, data) => {
  apiClient.defaults.adapter = (config) => {
    const reponse = { status, data, headers: {}, config, statusText: '' }
    if (status >= 200 && status < 300) return Promise.resolve(reponse)
    const erreur = new Error(`HTTP ${status}`)
    erreur.config = config
    erreur.response = reponse
    erreur.isAxiosError = true
    return Promise.reject(erreur)
  }
}

const echec = async () => {
  try {
    await apiClient.get('/test')
  } catch (e) {
    return e
  }
  throw new Error('la requête aurait dû échouer')
}

describe('apiClient : messages d\'erreur montrés à l\'utilisateur', () => {
  beforeEach(() => localStorage.clear())

  it('400 de validation : le détail par règle est affiché', async () => {
    repondre(400, { message: 'Validation échouée', details: ['Le nom est obligatoire.', 'Le code est trop long.'] })
    const e = await echec()
    expect(e.status).toBe(400)
    expect(e.message).toBe('Le nom est obligatoire. Le code est trop long.')
    expect(e.response.data.message).toBe(e.message)
  })

  it('409 : le message métier du serveur est conservé', async () => {
    repondre(409, { message: 'Le lot L-001 est déjà scanné pour cet OF.' })
    expect((await echec()).message).toBe('Le lot L-001 est déjà scanné pour cet OF.')
  })

  it('403 : message de droits insuffisants', async () => {
    repondre(403, {})
    expect((await echec()).message).toContain('droits')
  })

  it('429 : invitation à patienter', async () => {
    repondre(429, '')
    expect((await echec()).message).toContain('Trop de requêtes')
  })

  it("503 : le message du serveur explique l'indisponibilité (conversion PDF arrêtée)", async () => {
    repondre(503, { message: 'Le service de conversion PDF ne répond pas : la génération reprendra automatiquement.' })
    expect((await echec()).message).toContain('conversion PDF')
  })

  it('téléchargement de fichier en erreur : le message JSON contenu dans le Blob est relu', async () => {
    repondre(400, new Blob([JSON.stringify({ message: 'Seul un document actif peut être généré à nouveau.' })], { type: 'application/json' }))
    expect((await echec()).message).toBe('Seul un document actif peut être généré à nouveau.')
  })

  it('500 : message générique avec l\'identifiant de trace, sans détail technique', async () => {
    repondre(500, { traceId: 'abc123', message: 'NullReferenceException at ...' })
    const e = await echec()
    expect(e.message).toContain('abc123')
    expect(e.message).not.toContain('NullReference')
  })
})

describe('apiClient : mode de connexion', () => {
  const envoyees = []
  /** Répond à chaque requête avec le statut suivant de la liste (200 ensuite). */
  const reponses = (...statuts) => {
    envoyees.length = 0
    apiClient.defaults.adapter = (config) => {
      envoyees.push(config)
      const [status, data] = [statuts.shift() ?? 200].flat()
      const reponse = { status, data: data ?? {}, headers: {}, config, statusText: '' }
      return status < 300 ? Promise.resolve(reponse) : Promise.reject(Object.assign(new Error('HTTP'), { config, response: reponse }))
    }
  }
  const enTete = (nom) => envoyees[0].headers.get(nom)
  const connecter = (methode, token) => {
    localStorage.setItem('user', JSON.stringify({ methode }))
    if (token) localStorage.setItem('token', token)
  }

  beforeEach(() => {
    localStorage.clear()
    delete apiClient.defaults.headers.common.Authorization
    vi.stubGlobal('location', { pathname: '/operateur', search: '?of=1', href: '' })
  })
  afterEach(() => vi.unstubAllGlobals())

  it('formulaire : jeton JWT, sans X-Auth-Mode', async () => {
    connecter('FORM', 'jwt')
    reponses()
    await apiClient.get('/test')
    expect(enTete('Authorization')).toBe('Bearer jwt')
    expect(enTete('X-Auth-Mode')).toBeFalsy()
  })

  it("windows : X-Auth-Mode et identité du navigateur, jamais de jeton (même resté d'une session précédente)", async () => {
    connecter('WINDOWS', 'vieux')
    apiClient.defaults.headers.common.Authorization = 'Bearer vieux'
    reponses()
    await apiClient.get('/test')
    expect(enTete('X-Auth-Mode')).toBe('windows')
    expect(enTete('Authorization')).toBeFalsy()
    expect(envoyees[0].withCredentials).toBe(true)
  })

  it('windows, 401 : aucun renouvellement de jeton, retour à la page de connexion', async () => {
    connecter('WINDOWS')
    reponses(401)
    await expect(apiClient.get('/test')).rejects.toMatchObject({ status: 401 })
    expect(envoyees).toHaveLength(1)
    expect(localStorage.getItem('user')).toBeNull()
    expect(window.location.href).toBe('/login?retour=%2Foperateur%3Fof%3D1')
  })

  it('windows, 403 : session quittée si le compte est désactivé, pas pour un simple manque de droits', async () => {
    connecter('WINDOWS')
    reponses(403, [403, { code: 'COMPTE_DESACTIVE' }])
    await expect(apiClient.get('/test')).rejects.toMatchObject({ status: 403 })
    expect(localStorage.getItem('user')).not.toBeNull()
    await expect(apiClient.get('/test')).rejects.toMatchObject({ status: 403 })
    expect(localStorage.getItem('user')).toBeNull()
  })
})

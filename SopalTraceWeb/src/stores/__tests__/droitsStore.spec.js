import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'

vi.mock('@/router', () => ({ default: { push: vi.fn() } }))
vi.mock('@/services/authService', () => ({ authService: {} }))
vi.mock('@/services/droitsService', () => ({ default: { getMiens: vi.fn() } }))

import droitsService from '@/services/droitsService'
import { useAuthStore } from '../authStore'
import { useDroitsStore } from '../droitsStore'

const reponse = (...droits) => droitsService.getMiens.mockResolvedValueOnce({ droits })

describe('droitsStore', () => {
  let droits, auth
  beforeEach(() => {
    vi.useFakeTimers()
    vi.resetAllMocks()
    localStorage.clear()
    setActivePinia(createPinia())
    auth = useAuthStore()
    auth.user = { matricule: '1', role: 'OPERATEUR' }
    droits = useDroitsStore()
  })
  afterEach(() => vi.useRealTimers())

  it('peut : un seul des droits demandés suffit', async () => {
    reponse('A')
    await droits.assurer()
    expect(droits.peut('B', 'A')).toBe(true)
    expect(droits.peut('B')).toBe(false)
  })

  it('lus une fois, puis relus au bout d\'une minute', async () => {
    reponse('A')
    await droits.assurer()
    await droits.assurer()
    expect(droitsService.getMiens).toHaveBeenCalledTimes(1)

    vi.advanceTimersByTime(61_000)
    reponse('B')
    await droits.assurer()
    await vi.advanceTimersByTimeAsync(0)
    expect(droits.codes).toEqual(['B'])
  })

  it('autre utilisateur ou autre rôle : anciens droits jamais réutilisés, même si la lecture échoue', async () => {
    reponse('A')
    await droits.assurer()
    auth.user = { matricule: '1', role: 'MAGASINIER' }
    droitsService.getMiens.mockRejectedValueOnce(new Error('Serveur injoignable'))
    await droits.assurer()
    expect(droits.codes).toEqual([])
    expect(droits.erreur).toBe('Serveur injoignable')
  })

  it('coupure passagère : les droits connus restent', async () => {
    reponse('A')
    await droits.assurer()
    droitsService.getMiens.mockRejectedValueOnce(new Error('x'))
    await droits.charger()
    expect(droits.codes).toEqual(['A'])
  })
})

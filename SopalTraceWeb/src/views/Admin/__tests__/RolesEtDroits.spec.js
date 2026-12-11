import { describe, it, expect, vi, beforeEach } from 'vitest'
import { mount, flushPromises } from '@vue/test-utils'
import { setActivePinia, createPinia } from 'pinia'
import PrimeVue from 'primevue/config'
import ToastService from 'primevue/toastservice'

vi.mock('@/router', () => ({ default: { push: vi.fn() } }))
vi.mock('@/services/authService', () => ({ authService: {} }))
vi.mock('@/composables/useConfirmation', () => ({ confirmer: vi.fn() }))
vi.mock('@/services/droitsService', () => ({ default: { getRoles: vi.fn(), creer: vi.fn(), enregistrer: vi.fn(), supprimer: vi.fn(), getMiens: vi.fn() } }))

import { confirmer } from '@/composables/useConfirmation'
import droitsService from '@/services/droitsService'
import { DROITS } from '@/constants/droits'
import { useAuthStore } from '@/stores/authStore'
import { useDroitsStore } from '@/stores/droitsStore'
import RolesEtDroits from '../RolesEtDroits.vue'

const ADMIN = { code: 'ADMIN', label: 'Administrateur', users: 1, rights: ['ROLES_DROITS.MODIFIER'], lockedRights: ['ROLES_DROITS.MODIFIER'], builtIn: true }
const OPERATEUR = { code: 'OPERATEUR', label: 'Opérateur', users: 3, rights: ['EXECUTION.OPERER'], lockedRights: [], builtIn: true }
const CHEF = { code: 'CHEF', label: 'Chef d\'équipe', users: 0, rights: ['EXECUTION.FORCER'], lockedRights: [], builtIn: false }
const MODULES = [
  { code: 'ROLES_DROITS', label: 'Administration', rights: [{ code: 'ROLES_DROITS.MODIFIER', label: 'Gérer les droits' }] },
  { code: 'EXECUTION', label: 'Exécution des OF', rights: [{ code: 'EXECUTION.OPERER', label: 'Exécuter' }, { code: 'EXECUTION.FORCER', label: 'Forcer' }] },
  {
    code: 'PLANS', label: 'Plans', rights: [
      { code: 'PLANS.CONSULTER', label: 'Consulter' },
      { code: 'PLANS.CREER', label: 'Créer', requires: 'PLANS.CONSULTER' },
      { code: 'PLANS.MODIFIER', label: 'Modifier', requires: 'PLANS.CONSULTER' }
    ]
  }
]
const TOUS = MODULES.flatMap(m => m.rights.map(d => d.code))

let wrapper
const caseDe = (code) => wrapper.find(`input[data-test="${code}"]`)
const enregistrer = () => wrapper.find('[data-test="action-principale"]')
const action = (cle) => wrapper.find(`[data-test="action-${cle}"]`)
const ouvrir = async (nom) => {
  await wrapper.findAll('[data-test="ligne"]').find(l => l.text().includes(nom)).trigger('click')
  await flushPromises()
}

describe('Profils et droits', () => {
  beforeEach(async () => {
    vi.clearAllMocks()
    setActivePinia(createPinia())
    useAuthStore().user = { matricule: '1', role: 'ADMIN' }
    useDroitsStore().codes = Object.values(DROITS.rolesDroits)
    droitsService.getRoles.mockResolvedValue({ modules: MODULES, roles: [ADMIN, CHEF, OPERATEUR] })
    droitsService.getMiens.mockResolvedValue({ droits: [] })
    wrapper = mount(RolesEtDroits, { global: { plugins: [PrimeVue, ToastService], stubs: { RouterLink: true } } })
    await flushPromises()
  })

  it('affiche les droits du rôle choisi, rangés par module', async () => {
    await ouvrir('Opérateur')
    expect(wrapper.text()).toContain('Exécution des OF')
    expect(caseDe('EXECUTION.OPERER').element.checked).toBe(true)
    expect(caseDe('EXECUTION.FORCER').element.checked).toBe(false)
    expect(enregistrer().element.disabled).toBe(true)
  })

  it('enregistre les cases cochées avec l\'état affiché au départ', async () => {
    await ouvrir('Opérateur')
    droitsService.enregistrer.mockResolvedValue({ ...OPERATEUR, rights: ['EXECUTION.FORCER'] })
    await caseDe('EXECUTION.OPERER').setValue(false)
    await caseDe('EXECUTION.FORCER').setValue(true)
    await enregistrer().trigger('click')
    await flushPromises()

    expect(droitsService.enregistrer).toHaveBeenCalledWith('OPERATEUR', { label: 'Opérateur', rights: ['EXECUTION.FORCER'], displayedRights: ['EXECUTION.OPERER'] })
    expect(enregistrer().element.disabled).toBe(true)
    expect(droitsService.getMiens).not.toHaveBeenCalled()
  })

  it('son propre rôle : ses droits sont relus, le menu suit', async () => {
    await ouvrir('Administrateur')
    droitsService.enregistrer.mockResolvedValue({ ...ADMIN, rights: [...ADMIN.rights, 'EXECUTION.FORCER'] })
    await caseDe('EXECUTION.FORCER').setValue(true)
    await enregistrer().trigger('click')
    await flushPromises()
    expect(droitsService.getMiens).toHaveBeenCalled()
  })

  it('administrateur : la gestion des droits ne se décoche pas', async () => {
    await ouvrir('Administrateur')
    expect(caseDe('ROLES_DROITS.MODIFIER').element.disabled).toBe(true)
  })

  it('droit verrouillé : ni coché ni décoché par « Tout »', async () => {
    droitsService.getRoles.mockResolvedValue({ modules: MODULES, roles: [{ ...CHEF, lockedRights: ['ROLES_DROITS.MODIFIER'] }] })
    await action('actualiser').trigger('click')
    await flushPromises()
    await ouvrir('Chef')
    await caseDe('tout').setValue(true)
    expect(caseDe('PLANS.CREER').element.checked).toBe(true)
    expect(caseDe('ROLES_DROITS.MODIFIER').element.checked).toBe(false)
    expect(wrapper.text()).toContain('Vous n\'avez pas ce droit')
  })

  it('profil protégé : consultation seule', async () => {
    droitsService.getRoles.mockResolvedValue({ modules: MODULES, roles: [{ ...CHEF, protected: true }] })
    await action('actualiser').trigger('click')
    await flushPromises()
    await ouvrir('Chef')
    expect(wrapper.find('[data-test="protege"]').exists()).toBe(true)
    expect(caseDe('EXECUTION.FORCER').element.disabled).toBe(true)
    expect(enregistrer().exists()).toBe(false)
    expect(action('supprimer').element.disabled).toBe(true)
  })

  it('changer de rôle sans enregistrer demande confirmation', async () => {
    confirmer.mockResolvedValue({ confirme: false })
    await ouvrir('Opérateur')
    await caseDe('EXECUTION.FORCER').setValue(true)
    await ouvrir('Administrateur')
    expect(confirmer).toHaveBeenCalled()
    expect(caseDe('EXECUTION.FORCER').element.checked).toBe(true)
  })

  it('« Tout » coche et décoche les droits d\'un module', async () => {
    await ouvrir('Opérateur')
    const tout = caseDe('tout-EXECUTION')
    expect(tout.element.indeterminate).toBe(true)
    await tout.setValue(true)
    expect(caseDe('EXECUTION.FORCER').element.checked).toBe(true)
    expect(tout.element.indeterminate).toBe(false)
    await tout.setValue(false)
    expect(caseDe('EXECUTION.OPERER').element.checked).toBe(false)
    expect(caseDe('PLANS.CREER').element.checked).toBe(false)
  })

  it('« Tout » de tous les modules : tout coché, puis tout décoché sauf les droits verrouillés', async () => {
    await ouvrir('Administrateur')
    droitsService.getMiens.mockResolvedValue({ droits: ['ROLES_DROITS.CONSULTER', 'ROLES_DROITS.MODIFIER'] })
    droitsService.enregistrer.mockImplementation(async (code, { rights }) => ({ ...ADMIN, rights }))
    await caseDe('tout').setValue(true)
    await enregistrer().trigger('click')
    await flushPromises()
    expect([...droitsService.enregistrer.mock.calls[0][1].rights].sort()).toEqual([...TOUS].sort())

    await caseDe('tout').setValue(false)
    await enregistrer().trigger('click')
    await flushPromises()
    expect(droitsService.enregistrer.mock.calls[1][1].rights).toEqual(['ROLES_DROITS.MODIFIER'])
  })

  it('une action coche sa consultation ; décocher la consultation retire les actions', async () => {
    await ouvrir('Opérateur')
    await caseDe('PLANS.CREER').setValue(true)
    expect(caseDe('PLANS.CONSULTER').element.checked).toBe(true)
    expect(caseDe('PLANS.MODIFIER').element.checked).toBe(false)
    await caseDe('PLANS.CONSULTER').setValue(false)
    expect(caseDe('PLANS.CREER').element.checked).toBe(false)
  })

  it('consultation seule : cases grisées, pas d\'enregistrement', async () => {
    useDroitsStore().codes = ['ROLES_DROITS.CONSULTER']
    await ouvrir('Opérateur')
    for (const code of ['tout', 'tout-PLANS', 'PLANS.CREER']) expect(caseDe(code).element.disabled).toBe(true)
    expect(enregistrer().exists()).toBe(false)
  })

  it('nouveau rôle : un nom et des droits', async () => {
    await action('nouveau').trigger('click')
    await flushPromises()
    await caseDe('EXECUTION.OPERER').setValue(true)
    expect(enregistrer().element.disabled).toBe(true) // nom obligatoire

    await caseDe('nom').setValue(' Contrôleur ')
    droitsService.creer.mockResolvedValue({ ...CHEF, code: 'CONTROLEUR', label: 'Contrôleur', rights: ['EXECUTION.OPERER'] })
    await enregistrer().trigger('click')
    await flushPromises()

    expect(droitsService.creer).toHaveBeenCalledWith({ label: 'Contrôleur', rights: ['EXECUTION.OPERER'], displayedRights: [] })
    expect(wrapper.find('h1').text()).toContain('Contrôleur')
    expect(droitsService.getRoles).toHaveBeenCalledTimes(2)
  })

  it('renommer un rôle', async () => {
    await ouvrir('Chef')
    droitsService.enregistrer.mockResolvedValue({ ...CHEF, label: 'Chef d\'atelier' })
    await caseDe('nom').setValue('Chef d\'atelier')
    await enregistrer().trigger('click')
    await flushPromises()
    expect(droitsService.enregistrer.mock.calls[0][1]).toMatchObject({ label: 'Chef d\'atelier', rights: CHEF.rights })
  })

  it('supprimer : seulement un rôle créé à l\'écran, après confirmation', async () => {
    confirmer.mockResolvedValue({ confirme: true })
    await ouvrir('Opérateur')
    expect(action('supprimer').element.disabled).toBe(true)

    await ouvrir('Chef')
    await action('supprimer').trigger('click')
    await flushPromises()
    expect(droitsService.supprimer).toHaveBeenCalledWith('CHEF')
    expect(wrapper.find('form').exists()).toBe(false)
  })

  it('créer et supprimer ont leur propre droit', async () => {
    useDroitsStore().codes = [DROITS.rolesDroits.consulter, DROITS.rolesDroits.modifier]
    await flushPromises()
    expect(action('nouveau').exists()).toBe(false)
    expect(action('supprimer').exists()).toBe(false)
  })

  it('refus du serveur : la saisie est gardée', async () => {
    await ouvrir('Opérateur')
    droitsService.enregistrer.mockRejectedValue({ message: 'modifiés entre-temps' })
    await caseDe('EXECUTION.FORCER').setValue(true)
    await enregistrer().trigger('click')
    await flushPromises()
    expect(caseDe('EXECUTION.FORCER').element.checked).toBe(true)
    expect(enregistrer().element.disabled).toBe(false)
  })
})

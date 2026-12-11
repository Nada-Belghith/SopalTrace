import { describe, it, expect, vi, beforeEach } from 'vitest'
import { mount, flushPromises } from '@vue/test-utils'
import { setActivePinia, createPinia } from 'pinia'
import PrimeVue from 'primevue/config'
import ToastService from 'primevue/toastservice'

vi.mock('@/router', () => ({ default: { push: vi.fn() } }))
vi.mock('@/services/authService', () => ({ authService: {} }))
vi.mock('@/composables/useConfirmation', () => ({ confirmer: vi.fn().mockResolvedValue({ confirme: true, valeur: null }) }))
vi.mock('@/services/adminService', () => ({
  default: {
    getRoles: vi.fn(),
    getDashboard: vi.fn(),
    searchUsers: vi.fn(),
    approve: vi.fn(),
    reject: vi.fn(),
    resendInvitation: vi.fn(),
    changeRole: vi.fn(),
    createAccount: vi.fn(),
    setDisabled: vi.fn(),
    unlock: vi.fn(),
    revokeSessions: vi.fn(),
    setPreassignedRole: vi.fn(),
    deletePreassignedRole: vi.fn(),
    getConnectionLog: vi.fn()
  }
}))

import { confirmer } from '@/composables/useConfirmation'
import adminService from '@/services/adminService'
import { DROITS } from '@/constants/droits'
import { useAuthStore } from '@/stores/authStore'
import { useDroitsStore } from '@/stores/droitsStore'
import GestionHabilitations from '../GestionHabilitations.vue'

const compte = (matricule, nom, status, extra = {}) => ({
  matricule, fullName: nom, email: `${matricule}@sopal.tn`, role: 'OPERATEUR', roleLabel: 'Opérateur',
  jobTitle: null, status, createdAt: '2026-10-01T08:00:00', lastLoginAt: null, lockoutEndsAt: null, activeSessions: 0,
  invitationExpiresAt: null, reviewedBy: null, reviewedAt: null, reviewComment: null,
  windowsAccount: null, authMethod: 'FORM', hasPassword: true, erpActive: true, ...extra
})
const SANS_ROLE = { role: null, roleLabel: null }

const monter = async () => {
  const wrapper = mount(GestionHabilitations, { global: { plugins: [PrimeVue, ToastService], stubs: { RouterLink: true } } })
  await flushPromises()
  return wrapper
}
const ligne = (wrapper, matricule) => wrapper.findAll('[data-test="ligne"]').find(l => l.text().includes(matricule))
const ouvrir = async (wrapper, matricule) => {
  await ligne(wrapper, matricule).trigger('click')
  await flushPromises()
}
const el = (wrapper, nom) => wrapper.find(`[data-test="${nom}"]`)
const enregistrer = async (wrapper) => {
  await wrapper.find('[data-test="action-principale"]').trigger('click')
  await flushPromises()
}

describe('Utilisateurs (GestionHabilitations)', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    setActivePinia(createPinia())
    useAuthStore().user = { matricule: '66666', role: 'ADMIN' }
    useDroitsStore().codes = Object.values(DROITS.utilisateurs)
    confirmer.mockResolvedValue({ confirme: true, valeur: null })
    adminService.getRoles.mockResolvedValue([
      { code: 'ADMIN', label: 'Administrateur' }, { code: 'OPERATEUR', label: 'Opérateur' }, { code: 'MAGASINIER', label: 'Magasinier' }
    ])
    adminService.getDashboard.mockResolvedValue({ pendingApprovalAccounts: 1 })
    adminService.searchUsers.mockResolvedValue({
      items: [
        compte('77777', 'Nouvel Employé', 'PENDING_APPROVAL', { ...SANS_ROLE, jobTitle: 'Technicien' }),
        compte('11111', 'Employé Sans Accès', 'NO_ACCOUNT', { ...SANS_ROLE, hasPassword: false }),
        compte('11112', 'Employé Sans Email', 'NO_ACCOUNT', { ...SANS_ROLE, email: null, hasPassword: false }),
        compte('55555', 'Opérateur Test', 'ACTIVE', { activeSessions: 2 }),
        compte('44444', 'Compte Domaine', 'ACTIVE', { windowsAccount: 'c.domaine', authMethod: 'WINDOWS', hasPassword: false }),
        compte('22222', 'Qualité Test', 'LOCKED'),
        compte('66666', 'Admin Doc', 'ACTIVE', { role: 'ADMIN', roleLabel: 'Administrateur', windowsAccount: 'admin.doc', authMethod: 'WINDOWS_AND_FORM' })
      ],
      total: 7, page: 1, pageSize: 50
    })
    adminService.getConnectionLog.mockResolvedValue({ items: [{ date: '2026-12-01T08:00:00', action: 'CONNEXION_WINDOWS', details: 'Succès' }] })
  })

  it('liste : matricule, nom, rôle, utilisateur du domaine et méthode de connexion de chacun', async () => {
    const wrapper = await monter()
    expect(ligne(wrapper, '44444').text()).not.toContain('c.domaine')
    expect(el(wrapper, 'vue-demandes').text()).toContain('1')
    await el(wrapper, 'etendre-liste').trigger('click')

    expect(ligne(wrapper, '44444').text()).toMatch(/Compte Domaine.*Opérateur.*c\.domaine.*Session Windows.*Actif/)
    expect(ligne(wrapper, '55555').text()).toMatch(/Opérateur Test.*—.*Formulaire/)
    expect(ligne(wrapper, '66666').text()).toMatch(/Administrateur.*Windows et formulaire/)
    expect(ligne(wrapper, '11111').text()).toMatch(/—.*Sans accès/)
  })

  it('fiche : toutes les informations et le journal sont visibles', async () => {
    const wrapper = await monter()
    await ouvrir(wrapper, '44444')

    const texte = el(wrapper, 'fiche').text()
    for (const t of ['Général', 'Connexion', 'Droits', 'Suivi', 'Journal', 'Connexion Windows']) expect(texte).toContain(t)
    expect(el(wrapper, 'compte-windows').text()).toContain('c.domaine')
    expect(el(wrapper, 'action-principale').attributes('disabled')).toBeDefined()
  })

  it('la méthode de connexion vient du compte Windows de l\'annuaire et du rôle choisi', async () => {
    const wrapper = await monter()
    await ouvrir(wrapper, '55555')
    expect(el(wrapper, 'methode').text()).toContain('Formulaire')

    await ouvrir(wrapper, '44444')
    expect(el(wrapper, 'methode').text()).toContain('Session Windows')
    await el(wrapper, 'role').setValue('ADMIN')
    expect(el(wrapper, 'methode').text()).toContain('Windows et formulaire')
  })

  it('ni compte Windows ni e-mail dans l\'ERP : l\'accès ne peut pas être donné', async () => {
    const wrapper = await monter()
    await ouvrir(wrapper, '11112')
    await el(wrapper, 'role').setValue('MAGASINIER')
    expect(el(wrapper, 'methode').text()).toContain('Impossible')
    expect(el(wrapper, 'action-principale').attributes('disabled')).toBeDefined()
  })

  it('donner accès à un employé sans compte : il suffit du rôle', async () => {
    adminService.createAccount.mockResolvedValue({ account: compte('11111', 'Employé Sans Accès', 'ACTIVE'), emailSent: false })
    const wrapper = await monter()
    await ouvrir(wrapper, '11111')
    expect(el(wrapper, 'action-principale').attributes('disabled')).toBeDefined()

    await el(wrapper, 'role').setValue('MAGASINIER')
    await enregistrer(wrapper)

    expect(adminService.createAccount).toHaveBeenCalledWith('11111', 'MAGASINIER')
    expect(adminService.searchUsers).toHaveBeenCalledTimes(2)
  })

  it('associer un autre rôle n\'envoie que le rôle', async () => {
    adminService.changeRole.mockResolvedValue(compte('55555', 'Opérateur Test', 'ACTIVE', { role: 'MAGASINIER' }))
    const wrapper = await monter()
    await ouvrir(wrapper, '55555')

    await el(wrapper, 'role').setValue('MAGASINIER')
    await enregistrer(wrapper)

    expect(adminService.changeRole).toHaveBeenCalledWith('55555', 'MAGASINIER')
  })

  it('l\'administrateur ne peut pas modifier son propre rôle ni se désactiver', async () => {
    const wrapper = await monter()
    await ouvrir(wrapper, '66666')

    expect(el(wrapper, 'role').attributes('disabled')).toBeDefined()
    expect(el(wrapper, 'action-desactiver').attributes('disabled')).toBeDefined()
  })

  it('approuver une demande exige un rôle', async () => {
    adminService.approve.mockResolvedValue({ account: compte('77777', 'Nouvel Employé', 'INVITED'), emailSent: true })
    const wrapper = await monter()
    await ouvrir(wrapper, '77777')
    expect(el(wrapper, 'action-principale').text()).toContain('Approuver')
    expect(el(wrapper, 'action-enregistrer').exists()).toBe(false) // pas de doublon dans la barre d'icônes
    expect(el(wrapper, 'action-principale').attributes('disabled')).toBeDefined()

    await el(wrapper, 'role').setValue('MAGASINIER')
    await enregistrer(wrapper)

    expect(adminService.approve).toHaveBeenCalledWith('77777', 'MAGASINIER', null)
  })

  it('refuser une demande transmet le motif', async () => {
    adminService.reject.mockResolvedValue(compte('77777', 'Nouvel Employé', 'REJECTED', SANS_ROLE))
    confirmer.mockResolvedValue({ confirme: true, valeur: 'Prestataire externe sans besoin' })
    const wrapper = await monter()
    await ouvrir(wrapper, '77777')

    await el(wrapper, 'action-refuser').trigger('click')
    await flushPromises()

    expect(confirmer.mock.calls[0][0].saisie.obligatoire).toBe(true)
    expect(adminService.reject).toHaveBeenCalledWith('77777', 'Prestataire externe sans besoin')
  })

  it('déverrouiller un compte appelle l\'API puis recharge la liste', async () => {
    adminService.unlock.mockResolvedValue(compte('22222', 'Qualité Test', 'ACTIVE'))
    const wrapper = await monter()
    await ouvrir(wrapper, '22222')

    await el(wrapper, 'action-deverrouiller').trigger('click')
    await flushPromises()

    expect(adminService.unlock).toHaveBeenCalledWith('22222')
    expect(adminService.searchUsers).toHaveBeenCalledTimes(2)
  })

  it('chaque action demande son droit', async () => {
    useDroitsStore().codes = [DROITS.utilisateurs.consulter, DROITS.utilisateurs.modifier]
    const wrapper = await monter()
    await ouvrir(wrapper, '55555')
    expect(el(wrapper, 'role').attributes('disabled')).toBeUndefined()
    expect(el(wrapper, 'action-desactiver').exists()).toBe(false)
    expect(el(wrapper, 'action-deverrouiller').exists()).toBe(true)

    // Donner un premier accès, c'est créer.
    await ouvrir(wrapper, '11111')
    expect(el(wrapper, 'role').attributes('disabled')).toBeDefined()
    expect(el(wrapper, 'action-principale').exists()).toBe(false)
  })

  it('changer de ligne avec une saisie en cours demande confirmation', async () => {
    confirmer.mockResolvedValue({ confirme: false })
    const wrapper = await monter()
    await ouvrir(wrapper, '55555')
    await el(wrapper, 'role').setValue('MAGASINIER')

    await ouvrir(wrapper, '44444')

    expect(confirmer).toHaveBeenCalled()
    expect(el(wrapper, 'fiche').text()).toContain('55555')
  })

  it('filtrer par méthode de connexion', async () => {
    const wrapper = await monter()
    await el(wrapper, 'etendre-liste').trigger('click')
    await el(wrapper, 'filtre-authMethod').setValue('WINDOWS')
    await flushPromises()
    expect(adminService.searchUsers).toHaveBeenLastCalledWith(expect.objectContaining({ authMethod: 'WINDOWS', page: 1 }))
  })

  it('filtrer par nom, sous l\'en-tête de la colonne', async () => {
    vi.useFakeTimers()
    try {
      const wrapper = mount(GestionHabilitations, { global: { plugins: [PrimeVue, ToastService], stubs: { RouterLink: true } } })
      await el(wrapper, 'filtre-fullName').setValue('test')
      await vi.advanceTimersByTimeAsync(300)
      expect(adminService.searchUsers).toHaveBeenLastCalledWith(expect.objectContaining({ name: 'test', page: 1 }))
    } finally {
      vi.useRealTimers()
    }
  })

  it('liste prédéfinie : remplace les filtres en place', async () => {
    const wrapper = await monter()
    await el(wrapper, 'filtre-matricule').setValue('777')
    await el(wrapper, 'vue-demandes').trigger('click')
    await flushPromises()
    expect(adminService.searchUsers).toHaveBeenLastCalledWith(expect.objectContaining({ status: 'PENDING_APPROVAL', matricule: '' }))
    expect(el(wrapper, 'vue-demandes').classes()).toContain('active')
  })

  it('flèches : parcourent les fiches', async () => {
    const wrapper = await monter()
    await el(wrapper, 'nav-premier').trigger('click')
    await flushPromises()
    expect(wrapper.find('h1').text()).toContain('77777')
    expect(el(wrapper, 'nav-precedent').attributes('disabled')).toBeDefined()

    await el(wrapper, 'nav-suivant').trigger('click')
    await flushPromises()
    expect(wrapper.find('h1').text()).toContain('11111')

    await el(wrapper, 'nav-dernier').trigger('click')
    await flushPromises()
    expect(wrapper.find('h1').text()).toContain('66666')
    expect(el(wrapper, 'nav-suivant').attributes('disabled')).toBeDefined()
  })

  it('pré-attribuer un rôle à un employé avant son inscription', async () => {
    adminService.setPreassignedRole.mockResolvedValue({ matricule: '11111', role: 'MAGASINIER', roleLabel: 'Magasinier' })
    const wrapper = await monter()
    await ouvrir(wrapper, '11111')
    expect(el(wrapper, 'action-preattribuer').attributes('disabled')).toBeDefined()

    await el(wrapper, 'role').setValue('MAGASINIER')
    await el(wrapper, 'action-preattribuer').trigger('click')
    await flushPromises()

    expect(adminService.setPreassignedRole).toHaveBeenCalledWith('11111', 'MAGASINIER')
    expect(adminService.createAccount).not.toHaveBeenCalled()
    expect(el(wrapper, 'action-retirer-preattribution').attributes('disabled')).toBeUndefined()
  })
})

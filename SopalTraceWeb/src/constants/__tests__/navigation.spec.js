import { describe, it, expect, vi } from 'vitest'
import { setActivePinia, createPinia } from 'pinia'

vi.mock('@/services/authService', () => ({ authService: {} }))
setActivePinia(createPinia())

import router from '@/router'
import { CODES_EN_BASE, DROITS_DE_DEPART } from '@/__tests__/droitsDeDepart'
import { DROITS } from '../droits'
import { entreeActive, menuPour } from '../navigation'
// Menu attendu de chaque rôle avec les droits de départ.
import MENU_ATTENDU from './menu-par-role.json'

const peut = (codes) => (...droits) => droits.some(d => codes.includes(d))
const menu = (role, codes = DROITS_DE_DEPART[role]) => menuPour(peut(codes), role)
const visible = (e) => JSON.parse(JSON.stringify({ libelle: e.libelle, icone: e.icone, to: e.to, entrees: e.entrees?.map(visible) }))

describe('droits', () => {
  it('mêmes codes dans le front et dans la base', () => {
    expect(Object.values(DROITS).flatMap(m => Object.values(m)).sort()).toEqual([...CODES_EN_BASE].sort())
  })
})

describe('menu', () => {
  it.each(Object.keys(MENU_ATTENDU))('%s : menu attendu avec les droits de départ', (role) => {
    expect(menu(role).map(visible)).toEqual(MENU_ATTENDU[role])
  })

  it('« Profils et droits » : seulement avec le droit de gérer les droits', () => {
    const roles = Object.keys(MENU_ATTENDU).filter(r => menu(r).flatMap(e => e.entrees || [e]).some(e => e.to === '/dev/roles-droits'))
    expect(roles).toEqual(['ADMIN'])
  })

  it.each(Object.keys(MENU_ATTENDU))('%s : chaque lien existe et s\'ouvre avec ses droits', (role) => {
    for (const { to } of menu(role).flatMap(e => e.entrees || [e])) {
      const route = router.resolve(to)
      expect(route.name, to).toBeTruthy()
      expect(peut(DROITS_DE_DEPART[role])(...route.meta.droits), to).toBe(true)
    }
  })

  it('un droit coché ajoute son entrée, un droit décoché la retire', () => {
    const avec = menu('OPERATEUR', [...DROITS_DE_DEPART.OPERATEUR, DROITS.magasin.preparation])
    expect(avec.map(e => e.to)).toContain('/magasinier/scan-of')
    expect(menu('OPERATEUR', [])).toEqual([])
  })

  it('une seule entrée active, y compris sur les écrans d\'édition', () => {
    const actives = (role, chemin) => menu(role).filter(e => entreeActive(e, chemin)).map(e => e.libelle)
    expect(actives('RESPONSABLE_DI', '/dev/fab/plans/editer/1')).toEqual(['Plans par article'])
    expect(actives('RESPONSABLE_DI', '/dev/fab/editer/1')).toEqual(['Modèles de fabrication'])
    expect(actives('SUPERVISEUR_QUALITE', '/dev/hub-structures')).toEqual(['Plans spécifiques'])
    expect(actives('SUPERVISEUR_QUALITE', '/dev/resultat-controle/nouveau')).toEqual(['Documents génériques'])
    expect(actives('ADMIN', '/dev/fab/specifique')).toEqual(['Fabrication'])
    expect(actives('ADMIN', '/qualite/document/PLAN_ASS/1')).toEqual(['Traçabilité'])
  })

  it('menu trop long : rangé par groupe, sans perdre une page', () => {
    const groupes = menu('ADMIN')
    expect(groupes.map(e => e.libelle)).toEqual(['Administration', 'Fabrication', 'Documents', 'Production', 'Traçabilité'])
    const pages = groupes.flatMap(e => e.entrees.map(s => s.to))
    expect(new Set(pages).size).toBe(pages.length)
    for (const role of Object.keys(MENU_ATTENDU).filter(r => r !== 'ADMIN'))
      expect(pages).toEqual(expect.arrayContaining(menu(role).flatMap(e => e.entrees || [e]).map(e => e.to)))
  })

  it('créer sans consulter : seule la création est proposée', () => {
    expect(menu('OPERATEUR', [DROITS.echantillonnage.creer]).map(e => e.to)).toEqual(['/dev/echantillonnage/nouveau'])
  })
})

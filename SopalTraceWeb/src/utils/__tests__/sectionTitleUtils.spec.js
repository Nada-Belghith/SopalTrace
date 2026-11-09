import { describe, it, expect } from 'vitest'
import { titreSection, typeProposeDans } from '../sectionTitleUtils'

const types = [
  { id: 'reglage', code: 'REGLAGE', libelle: 'Caractéristiques à contrôler aux réglages' },
  { id: 'poste', code: 'LOT_POSTE', libelle: 'Caractéristiques à contrôler au niveau du lot (OF) (la première et la dernière pièce pour chaque poste)' },
  { id: 'lot-of', code: 'LOT_OF', libelle: 'Caractéristiques à contrôler au niveau du lot (OF) (la première et la dernière pièce et 0,01% du lot)' },
  { id: 'iso', code: 'ECHANTILLONNAGE_2859', libelle: 'Caractéristiques à contrôler par échantillonnage en cours de production (Selon FE0591 : Effectif de l’échantillon /poste (A/B) (p/h))',
    libelleProduitFini: 'Contrôle Produit Fini par échantillonnage (selon ISO 2859-1 : Tableau 2-A, avec un NQA de 0,65)' }
]
const periodicites = [{ id: 'serie-12', nbrPieces: 12, unite: 'SERIE', nbrHeures: null }]

describe('titre de section : titre du type + périodicité (même règle que le serveur)', () => {
  it('le titre du type est repris tel quel, parenthèses comprises', () => {
    expect(titreSection({ typeSectionId: 'poste', libelleSection: 'Caractéristiques à contrôler' }, types, periodicites))
      .toBe('Caractéristiques à contrôler au niveau du lot (OF) (la première et la dernière pièce pour chaque poste)')
  })

  it('un libellé enregistré incomplet est remplacé par celui du type', () => {
    expect(titreSection({ typeSectionId: 'lot-of', libelleSection: 'Caractéristiques à contrôler' }, types, periodicites))
      .toBe('Caractéristiques à contrôler au niveau du lot (OF) (la première et la dernière pièce et 0,01% du lot)')
  })

  it('la périodicité choisie est ajoutée entre parenthèses', () => {
    expect(titreSection({ typeSectionId: 'reglage', periodiciteId: 'SERIE-12' }, types, periodicites))
      .toBe('Caractéristiques à contrôler aux réglages (une série de 12 pièces)')
  })

  it('une périodicité saisie dans l\'éditeur est ajoutée de la même façon', () => {
    expect(titreSection({ typeSectionId: 'iso', modeFreq: 'VARIABLE', freqNum: 4, typeVariable: 'HEURE', freqHours: 1 }, types))
      .toBe('Caractéristiques à contrôler par échantillonnage en cours de production (Selon FE0591 : Effectif de l’échantillon /poste (A/B) (p/h)) (4 pièces / heure)')
  })

  it('plan de produit fini : titre propre à l\'échantillonnage', () => {
    expect(titreSection({ typeSectionId: 'iso' }, types, [], { produitFini: true }))
      .toBe('Contrôle Produit Fini par échantillonnage (selon ISO 2859-1 : Tableau 2-A, avec un NQA de 0,65)')
    // Sans titre produit fini, le type n'est pas proposé dans le produit fini (jamais repris de libelle).
    const reglage = types.find(t => t.id === 'reglage')
    expect(typeProposeDans(reglage, { produitFini: true })).toBe(false)
    expect(typeProposeDans(reglage)).toBe(true)
  })

  it('type réservé au produit fini (sans libelle) : proposé seulement dans un plan de produit fini', () => {
    const echantillonnage = { id: 'ech', code: 'ECHANTILLONNAGE', libelle: null, libelleProduitFini: 'Contrôle Produit Fini par échantillonnage' }
    expect(typeProposeDans(echantillonnage)).toBe(false)
    expect(typeProposeDans(echantillonnage, { produitFini: true })).toBe(true)
    expect(titreSection({ typeSectionId: 'ech', modeFreq: 'VARIABLE', freqNum: 5, typeVariable: 'ECHANTILLON' }, [echantillonnage], [], { produitFini: true }))
      .toBe('Contrôle Produit Fini par échantillonnage (5 échantillons)')
  })

  it('section sans type : titre libre', () => {
    expect(titreSection({ nom: 'Emballage' }, types)).toBe('Emballage')
    expect(titreSection({}, types)).toBe('Caractéristiques à contrôler')
  })

  it('section rechargée marquée « SANS » mais avec une périodicité : son identifiant fait foi', () => {
    expect(titreSection({ typeSectionId: 'reglage', periodiciteId: 'serie-12', modeFreq: 'SANS' }, types, periodicites))
      .toBe('Caractéristiques à contrôler aux réglages (une série de 12 pièces)')
  })

  it('périodicité absente du référentiel chargé : reprise du libellé enregistré', () => {
    const section = {
      typeSectionId: 'reglage',
      periodiciteId: 'd1511476',
      modeFreq: 'SANS',
      libelleSection: 'Caractéristiques à contrôler aux réglages (une série de 13 pièces)'
    }
    expect(titreSection(section, types, [])).toBe('Caractéristiques à contrôler aux réglages (une série de 13 pièces)')
  })
})

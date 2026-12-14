/**
 * Codes des droits, identiques à ceux de l'API (SopalTrace.Domain/Constants/Droits.cs) et de la table Droit ; un test le
 * vérifie. Le front s'en sert pour l'affichage (menu, pages, boutons) ; l'API vérifie le droit à chaque requête.
 */
const actions = (module, ...noms) => Object.freeze(Object.fromEntries(noms.map(n => [n, `${module}.${n.toUpperCase()}`])));

export const DROITS = Object.freeze({
  // Donner un accès = créer ; désactiver un compte = supprimer.
  utilisateurs: actions('UTILISATEURS', 'consulter', 'creer', 'modifier', 'supprimer'),
  rolesDroits: actions('ROLES_DROITS', 'consulter', 'creer', 'modifier', 'supprimer'),
  tableauBord: actions('TABLEAU_BORD', 'documents'),
  modelesFabrication: actions('MODELES_FABRICATION', 'consulter', 'creer', 'modifier', 'archiver'),
  plansFabrication: actions('PLANS_FABRICATION', 'consulter', 'creer', 'modifier', 'archiver', 'supprimer', 'alertes'),
  // Lecture commune à tous les documents génériques ; l'écriture a ses droits par type (trois modules suivants).
  documents: actions('DOCUMENTS', 'consulter'),
  plansControle: actions('PLANS_CONTROLE', 'creer', 'modifier', 'archiver', 'supprimer'),
  verifMachine: actions('VERIF_MACHINE', 'creer', 'modifier', 'archiver', 'supprimer'),
  echantillonnage: actions('ECHANTILLONNAGE', 'creer', 'modifier', 'archiver', 'supprimer'),
  structures: actions('STRUCTURES', 'consulter', 'modifier'),
  referentiels: actions('REFERENTIELS', 'creer'),
  formulaires: Object.freeze({ ...actions('FORMULAIRES', 'consulter', 'creer', 'modifier'), demanderModele: 'FORMULAIRES.DEMANDER_MODELE' }),
  modelesExcel: actions('MODELES_EXCEL', 'consulter', 'publier'),
  execution: actions('EXECUTION', 'operer', 'forcer'),
  magasin: actions('MAGASIN', 'preparation', 'expedition'),
  tracabilite: { dossierOf: 'TRACABILITE.OF', documentsRemplis: 'TRACABILITE.DOCUMENTS_REMPLIS', imprimer: 'TRACABILITE.IMPRIMER' },
  documentsExternes: actions('DOCUMENTS_EXTERNES', 'deposer', 'tous', 'relancer'),
  journaux: actions('JOURNAUX', 'consulter'),
  performance: actions('PERFORMANCE', 'consulter')
});

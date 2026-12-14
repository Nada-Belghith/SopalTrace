import { DROITS } from './droits';

/**
 * Menu de l'application, affiché dans la barre du haut (components/X3/MenuNavigation). Une seule liste pour tous : chacun
 * voit les entrées dont il a le droit (menuPour).
 * Une entrée est un lien direct ({ to }) ou un sous-menu ({ entrees }).
 * - droits : un seul suffit ; sous-menu : ceux de ses entrées ;
 * - groupe : sous-menu où l'entrée se range quand le menu est trop long pour la barre (administrateur) ;
 * - prefixes : autres adresses pour lesquelles l'entrée reste signalée comme active (écrans de création, d'édition…) ;
 * - horsMenuDe : rôles qui ont accès à la page sans qu'elle fasse partie de leur travail quotidien (menu allégé).
 */
const GROUPES = Object.freeze({
  administration: { libelle: 'Administration', icone: 'pi pi-shield' },
  fabrication: { libelle: 'Fabrication', icone: 'pi pi-cog' },
  documents: { libelle: 'Documents', icone: 'pi pi-th-large' },
  production: { libelle: 'Production', icone: 'pi pi-box' },
  tracabilite: { libelle: 'Traçabilité', icone: 'pi pi-sitemap' }
});

const MENU = Object.freeze([
  { groupe: 'administration', libelle: 'Tableau de bord', icone: 'pi pi-chart-line', to: '/dev/admin-dashboard', droits: [DROITS.utilisateurs.consulter] },
  { groupe: 'administration', libelle: 'Utilisateurs', icone: 'pi pi-users', to: '/dev/habilitations', droits: [DROITS.utilisateurs.consulter] },
  { groupe: 'administration', libelle: 'Profils et droits', icone: 'pi pi-lock', to: '/dev/roles-droits', droits: [DROITS.rolesDroits.consulter] },
  { groupe: 'administration', libelle: 'Journal des modifications', icone: 'pi pi-history', to: '/dev/journal-modifications', droits: [DROITS.journaux.consulter] },
  { groupe: 'administration', libelle: 'Journal des connexions', icone: 'pi pi-sign-in', to: '/dev/journal-connexions', droits: [DROITS.journaux.consulter] },
  { groupe: 'administration', libelle: 'Performance', icone: 'pi pi-gauge', to: '/dev/performance', droits: [DROITS.performance.consulter] },
  { groupe: 'documents', libelle: 'Modèles Excel', icone: 'pi pi-file-excel', to: '/qualite/modeles-documents', droits: [DROITS.modelesExcel.consulter] },
  { groupe: 'documents', libelle: 'Tableau de bord', libelleGroupe: 'Tableau de bord des documents', icone: 'pi pi-chart-line', to: '/superviseur/dashboard', droits: [DROITS.tableauBord.documents] },
  {
    groupe: 'fabrication', libelle: 'Modèles de fabrication', icone: 'pi pi-cog', prefixes: ['/dev/fab/editer'],
    entrees: [
      { libelle: 'Tous les modèles', icone: 'pi pi-cog', to: '/dev/fab/modeles', droits: [DROITS.modelesFabrication.consulter] },
      { libelle: 'Nouveau modèle', icone: 'pi pi-plus', to: '/dev/fab/nouveau?mode=fabrication', droits: [DROITS.modelesFabrication.creer] }
    ]
  },
  {
    groupe: 'fabrication', libelle: 'Plans par article', icone: 'pi pi-list', prefixes: ['/dev/fab/plans'],
    entrees: [
      { libelle: 'Tous les plans par article', icone: 'pi pi-list', to: '/dev/hub-plans', droits: [DROITS.plansFabrication.consulter] },
      { libelle: 'Nouveau plan par article', icone: 'pi pi-plus', to: '/dev/fab/plans/nouveau', droits: [DROITS.plansFabrication.creer] }
    ]
  },
  {
    groupe: 'fabrication', libelle: 'Plans spécifiques', icone: 'pi pi-list', prefixes: ['/dev/fab/specifique'],
    entrees: [
      { libelle: 'Tous les plans spécifiques', icone: 'pi pi-list', to: '/dev/hub-structures', droits: [DROITS.structures.consulter] },
      { libelle: 'Nouveau plan de contrôle en cours de fabrication', icone: 'pi pi-plus', to: '/dev/fab/specifique', droits: [DROITS.structures.modifier] }
    ]
  },
  {
    groupe: 'documents', libelle: 'Documents génériques', icone: 'pi pi-th-large', horsMenuDe: ['RESPONSABLE_QUALITE'],
    prefixes: ['/dev/ass', '/dev/produit-fini', '/dev/verif-machine', '/dev/echantillonnage', '/dev/resultat-controle', '/dev/resultat-controle-cf'],
    entrees: [
      { libelle: 'Tous les documents', icone: 'pi pi-th-large', to: '/dev/hub', droits: [DROITS.documents.consulter] },
      { libelle: 'Nouveau : en cours d\'assemblage', icone: 'pi pi-plus', to: '/dev/ass/nouveau', droits: [DROITS.plansControle.creer] },
      { libelle: 'Nouveau : contrôle produit fini', icone: 'pi pi-plus', to: '/dev/produit-fini/nouveau', droits: [DROITS.plansControle.creer] },
      { libelle: 'Nouveau : vérification machine', icone: 'pi pi-plus', to: '/dev/verif-machine/nouveau', droits: [DROITS.verifMachine.creer] },
      { libelle: 'Nouveau : échantillonnage', icone: 'pi pi-plus', to: '/dev/echantillonnage/nouveau', droits: [DROITS.echantillonnage.creer] },
      { libelle: 'Nouveau : résultat contrôle poste', icone: 'pi pi-plus', to: '/dev/resultat-controle/nouveau', droits: [DROITS.plansControle.creer] }
    ]
  },
  { groupe: 'documents', libelle: 'Formulaires', icone: 'pi pi-file', to: '/qualite/formulaires', droits: [DROITS.formulaires.consulter] },
  { groupe: 'tracabilite', libelle: 'Traçabilité par OF', icone: 'pi pi-sitemap', to: '/qualite/tracabilite', prefixes: ['/qualite/document'], droits: [DROITS.tracabilite.dossierOf] },
  { groupe: 'production', libelle: 'OF de prod semi-fini', icone: 'pi pi-cog', to: '/operateur/of-semi-fini', droits: [DROITS.execution.operer] },
  { groupe: 'production', libelle: 'OF de prod fini', icone: 'pi pi-box', to: '/operateur/of-fini', droits: [DROITS.execution.operer] },
  { groupe: 'production', libelle: 'Matière première', icone: 'pi pi-box', to: '/magasinier/scan-of', droits: [DROITS.magasin.preparation] },
  { groupe: 'production', libelle: 'Expédition produits finis', icone: 'pi pi-truck', to: '/magasinier/scan-bl', droits: [DROITS.magasin.expedition] },
  { groupe: 'tracabilite', libelle: 'Déposer un document', icone: 'pi pi-upload', to: '/documents-externes/depot', droits: [DROITS.documentsExternes.deposer] }
]);

/** Au-delà, les entrées ne tiennent plus dans la barre : elles sont rangées par groupe. */
const ENTREES_MAX = 6;

/** Un sous-menu dont une seule entrée est visible devient un lien direct ; null s'il n'en reste aucune. */
const simplifier = (e) => {
  if (e.entrees.length > 1) return e;
  return e.entrees.length ? { ...e, entrees: undefined, to: e.entrees[0].to } : null;
};

const grouper = (entrees) => Object.entries(GROUPES)
  .map(([code, groupe]) => {
    const siennes = entrees.filter(e => e.groupe === code);
    return simplifier({
      ...groupe,
      prefixes: siennes.flatMap(e => e.prefixes || []),
      entrees: siennes.flatMap(e => e.entrees || [{ ...e, libelle: e.libelleGroupe || e.libelle }])
    });
  })
  .filter(Boolean);

/**
 * Menu d'un utilisateur.
 * @param {(...droits: string[]) => boolean} peut voir droitsStore
 * @param {string} [role] retire les entrées « horsMenuDe » ce rôle
 */
export const menuPour = (peut, role) => {
  const entrees = MENU
    .filter(e => !e.horsMenuDe?.includes(role))
    .map(e => (e.entrees ? simplifier({ ...e, entrees: e.entrees.filter(s => peut(...s.droits)) }) : peut(...e.droits) && e))
    .filter(Boolean);
  return entrees.length > ENTREES_MAX ? grouper(entrees) : entrees;
};

/** Vrai si l'adresse affichée est celle de l'entrée, d'une de ses sous-entrées ou d'un de ses préfixes. */
export const entreeActive = (entree, chemin) =>
  [entree.to?.split('?')[0], ...(entree.prefixes || [])].some(p => p && (chemin === p || chemin.startsWith(`${p}/`)))
  || !!entree.entrees?.some(e => entreeActive(e, chemin));

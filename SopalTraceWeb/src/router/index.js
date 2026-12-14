import { createRouter, createWebHistory } from 'vue-router'
import MainLayout from '@/layouts/MainLayout.vue'
import { DROITS } from '@/constants/droits'
import { menuPour } from '@/constants/navigation'
import { useAuthStore } from '@/stores/authStore'
import { useDroitsStore } from '@/stores/droitsStore'

// Page d'accueil préférée de chaque rôle, s'il en a toujours le droit (voir pageAccueil).
const ACCUEIL_PAR_ROLE = {
  ADMIN: 'admin-dashboard',
  MAGASINIER: 'magasinier-scan-of',
  SUPERVISEUR_QUALITE: 'superviseur-dashboard',
  OPERATEUR: 'operateur-of-semi-fini',
  RESPONSABLE_QUALITE: 'qualite-tracabilite-totale',
  SERVICE_ACHATS: 'documents-externes-depot',
  SERVICE_COMMERCIAL: 'documents-externes-depot',
  SERVICE_QUALITE: 'documents-externes-depot',
  SERVICE_DI: 'documents-externes-depot'
}

/**
 * Accès aux pages (un seul droit suffit ; l'API vérifie de toute façon chaque requête) :
 * - meta.droits : ouvrir la page ; une route enfant sans droits hérite de son parent ;
 * - meta.modification : y modifier le document ; sans eux, la page s'ouvre en lecture (?view=true).
 */

const router = createRouter({
  history: createWebHistory(import.meta.env.BASE_URL),
  routes: [
    {
      path: '/login',
      name: 'login',
      component: () => import('@/views/Auth/LoginView.vue'),
      meta: { requiresAuth: false }
    },
    {
      path: '/register',
      name: 'register',
      component: () => import('@/views/Auth/RegisterView.vue'),
      meta: { requiresAuth: false }
    },
    {
      path: '/forgot-password',
      name: 'forgot-password',
      component: () => import('@/views/Auth/ForgotPasswordView.vue'),
      meta: { requiresAuth: false }
    },
    {
      path: '/auth/setup-password',
      name: 'setup-password',
      component: () => import('@/views/Auth/SetupPasswordView.vue'),
      meta: { requiresAuth: false }
    },
    {
      // Renvoie à la page d'accueil de l'utilisateur ; ne s'affiche que s'il n'a accès à aucune page.
      path: '/',
      component: MainLayout,
      children: [{ path: '', name: 'accueil', component: () => import('@/views/AucunAccesView.vue') }]
    },
    {
      path: '/dev',
      component: MainLayout,
      meta: { requiresAuth: true, droits: [DROITS.documents.consulter] },
      children: [
        // 1. ADMIN - DASHBOARD ET HABILITATIONS
        {
          path: 'admin-dashboard',
          name: 'admin-dashboard',
          component: () => import('@/views/Admin/AdminDashboard.vue'),
          meta: { droits: [DROITS.utilisateurs.consulter], ecran: 'x3' }
        },
        {
          path: 'habilitations',
          name: 'admin-habilitations',
          component: () => import('@/views/Admin/GestionHabilitations.vue'),
          meta: { droits: [DROITS.utilisateurs.consulter], ecran: 'x3' }
        },
        {
          path: 'roles-droits',
          name: 'admin-roles-droits',
          component: () => import('@/views/Admin/RolesEtDroits.vue'),
          meta: { droits: [DROITS.rolesDroits.consulter], ecran: 'x3' }
        },
        {
          path: 'journal-modifications',
          name: 'admin-journal-modifications',
          component: () => import('@/views/Admin/JournalModifications.vue'),
          meta: { droits: [DROITS.journaux.consulter], ecran: 'x3' }
        },
        {
          path: 'journal-connexions',
          name: 'admin-journal-connexions',
          component: () => import('@/views/Admin/JournalConnexions.vue'),
          meta: { droits: [DROITS.journaux.consulter], ecran: 'x3' }
        },
        {
          path: 'performance',
          name: 'admin-performance',
          component: () => import('@/views/Admin/PerformanceApplication.vue'),
          meta: { droits: [DROITS.performance.consulter], ecran: 'x3' }
        },
        // 2. LE HUB (Le choix du type de plan - Image 1)
        {
          path: 'hub',
          name: 'dev-hub',
          component: () => import('@/views/QualityPlans/DevModelHub.vue')
        },
        {
          path: 'hub-plans',
          name: 'dev-hub-plans',
          component: () => import('@/views/QualityPlans/DevPlanHub.vue'),
          meta: { droits: [DROITS.plansFabrication.consulter] }
        },
        {
          path: 'hub-structures',
          name: 'dev-hub-structures',
          component: () => import('@/views/QualityPlans/DevStructHub.vue'),
          meta: { droits: [DROITS.structures.consulter] }
        },

        // --- ASS : MODELISATION DES PLANS D'ASSEMBLAGE ---
        {
          path: 'ass/nouveau',
          name: 'dev-ass-create',
          component: () => import('@/views/QualityPlans/Assemblage/AssPlanEditor.vue'),
          meta: { droits: [DROITS.plansControle.creer] }
        },
        {
          path: 'ass/editer/:id',
          name: 'dev-ass-edit',
          component: () => import('@/views/QualityPlans/Assemblage/AssPlanEditor.vue'),
          meta: { modification: [DROITS.plansControle.creer, DROITS.plansControle.modifier] }
        },

        // --- EXECUTION DES PLANS ---
        {
          path: 'exec/encf/:id',
          name: 'exec-encf-form',
          component: () => import('@/components/Execution/ExecEncfForm.vue'),
        },

        // 2. ÉDITEUR FABRICATION (TRN, ESP, USI) - GABARITS
        // Gère les Corps et Volants pour les 3 premières opérations
        {
          path: 'fab/modeles',
          name: 'dev-fab-modeles-hub',
          component: () => import('@/views/QualityPlans/DevModelHub.vue'),
          meta: { droits: [DROITS.modelesFabrication.consulter] }
        },
        {
          path: 'fab/nouveau',
          name: 'dev-fab-modele-create',
          component: () => import('@/views/QualityPlans/Fabrication/FabModeleEditor.vue'),
          meta: { droits: [DROITS.modelesFabrication.creer] }
        },
        {
          path: 'fab/specifique',
          name: 'dev-fab-specifique',
          component: () => import('@/views/QualityPlans/Fabrication/FormStructureEditor.vue'),
          meta: { droits: [DROITS.structures.consulter], modification: [DROITS.structures.modifier] }
        },
        {
          path: 'fab/editer/:id',
          name: 'dev-fab-edit',
          component: () => import('@/views/QualityPlans/Fabrication/FabModeleEditor.vue'),
          meta: { droits: [DROITS.modelesFabrication.consulter], modification: [DROITS.modelesFabrication.modifier] }
        },

        // === NOUVEAU : ÉDITEUR PLANS PAR ARTICLE (Production) ===
        {
          path: 'fab/plans/nouveau',
          name: 'dev-fab-plan-create',
          component: () => import('@/views/QualityPlans/Fabrication/FabPlanEditor.vue'),
          meta: { droits: [DROITS.plansFabrication.creer] }
        },
        {
          path: 'fab/plans/editer/:id',
          name: 'dev-fab-plan-edit',
          component: () => import('@/views/QualityPlans/Fabrication/FabPlanEditor.vue'),
          meta: { droits: [DROITS.plansFabrication.consulter], modification: [DROITS.plansFabrication.creer, DROITS.plansFabrication.modifier] }
        },

        // 3. ÉDITEUR ASSEMBLAGE (Plan Maître & Résultats)
        // Gère RGAFM (Manu), RGAFA (Auto), Soupape
        // {
        //   path: 'assemblage/nouveau',
        //   name: 'dev-ass-create',
        //   component: () => import('@/views/QualityPlans/Assemblage/AssPlanEditor.vue'),
        // },

        // 4. ÉDITEUR PRODUIT FINI
        {
          path: 'produit-fini/nouveau',
          name: 'dev-pf-create',
          component: () => import('@/views/QualityPlans/DocumentProduitFini/DocumentProduitFiniEditor.vue'),
          meta: { droits: [DROITS.plansControle.creer] }
        },
        {
          path: 'produit-fini/editer/:id',
          name: 'dev-pf-edit',
          component: () => import('@/views/QualityPlans/DocumentProduitFini/DocumentProduitFiniEditor.vue'),
          meta: { modification: [DROITS.plansControle.creer, DROITS.plansControle.modifier] }
        },

        // 5. ÉDITEUR VÉRIF MACHINE (BEE, MAS, SER...)
        {
          path: 'verif-machine/nouveau',
          name: 'dev-vm-create',
          component: () => import('@/views/QualityPlans/VerifMachine/VerificationMachineEditor.vue'),
          meta: { droits: [DROITS.verifMachine.creer] }
        },
        {
          path: 'verif-machine/editer/:id',
          name: 'dev-vm-edit',
          component: () => import('@/views/QualityPlans/VerifMachine/VerificationMachineEditor.vue'),
          meta: { modification: [DROITS.verifMachine.creer, DROITS.verifMachine.modifier] }
        },

        // 6. RÉSULTAT DE CONTRÔLE (NC)
        {
          path: 'resultat-controle/nouveau',
          name: 'dev-rc-create',
          component: () => import('@/views/QualityPlans/DocumentControlePoste/DocumentControlePosteEditor.vue'),
          meta: { droits: [DROITS.plansControle.creer] }
        },
        {
          path: 'resultat-controle/editer/:id',
          name: 'dev-rc-edit',
          component: () => import('@/views/QualityPlans/DocumentControlePoste/DocumentControlePosteEditor.vue'),
          meta: { modification: [DROITS.plansControle.creer, DROITS.plansControle.modifier] }
        },

        // NOUVEAU: RÉSULTAT CONTRÔLE C.F.
        {
          path: 'resultat-controle-cf/nouveau',
          name: 'dev-rccf-create',
          component: () => import('@/views/QualityPlans/ResultatControleCF/RccfModeleEditor.vue'),
          meta: { droits: [DROITS.plansControle.creer] }
        },
        {
          path: 'resultat-controle-cf/editer/:id',
          name: 'dev-rccf-edit',
          component: () => import('@/views/QualityPlans/ResultatControleCF/RccfModeleEditor.vue'),
          meta: { modification: [DROITS.plansControle.creer, DROITS.plansControle.modifier] }
        },

        // 7. ÉDITEUR ÉCHANTILLONNAGE (Niveaux ISO)
        {
          path: 'echantillonnage/nouveau',
          name: 'dev-ech-create',
          component: () => import('@/views/QualityPlans/Echantillonnage/DocumentEchantillonnageEditor.vue'),
          meta: { droits: [DROITS.echantillonnage.creer] }
        },
        {
          path: 'echantillonnage/editer/:id',
          name: 'dev-ech-edit',
          component: () => import('@/views/QualityPlans/Echantillonnage/DocumentEchantillonnageEditor.vue'),
          meta: { modification: [DROITS.echantillonnage.creer, DROITS.echantillonnage.modifier] }
        }
      ]
    },
    {
      path: '/operateur',
      name: 'operateur-root',
      component: MainLayout,
      meta: { requiresAuth: true, droits: [DROITS.execution.operer] },
      children: [
        {
          path: 'of-semi-fini',
          name: 'operateur-of-semi-fini',
          component: () => import('@/views/Operateur/OperateurDashboardView.vue')
        },
        {
          path: 'of-fini',
          name: 'operateur-of-fini',
          component: () => import('@/views/Operateur/OperateurAssemblageView.vue')
        },
        {
          path: 'echantillonnage/:execControleOfId',
          name: 'exec-echantillonnage',
          component: () => import('@/views/Operateur/ExecEchantillonnageView.vue')
        },
        {
          path: 'resultat-controle/:execControleOfId',
          name: 'exec-resultat-controle',
          component: () => import('@/views/Operateur/ExecRcPosteView.vue')
        },
        {
          // Vérifications machine d'un poste à un moment : ?posteCode=...&periodicite=DEMARRAGE|APRES_PAUSE|FIN_POSTE
          path: 'verif-machines/:execControleOfId',
          name: 'exec-verif-machines',
          component: () => import('@/views/Operateur/VerifMachinesPosteView.vue')
        },
        {
          path: 'plan-assemblage/:execControleOfId',
          name: 'exec-plan-assemblage',
          component: () => import('@/views/Operateur/ExecPlanAssemblageView.vue')
        },
        {
          // Consultation des résultats d'assemblage d'une équipe sur un poste, présentés comme la fiche PDF.
          path: 'resultats-assemblage/:statutId',
          name: 'exec-resultats-assemblage',
          component: () => import('@/views/Operateur/ResultatsAssemblageView.vue')
        },
        {
          // Résultat contrôle en cours de fabrication (ENCF) d'un poste : ?of=...&poste=...
          path: 'encf/:execControleOfId',
          name: 'operateur-encf',
          component: () => import('@/components/Execution/ExecEncfForm.vue')
        },
        {
          path: 'tracabilite/:execControleOfId',
          name: 'exec-tracabilite',
          component: () => import('@/views/Operateur/OperateurTracabiliteView.vue')
        },
        {
          path: 'verif-machine/:id',
          name: 'operateur-vm-view',
          component: () => import('@/views/QualityPlans/VerifMachine/VerificationMachineEditor.vue')
        },
        {
          path: 'verif-machine-exec/:id',
          name: 'operateur-vm-exec',
          component: () => import('@/components/Operateur/OperateurVerifMachineExec.vue')
        }
      ]
    },
    {
      path: '/magasinier',
      name: 'magasinier-root',
      component: MainLayout,
      meta: { requiresAuth: true },
      children: [
        {
          path: 'scan-of',
          name: 'magasinier-scan-of',
          component: () => import('@/views/Magasinier/OfScannerView.vue'),
          meta: { droits: [DROITS.magasin.preparation] }
        },
        {
          path: 'scan-bl',
          name: 'magasinier-scan-bl',
          component: () => import('@/views/Magasinier/BlScannerView.vue'),
          meta: { droits: [DROITS.magasin.expedition] }
        }
      ]
    },
    {
      path: '/superviseur',
      name: 'superviseur-root',
      component: MainLayout,
      // Tableau de bord des documents : superviseur qualité, responsable DI (rubrique « Analyses ») et administrateur.
      meta: { requiresAuth: true, droits: [DROITS.tableauBord.documents] },
      children: [
        {
          path: 'dashboard',
          name: 'superviseur-dashboard',
          component: () => import('@/views/Superviseur/SuperviseurDashboardView.vue')
        }
      ]
    },
    {
      path: '/qualite',
      name: 'qualite-root',
      component: MainLayout,
      meta: { requiresAuth: true },
      children: [
        {
          // Dossier documentaire d'un OF (documents internes et externes) : responsable qualité seulement.
          path: 'tracabilite',
          name: 'qualite-tracabilite-totale',
          component: () => import('@/views/Qualite/TracabiliteTotaleView.vue'),
          meta: { droits: [DROITS.tracabilite.dossierOf] }
        },
        {
          // Document rempli par les opérateurs, avec le même écran qu'eux (lecture seule) et son impression par
          // le modèle rattaché. type : PLAN_ASS, REGISTRE_TRACA, VERIF_MACHINE, ECHANTILLONNAGE, RESULTAT_CONTROLE_POSTE.
          path: 'document/:type/:statutId',
          name: 'qualite-document',
          component: () => import('@/views/Qualite/ConsultationDocumentView.vue'),
          meta: { droits: [DROITS.tracabilite.dossierOf], consultationQualite: true }
        },
        {
          path: 'formulaires',
          name: 'qualite-formulaires',
          component: () => import('@/views/Qualite/FormulairesView.vue'),
          meta: { droits: [DROITS.formulaires.consulter] }
        },
        {
          path: 'modeles-documents',
          name: 'qualite-modeles-documents',
          component: () => import('@/views/Qualite/ModelesDocumentsView.vue'),
          // Le superviseur qualité définit les formulaires, l'administrateur leur rattache les modèles Excel.
          meta: { droits: [DROITS.modelesExcel.consulter] }
        }
      ]
    },
    {
      // Dépôt des documents externes par les services (achats, commercial, qualité, développement industriel).
      path: '/documents-externes',
      name: 'documents-externes-root',
      component: MainLayout,
      meta: { requiresAuth: true, droits: [DROITS.documentsExternes.deposer] },
      children: [
        {
          path: 'depot',
          name: 'documents-externes-depot',
          component: () => import('@/views/DocumentsExternes/DepotDocumentsExternesView.vue')
        }
      ]
    }
  ]
})

/** La même page en lecture si l'utilisateur ne peut pas y modifier le document, sinon null. */
const enLecture = (route) => {
  if (!route.meta.modification || route.query.view === 'true' || useDroitsStore().peut(...route.meta.modification)) return null
  const { upgrade: _upgrade, draft: _draft, ...query } = route.query
  return { name: route.name, params: route.params, query: { ...query, view: 'true' }, replace: true }
}

const estAutorisee = (route) => !route.meta.droits || useDroitsStore().peut(...route.meta.droits)

/** Page préférée du rôle, sinon la première entrée de menu autorisée ; null si aucun droit ne lui ouvre de page. */
const pageAccueil = () => {
  const role = useAuthStore().userRole
  const preferee = { name: ACCUEIL_PAR_ROLE[role] ?? 'dev-hub' }
  if (estAutorisee(router.resolve(preferee))) return preferee
  const premiere = menuPour(useDroitsStore().peut)[0]
  return premiere?.to ?? premiere?.entrees[0].to ?? null
}

// Navigation Guard — style Vue Router 4
router.beforeEach(async (to, from) => {
  const authStore = useAuthStore();
  // Rôle changé : la page ouverte était celle de l'ancien rôle, même si le nouveau peut aussi l'afficher.
  if (await authStore.actualiserProfilWindows()) return { name: 'accueil' };

  const requiresAuth = to.matched.some(record => record.meta.requiresAuth !== false);

  if (requiresAuth && !authStore.isAuthenticated) {
    // Page demandée gardée (lien d'un e-mail de relance, par exemple) : la connexion y ramène.
    return to.fullPath === '/' ? { name: 'login' } : { name: 'login', query: { retour: to.fullPath } };
  }

  if (to.name === 'login' && authStore.isAuthenticated) {
    return { name: 'accueil' };
  }

  if (requiresAuth) await useDroitsStore().assurer();
  if (to.name === 'accueil') return pageAccueil() ?? true;
  if (!estAutorisee(to)) return { name: 'accueil' };
  return enLecture(to) ?? true;
});

router.onError((error, to) => {
  if (
    error?.message?.includes('Failed to fetch dynamically imported module') ||
    error?.message?.includes('Importing a module script failed')
  ) {
    if (to?.fullPath) {
      window.location.assign(to.fullPath);
    } else {
      window.location.reload();
    }
  }
});

export default router

import { acceptHMRUpdate, defineStore } from 'pinia';
import { authService } from '@/services/authService';
import { MODE_WINDOWS, modeDe } from '@/services/modeConnexion';
import router from '@/router';

/**
 * Poste qui ne sait pas se connecter par Windows (hors domaine, navigateur non configuré, NTLM) : date du dernier échec.
 * Pendant 24 h, le formulaire s'affiche directement (évite une fenêtre d'identification du navigateur à chaque visite) ;
 * ensuite la connexion Windows est retentée toute seule (poste entre-temps ajouté au domaine ou configuré).
 */
const CLE_WINDOWS_INDISPONIBLE = 'sopaltrace.windows.indisponible';
const DELAI_NOUVEL_ESSAI_MS = 24 * 60 * 60 * 1000;
/** Refus qui tiennent au poste (et non au compte) : ils suspendent les tentatives automatiques sur ce poste. */
const REFUS_LIES_AU_POSTE = ['NTLM_REFUSE', 'DOMAINE_NON_AUTORISE', 'ECHEC_KERBEROS'];
/**
 * Après la déconnexion d'un administrateur ou d'une session ouverte par le formulaire : le formulaire reste affiché dans
 * cet onglet. Les autres utilisateurs Windows n'ont pas cette étape : leur accès suit leur session Windows.
 */
const CLE_WINDOWS_SANS_AUTO = 'sopaltrace.windows.sansAuto';

const marquerPosteSansWindows = () => localStorage.setItem(CLE_WINDOWS_INDISPONIBLE, String(Date.now()));
const estApresDeconnexionVolontaire = () => !!sessionStorage.getItem(CLE_WINDOWS_SANS_AUTO);

export const useAuthStore = defineStore('auth', {
  state: () => ({
    user: JSON.parse(localStorage.getItem('user')) || null,
    token: localStorage.getItem('token') || null,
    isLoading: false,
    error: null,
    /** null : inconnu ; false : connexion Windows non activée sur le serveur. */
    windowsDisponible: null,
    /** Mode Windows : le profil gardé par le navigateur a été revérifié depuis l'ouverture de l'application. */
    profilWindowsVerifie: false
  }),

  getters: {
    /** 'windows' : session Windows à chaque requête, sans jeton ; 'form' : jeton JWT. */
    mode: (state) => modeDe(state.user),

    isAuthenticated: (state) => {
      if (modeDe(state.user) === MODE_WINDOWS) return true;
      if (!state.token) return false;

      try {
        const base64Url = state.token.split('.')[1];
        const base64 = base64Url.replace(/-/g, '+').replace(/_/g, '/');
        const payload = JSON.parse(window.atob(base64));
        const isExpired = Date.now() >= payload.exp * 1000;
        return !isExpired;
      } catch (e) {
        return false;
      }
    },
    userRole: (state) => state.user?.role || 'GUEST',
    userName: (state) => state.user?.nom || 'Utilisateur',

    /** Identité affichée : compte Windows de la session, sinon nom de l'utilisateur. */
    identifiant: (state) => state.user?.compteWindows || state.user?.nom || '',

    /** Accès lié à la session Windows : se déconnecter rouvre aussitôt l'espace. Un administrateur peut passer au formulaire. */
    lieASessionWindows: (state) => state.user?.methode === 'WINDOWS' && state.user.role !== 'ADMIN'
  },

  actions: {
    async login(matricule, password) {
      this.isLoading = true;
      this.error = null;
      try {
        const data = await authService.login(matricule, password);
        this.setSession(data, matricule, 'FORM');
        return true;
      } catch (err) {
        this.error = err.response?.data?.message || 'Identifiants invalides';
        throw err;
      } finally {
        this.isLoading = false;
      }
    },

    /** Ouverture automatique par la session Windows, sauf juste après une déconnexion ou sur un poste qui n'y arrive pas. */
    peutTenterWindowsAuto() {
      if (estApresDeconnexionVolontaire()) return false;
      const echec = Number(localStorage.getItem(CLE_WINDOWS_INDISPONIBLE));
      return !echec || Date.now() - echec >= DELAI_NOUVEL_ESSAI_MS;
    },

    /** Vrai dans l'onglet où l'utilisateur vient de se déconnecter (la page propose alors de reprendre sa session Windows). */
    apresDeconnexionVolontaire() {
      return estApresDeconnexionVolontaire();
    },

    /**
     * Connexion Windows (Kerberos). Ne lève jamais : renvoie { statut } — 'connecte', 'desactive' (404),
     * 'indisponible' (aucun ticket : poste hors domaine, site hors zone intranet), 'refuse' (403, avec code) ou 'erreur'.
     * @param {{ manuel?: boolean }} options manuel : demandée par l'utilisateur (les échecs silencieux sont alors expliqués)
     */
    async loginWindows({ manuel = false } = {}) {
      this.isLoading = true;
      this.error = null;
      try {
        const data = await authService.loginWindows();
        this.setSession(data, null, 'WINDOWS');
        this.profilWindowsVerifie = true;
        this.windowsDisponible = true;
        localStorage.removeItem(CLE_WINDOWS_INDISPONIBLE);
        sessionStorage.removeItem(CLE_WINDOWS_SANS_AUTO);
        return { statut: 'connecte' };
      } catch (err) {
        const statut = err.response?.status;
        if (statut === 404) {
          this.windowsDisponible = false;
          if (manuel) this.error = "La connexion Windows n'est pas activée.";
          return { statut: 'desactive' };
        }
        this.windowsDisponible = true;
        if (statut === 401) {
          // Aucun ticket présenté : poste hors domaine ou navigateur non configuré.
          marquerPosteSansWindows();
          if (manuel) this.error = "Votre session Windows n'a pas été reconnue sur ce poste. Connectez-vous avec votre matricule.";
          return { statut: 'indisponible' };
        }
        if (statut === 403) {
          // Compte non associé ou désactivé : réessayé à chaque visite (l'administrateur peut l'associer entre-temps).
          const code = err.response.data?.code;
          if (REFUS_LIES_AU_POSTE.includes(code)) marquerPosteSansWindows();
          this.error = err.response.data?.message || 'Connexion Windows refusée.';
          return { statut: 'refuse', code };
        }
        if (manuel) {
          this.error = statut === 429
            ? 'Trop de tentatives. Patientez quelques instants puis réessayez.'
            : 'Connexion Windows impossible pour le moment. Connectez-vous avec votre matricule.';
        }
        return { statut: 'erreur' };
      } finally {
        this.isLoading = false;
      }
    },

    /**
     * Une fois par ouverture de l'application, en mode Windows : relit le profil (rôle changé, accès retiré, autre session
     * Windows). Serveur injoignable : le profil connu est gardé, chaque requête étant vérifiée de toute façon.
     * @returns {Promise<boolean>} vrai si le rôle a changé depuis la dernière ouverture
     */
    async actualiserProfilWindows() {
      if (this.mode !== MODE_WINDOWS || this.profilWindowsVerifie) return false;
      const ancienRole = this.user.role;
      const { statut } = await this.loginWindows();
      if (statut === 'connecte') return this.user.role !== ancienRole;
      if (statut !== 'erreur') {
        this.user = null;
        localStorage.removeItem('user');
      }
      return false;
    },

    async register(matricule, email) {
      this.isLoading = true;
      this.error = null;
      try {
        await authService.register(matricule, email);
        return true;
      } catch (err) {
        this.error = err.response?.data?.message || err.message || "Erreur lors de l'inscription";
        throw err;
      } finally {
        this.isLoading = false;
      }
    },

    async setupPassword(token, nouveauMotDePasse) {
      this.isLoading = true;
      this.error = null;
      try {
        await authService.setupPassword(token, nouveauMotDePasse);
        return true;
      } catch (err) {
        this.error = err.message || 'Erreur lors de la configuration du mot de passe';
        throw err;
      } finally {
        this.isLoading = false;
      }
    },

    /** @param {'WINDOWS'|'FORM'} methode façon dont la session a été ouverte */
    setSession(data, matricule, methode) {
      // Mode Windows : le serveur ne délivre aucun jeton.
      this.token = data.token || null;
      this.user = {
        nom: data.nomComplet,
        role: data.roleApp,
        // Connexion Windows : le matricule n'est pas saisi, il vient de la réponse du serveur.
        matricule: data.matricule || matricule,
        // Compte du domaine (SOPAL\prenom.nom) ; null pour une session ouverte par le formulaire.
        compteWindows: (methode === 'WINDOWS' && data.compteWindows) || null,
        methode
      };
      if (this.token) localStorage.setItem('token', this.token);
      else localStorage.removeItem('token');
      localStorage.setItem('user', JSON.stringify(this.user));
    },

    async logout() {
      try {
        const { useOperateurStore } = await import('@/stores/execution/operateurStore');
        const operateurService = (await import('@/services/operateurService')).default;
        const operateurStore = useOperateurStore();

        // Mettre en pause automatiquement les OFs en cours
        if (operateurStore && operateurStore.ofs) {
          for (const o of operateurStore.ofs) {
            if (o.gammeOperatoire) {
              for (const op of o.gammeOperatoire) {
                // Assemblage exclu : la pause y est celle d'une équipe (plusieurs peuvent travailler sur l'OF) et
                // l'assistant la propose déjà quand l'opérateur le quitte.
                if (op.activeExecControleOfId && op.operationCode !== 'ASS' && (op.activeExecStatut === 'EN_COURS' || op.activeExecStatut === 'REGLAGE')) {
                  try {
                    await operateurService.mettreEnPause(op.activeExecControleOfId, "Déconnexion de l'opérateur (Pause automatique)");
                  } catch (err) {
                    console.error(`Impossible de mettre en pause l'OF ${o.numeroOf}`, err);
                  }
                }
              }
            }
          }
        }

        if (operateurStore && operateurStore.stopGlobalPolling) {
          operateurStore.stopGlobalPolling();
        }
      } catch (e) {
        console.error("Erreur arrêt polling ou pause auto à la déconnexion", e);
      }

      const fermeture = authService.logout().catch(() => { }); // Logout silencieux au back

      if (this.lieASessionWindows) {
        // Aucune session à fermer côté serveur : la page de connexion rouvre aussitôt l'espace.
        sessionStorage.removeItem(CLE_WINDOWS_SANS_AUTO);
      } else {
        sessionStorage.setItem(CLE_WINDOWS_SANS_AUTO, '1');
      }
      // Le mode est lu au moment de l'envoi : l'utilisateur ne doit pas être effacé avant.
      if (this.mode === MODE_WINDOWS) await fermeture;

      this.user = null;
      this.token = null;
      localStorage.removeItem('token');
      localStorage.removeItem('user');

      router.push('/login');
    },

    async forgotPassword(email) {
      this.isLoading = true;
      this.error = null;
      try {
        await authService.forgotPassword(email);
        return true;
      } catch (err) {
        this.error = err.response?.data?.message || "Erreur lors de l'envoi du code";
        throw err;
      } finally {
        this.isLoading = false;
      }
    },

    async resetPassword(email, code, password) {
      this.isLoading = true;
      this.error = null;
      try {
        await authService.resetPassword(email, code, password);
        return true;
      } catch (err) {
        this.error = err.response?.data?.message || "Erreur lors de la réinitialisation";
        throw err;
      } finally {
        this.isLoading = false;
      }
    }
  }
});

// Développement : une modification du store remplace aussi le store déjà créé (sinon la page rechargée à chaud
// appelle des actions que l'ancien store ne connaît pas).
if (import.meta.hot) {
  import.meta.hot.accept(acceptHMRUpdate(useAuthStore, import.meta.hot));
}

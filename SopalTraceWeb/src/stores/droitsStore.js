import { defineStore } from 'pinia';
import droitsService from '@/services/droitsService';
import { useAuthStore } from './authStore';

/** Au-delà, les droits sont relus à la prochaine page ouverte, sans faire attendre l'utilisateur. */
const DUREE_MS = 60 * 1000;

const cleDe = (user) => (user ? `${user.matricule}|${user.role}` : null);

/**
 * Droits de l'utilisateur connecté, les mêmes dans les deux modes de connexion. Lus à l'ouverture de l'application et
 * jamais gardés par le navigateur : une case cochée par l'administrateur s'applique sans reconnexion.
 */
export const useDroitsStore = defineStore('droits', {
  state: () => ({
    codes: [],
    /** Nom du rôle, tel que l'administrateur l'a écrit. */
    nomRole: '',
    /** Utilisateur et rôle auxquels ces droits correspondent : après un changement de compte ou de rôle, ils sont relus. */
    cle: null,
    lusLe: 0,
    /** Droits illisibles (serveur injoignable) : la page « aucun accès » propose de réessayer. */
    erreur: null
  }),

  getters: {
    /** peut(droit, …) : vrai si l'utilisateur a au moins un de ces droits. */
    peut: (state) => (...droits) => droits.some(d => state.codes.includes(d))
  },

  actions: {
    async charger() {
      const cle = cleDe(useAuthStore().user);
      try {
        const { droits, nomRole } = await droitsService.getMiens();
        // Réponse arrivée après un changement d'utilisateur : elle ne le concerne pas.
        if (cle !== cleDe(useAuthStore().user)) return;
        Object.assign(this, { codes: droits, nomRole, cle, lusLe: Date.now(), erreur: null });
      } catch (e) {
        // Coupure passagère : les droits déjà lus pour cet utilisateur restent affichés.
        if (this.cle !== cle) Object.assign(this, { codes: [], nomRole: '', cle: null, lusLe: 0, erreur: e.message });
      }
    },

    /** Appelé avant chaque page : attend les droits la première fois, les relit en arrière-plan ensuite. */
    async assurer() {
      if (this.cle !== cleDe(useAuthStore().user)) await this.charger();
      else if (Date.now() - this.lusLe > DUREE_MS) this.charger();
    }
  }
});

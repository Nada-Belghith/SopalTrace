import { computed, reactive, ref, watch } from 'vue';
import { storeToRefs } from 'pinia';
import { confirmer } from '@/composables/useConfirmation';
import { useAppToast } from '@/composables/useAppToast';
import adminService from '@/services/adminService';
import { DROITS } from '@/constants/droits';
import { useDroitsStore } from '@/stores/droitsStore';
import { METHODES_CONNEXION, methodeConnexion } from '@/constants/comptes';

const SAISIE_VIDE = { role: '', commentaire: '' };

/**
 * Saisie, règles et actions de la fiche d'un utilisateur.
 * @param {object} options
 * @param {import('vue').Ref<object|null>} options.compte utilisateur affiché
 * @param {import('vue').Ref<object[]>} options.roles rôles de l'application
 * @param {import('vue').Ref<boolean>} options.estMoi l'administrateur affiche son propre compte
 * @param {(compte: object) => void} options.surModifie compte à jour renvoyé par le serveur
 */
export function useFicheUtilisateur({ compte, roles, estMoi, surModifie }) {
  const toast = useAppToast();
  const { peut } = storeToRefs(useDroitsStore());
  const enCours = ref(false);
  const journal = ref([]);
  const saisie = reactive({ ...SAISIE_VIDE });

  const statut = computed(() => compte.value?.status);
  const sansCompte = computed(() => statut.value === 'NO_ACCOUNT');
  const aDecider = computed(() => ['PENDING_APPROVAL', 'REJECTED'].includes(statut.value));
  const aUnAcces = computed(() => !!compte.value && !sansCompte.value && !aDecider.value);
  // Sans compte Windows ni e-mail, il n'existe aucun moyen de se connecter : à compléter dans l'ERP.
  const injoignable = computed(() => !!compte.value && !compte.value.windowsAccount && !compte.value.email && !compte.value.hasPassword);
  const methode = computed(() => METHODES_CONNEXION[methodeConnexion(compte.value?.windowsAccount, saisie.role)]);

  // Donner un premier accès, c'est créer ; changer le rôle d'un compte, c'est modifier.
  const peutSaisirRole = computed(() => peut.value(aUnAcces.value ? DROITS.utilisateurs.modifier : DROITS.utilisateurs.creer));
  const roleModifie = computed(() => saisie.role !== (compte.value?.role || ''));
  const modifie = computed(() => !!compte.value && (roleModifie.value || !!saisie.commentaire));
  // Donner l'accès ou approuver : un rôle suffit. Compte existant : il faut un changement.
  const enregistrable = computed(() => peutSaisirRole.value && !!saisie.role && (aUnAcces.value ? roleModifie.value : !estMoi.value && !injoignable.value));

  const chargerJournal = async () => {
    const { matricule } = compte.value;
    journal.value = [];
    if (sansCompte.value) return;
    try {
      const page = await adminService.getConnectionLog({ matricule, page: 1, pageSize: 50 });
      // Une autre fiche a pu être ouverte entre-temps.
      if (matricule === compte.value?.matricule) journal.value = page.items;
    } catch (e) {
      toast.error(e.message);
    }
  };

  const reinitialiser = () => Object.assign(saisie, SAISIE_VIDE, { role: compte.value?.role || '' });

  watch(compte, (c) => {
    reinitialiser();
    if (c) chargerJournal();
  }, { immediate: true });

  /** L'opération est enregistrée même si l'e-mail n'est pas parti : l'administrateur le sait et peut renvoyer le lien. */
  const annoncer = (resultat, succes) => {
    const aJour = resultat.account || resultat;
    if (resultat.emailSent) toast.success(`${succes} Lien d'activation envoyé par e-mail.`);
    else if (resultat.emailSent === false && aJour.status === 'INVITED') {
      toast.warn(`${succes} L'e-mail n'a pas pu être envoyé : vérifiez la messagerie puis utilisez « Renvoyer le lien d'activation ».`, 'E-mail non envoyé');
    } else toast.success(succes);
    surModifie(aJour);
  };

  const executer = async (operation) => {
    if (enCours.value) return;
    enCours.value = true;
    try {
      await operation();
    } catch (e) {
      toast.error(e.message);
    } finally {
      enCours.value = false;
    }
  };

  const enregistrer = () => {
    if (!enregistrable.value) return;
    const { matricule, fullName } = compte.value;
    const { role } = saisie;
    return executer(async () => {
      if (sansCompte.value) {
        annoncer(await adminService.createAccount(matricule, role), `Accès donné à ${fullName}.`);
      } else if (aDecider.value) {
        annoncer(await adminService.approve(matricule, role, saisie.commentaire.trim() || null), `Accès accordé à ${fullName}.`);
      } else {
        annoncer(await adminService.changeRole(matricule, role), `${fullName} : profil enregistré.`);
      }
    });
  };

  /** Demande confirmation puis exécute ; l'appel renvoie le compte à jour. */
  const confirmerPuis = ({ libelle, question, danger, motif, appel, succes }) => async () => {
    const c = compte.value;
    const { confirme, valeur } = await confirmer({ titre: `${libelle} · ${c.fullName}`, message: question, danger, saisie: motif });
    if (confirme) await executer(async () => annoncer(await appel(c, valeur), succes));
  };

  const preattribuer = async (c) => {
    const p = await adminService.setPreassignedRole(c.matricule, saisie.role);
    return { ...c, role: p.role, roleLabel: p.roleLabel };
  };
  const retirerPreattribution = async (c) => {
    await adminService.deletePreassignedRole(c.matricule);
    return { ...c, role: null, roleLabel: null };
  };

  // Une action sans son droit n'est pas proposée. Un administrateur n'agit pas sur son propre compte : il risquerait de se fermer l'accès.
  const DEFINITIONS = [
    { cle: 'refuser', droit: DROITS.utilisateurs.creer, libelle: 'Refuser la demande', icone: 'pi pi-times', danger: true, possible: () => statut.value === 'PENDING_APPROVAL',
      question: 'Le motif est communiqué à l\'employé et tracé.', motif: { libelle: 'Motif du refus', obligatoire: true, longueurMax: 500 },
      appel: (c, motif) => adminService.reject(c.matricule, motif), succes: 'Demande refusée. L\'employé est prévenu par e-mail.' },
    { cle: 'preattribuer', droit: DROITS.utilisateurs.creer, libelle: 'Pré-attribuer le profil', icone: 'pi pi-bookmark',
      possible: () => sansCompte.value && !!saisie.role && roleModifie.value,
      question: 'À son inscription, l\'employé recevra directement son lien d\'activation avec ce profil, sans passer par la file des demandes.',
      appel: preattribuer, succes: 'Profil pré-attribué.' },
    { cle: 'retirer-preattribution', droit: DROITS.utilisateurs.supprimer, libelle: 'Retirer le profil pré-attribué', icone: 'pi pi-trash', danger: true, possible: () => sansCompte.value && !!compte.value.role,
      question: 'Une inscription future passera par la validation d\'un administrateur.', appel: retirerPreattribution, succes: 'Pré-attribution retirée.' },
    { cle: 'renvoyer', droit: DROITS.utilisateurs.creer, libelle: 'Renvoyer le lien d\'activation', icone: 'pi pi-envelope', possible: () => statut.value === 'INVITED',
      question: 'Envoyer un nouveau lien d\'activation (valable 48 h) ? L\'ancien lien ne fonctionnera plus.',
      appel: c => adminService.resendInvitation(c.matricule), succes: 'Nouveau lien créé.' },
    { cle: 'deverrouiller', droit: DROITS.utilisateurs.modifier, libelle: 'Déverrouiller', icone: 'pi pi-lock-open', possible: () => statut.value === 'LOCKED',
      question: 'Déverrouiller ce compte ?', appel: c => adminService.unlock(c.matricule), succes: 'Compte déverrouillé.' },
    { cle: 'sessions', droit: DROITS.utilisateurs.modifier, libelle: 'Fermer les sessions', icone: 'pi pi-sign-out', danger: true, possible: () => compte.value?.activeSessions > 0,
      question: 'Fermer toutes les sessions de cet utilisateur ?', appel: c => adminService.revokeSessions(c.matricule), succes: 'Sessions fermées.' },
    { cle: 'reactiver', droit: DROITS.utilisateurs.supprimer, libelle: 'Réactiver', icone: 'pi pi-check-circle', possible: () => statut.value === 'DISABLED',
      question: 'Réactiver ce compte ? Sans compte Windows ni mot de passe, un nouveau lien d\'activation lui est envoyé.',
      appel: c => adminService.setDisabled(c.matricule, false), succes: 'Compte réactivé.' },
    { cle: 'desactiver', droit: DROITS.utilisateurs.supprimer, libelle: 'Désactiver', icone: 'pi pi-ban', danger: true, possible: () => ['ACTIVE', 'LOCKED', 'INVITED'].includes(statut.value),
      question: 'Désactiver ce compte ? L\'utilisateur est déconnecté immédiatement et sa session Windows n\'ouvre plus SopalTrace.',
      appel: c => adminService.setDisabled(c.matricule, true), succes: 'Compte désactivé.' }
  ];

  const actions = computed(() => [
    ...(peutSaisirRole.value ? [{ cle: 'enregistrer', principale: true, icone: enCours.value ? 'pi pi-spinner pi-spin' : 'pi pi-save', executer: enregistrer,
      libelle: sansCompte.value ? 'Donner l\'accès' : aDecider.value ? 'Approuver' : 'Enregistrer', desactive: enCours.value || !enregistrable.value },
    { cle: 'annuler', libelle: 'Annuler les modifications', icone: 'pi pi-undo', desactive: !modifie.value, executer: reinitialiser }] : []),
    ...DEFINITIONS.filter(d => peut.value(d.droit)).map(d => ({
      cle: d.cle, libelle: d.libelle, icone: d.icone, danger: d.danger, executer: confirmerPuis(d),
      desactive: enCours.value || !compte.value || estMoi.value || !d.possible()
    }))
  ]);

  const optionsRoles = computed(() => roles.value.map(r => ({ valeur: r.code, libelle: r.label })));

  return { peutSaisirRole, saisie, journal, methode, modifie, actions, enregistrer, sansCompte, aDecider, aUnAcces, injoignable, optionsRoles };
}

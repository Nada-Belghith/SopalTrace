<template>
  <EcranX3 titre="Gestion des utilisateurs" :complement="selection ? `${selection.matricule} ${selection.fullName}` : ''"
           :fil="[{ libelle: 'Tous', to: { name: 'admin-dashboard' } }, { libelle: 'Administration' }, { libelle: 'Utilisateurs' }]"
           :sections="selection ? sections : []" :actions="actions" :navigation="liste.navigation.value" :enregistrement="selection?.matricule"
           @naviguer="liste.naviguer" @action="a => a.executer()">
    <template #liste>
      <ListeSelection v-model:filtres="filtres" titre="Utilisateurs" cle="matricule" :colonnes="colonnes" :lignes="liste.lignes.value"
                      :selection="selection?.matricule" :total="liste.total.value" :page="liste.page.value" :nombre-pages="liste.nombrePages.value"
                      :chargement="liste.chargement.value" :vues="vues" :vue="vueActive"
                      @selectionner="liste.selectionner" @page="liste.rechercher" @filtrer="liste.rechercher(1)" @vue="ouvrirVue">
        <template #role="{ ligne }">{{ donneAcces(ligne) ? ligne.roleLabel : ligne.roleLabel ? `Proposé : ${ligne.roleLabel}` : '—' }}</template>
        <template #windowsAccount="{ ligne }">{{ ligne.windowsAccount || '—' }}</template>
        <template #authMethod="{ ligne }">{{ donneAcces(ligne) ? METHODES_CONNEXION[ligne.authMethod]?.libelle : '—' }}</template>
        <template #status="{ ligne }">{{ STATUTS_COMPTE[ligne.status]?.libelle }}</template>
      </ListeSelection>
    </template>

    <template #etat>
      <span v-if="selection" class="inline-flex items-center px-3 py-1 rounded-full text-sm font-semibold border" :class="STATUTS_COMPTE[selection.status]?.classes" data-test="statut">
        {{ STATUTS_COMPTE[selection.status]?.libelle }}
      </span>
    </template>

    <p v-if="!selection" class="m-0 p-10 text-center text-sm text-slate-500">
      Choisissez un utilisateur dans la liste pour voir sa fiche et lui associer un profil.
    </p>
    <form v-else data-test="fiche" @submit.prevent="fiche.enregistrer">
      <SectionFiche id="general" titre="Général">
        <ChampFiche libelle="Matricule" lecture :model-value="selection.matricule" />
        <ChampFiche libelle="Nom" lecture large :model-value="selection.fullName" />
        <ChampFiche libelle="Rôle dans Sopal (ERP)" lecture :model-value="selection.jobTitle" />
        <ChampFiche libelle="E-mail" lecture large :model-value="selection.email" />
        <ChampFiche libelle="Actif dans l'ERP" lecture :model-value="selection.erpActive ? 'Oui' : 'Non'" :ton="selection.erpActive ? '' : 'alerte'" />
      </SectionFiche>

      <SectionFiche id="connexion" titre="Connexion">
        <ChampFiche libelle="Utilisateur du domaine Sopal" lecture large :model-value="selection.windowsAccount || 'Aucun'" data-test="compte-windows" />
        <ChampFiche libelle="Méthode de connexion" lecture large data-test="methode" :ton="injoignable ? 'alerte' : ''"
                    :model-value="injoignable ? 'Impossible' : methode.libelle"
                    :aide="injoignable ? 'L\'ERP ne connaît ni son compte Windows ni son e-mail : à compléter dans l\'ERP avant de lui donner accès.' : methode.explication" />
        <ChampFiche v-if="!sansCompte" libelle="Mot de passe" lecture :model-value="selection.hasPassword ? 'Défini' : 'Aucun'" />
      </SectionFiche>

      <SectionFiche id="droits" titre="Droits">
        <ChampFiche v-model="saisie.role" libelle="Profil dans SopalTrace" large obligatoire :options="optionsRoles" :disabled="estMoi || !peutSaisirRole" data-test="role"
                    :aide="estMoi ? 'Vous ne pouvez pas modifier votre propre profil.' : aUnAcces ? 'Un changement ferme ses sessions ouvertes et s\'applique aussitôt.' : ''" />
        <ChampFiche v-if="aDecider" v-model="saisie.commentaire" libelle="Commentaire (facultatif, tracé)" large maxlength="500" />
      </SectionFiche>

      <template v-if="!sansCompte">
        <SectionFiche id="suivi" titre="Suivi">
          <ChampFiche libelle="Dernière connexion" lecture :model-value="formaterDate(selection.lastLoginAt)" />
          <ChampFiche libelle="Sessions ouvertes" lecture :model-value="selection.activeSessions" />
          <ChampFiche :libelle="selection.status === 'PENDING_APPROVAL' ? 'Demandé le' : 'Créé le'" lecture :model-value="formaterDate(selection.createdAt)" />
          <ChampFiche v-if="selection.invitationExpiresAt" libelle="Lien d'activation valable jusqu'au" lecture ton="attention" :model-value="formaterDate(selection.invitationExpiresAt)" />
          <ChampFiche v-if="selection.lockoutEndsAt" libelle="Verrouillé jusqu'au" lecture ton="alerte" :model-value="formaterDate(selection.lockoutEndsAt)" />
          <template v-if="selection.reviewedBy">
            <ChampFiche :libelle="selection.status === 'REJECTED' ? 'Refusé par' : 'Accès accordé par'" lecture :model-value="selection.reviewedBy" />
            <ChampFiche libelle="Le" lecture :model-value="formaterDate(selection.reviewedAt)" />
            <ChampFiche v-if="selection.reviewComment" :libelle="selection.status === 'REJECTED' ? 'Motif' : 'Commentaire'" lecture large :model-value="selection.reviewComment" />
          </template>
        </SectionFiche>

        <SectionFiche id="journal" titre="Journal des connexions">
          <TableauFiche :colonnes="COLONNES_JOURNAL" :lignes="journal" vide="Aucun événement.">
            <template #date="{ ligne }">{{ formaterDate(ligne.date) }}</template>
            <template #action="{ ligne }">{{ ACTIONS_JOURNAL[ligne.action] || ligne.action }}</template>
          </TableauFiche>
        </SectionFiche>
      </template>
    </form>
  </EcranX3>
</template>

<script setup>
import { computed, onMounted, ref } from 'vue';
import { useRoute } from 'vue-router';
import EcranX3 from '@/components/X3/EcranX3.vue';
import ListeSelection from '@/components/X3/ListeSelection.vue';
import SectionFiche from '@/components/X3/SectionFiche.vue';
import ChampFiche from '@/components/X3/ChampFiche.vue';
import TableauFiche from '@/components/X3/TableauFiche.vue';
import { confirmer } from '@/composables/useConfirmation';
import { useAppToast } from '@/composables/useAppToast';
import { useFicheUtilisateur } from '@/composables/useFicheUtilisateur';
import { useListeSelection } from '@/composables/useListeSelection';
import adminService from '@/services/adminService';
import { useAuthStore } from '@/stores/authStore';
import { ACTIONS_JOURNAL, METHODES_CONNEXION, STATUTS_COMPTE, formaterDate } from '@/constants/comptes';

const toast = useAppToast();
const authStore = useAuthStore();
const route = useRoute();

const FILTRES_VIDES = { matricule: '', fullName: '', role: '', windowsAccount: '', authMethod: '', status: '' };
const COLONNES_JOURNAL = [
  { cle: 'date', libelle: 'Date', largeur: '13rem' },
  { cle: 'action', libelle: 'Événement', largeur: '16rem' },
  { cle: 'details', libelle: 'Détails' }
];

const roles = ref([]);
const demandesATraiter = ref(0);

const abandonnerSaisie = async () => {
  if (!fiche.modifie.value) return true;
  const { confirme } = await confirmer({
    titre: selection.value.fullName, message: 'Les modifications de cette fiche ne sont pas enregistrées. Les abandonner ?',
    danger: true, libelleConfirmer: 'Abandonner'
  });
  return confirme;
};

const liste = useListeSelection({
  charger: ({ fullName, ...criteres }) => adminService.searchUsers({ ...criteres, name: fullName }),
  cle: 'matricule',
  // Lien de l'e-mail envoyé aux administrateurs : …/habilitations?status=PENDING_APPROVAL
  filtres: { ...FILTRES_VIDES, status: STATUTS_COMPTE[route?.query?.status] ? route.query.status : '' },
  peutQuitter: abandonnerSaisie,
  surErreur: e => toast.error(e.message)
});
const { selection, filtres } = liste;

const estMoi = computed(() => !!selection.value && selection.value.matricule === authStore.user?.matricule);
const fiche = useFicheUtilisateur({
  compte: selection, roles, estMoi,
  surModifie: (compte) => { selection.value = compte; chargerReferences(); liste.rechercher(); }
});
const { peutSaisirRole, saisie, journal, methode, sansCompte, aDecider, aUnAcces, injoignable, optionsRoles } = fiche;

const donneAcces = (c) => !['NO_ACCOUNT', 'PENDING_APPROVAL', 'REJECTED'].includes(c.status);

const colonnes = computed(() => [
  { cle: 'matricule', libelle: 'Matricule', largeur: '6rem', filtre: true },
  { cle: 'fullName', libelle: 'Nom', filtre: true },
  { cle: 'role', libelle: 'Profil', etendue: true, filtre: optionsRoles.value },
  { cle: 'windowsAccount', libelle: 'Utilisateur du domaine', etendue: true, filtre: true },
  { cle: 'authMethod', libelle: 'Connexion', largeur: '15rem', etendue: true, filtre: [{ valeur: 'WINDOWS', libelle: 'Avec compte Windows' }, { valeur: 'FORM', libelle: 'Formulaire' }] },
  { cle: 'status', libelle: 'Statut', largeur: '13rem', etendue: true, filtre: Object.entries(STATUTS_COMPTE).map(([valeur, s]) => ({ valeur, libelle: s.libelle })) }
]);

const sections = computed(() => [
  { id: 'general', libelle: 'Général' }, { id: 'connexion', libelle: 'Connexion' }, { id: 'droits', libelle: 'Droits' },
  ...(sansCompte.value ? [] : [{ id: 'suivi', libelle: 'Suivi' }, { id: 'journal', libelle: 'Journal' }])
]);

const actions = computed(() => [
  ...fiche.actions.value,
  { cle: 'actualiser', libelle: 'Actualiser', icone: 'pi pi-refresh', desactive: liste.chargement.value, executer: () => { chargerReferences(); liste.rafraichir(); } }
]);

const vues = computed(() => [
  { cle: 'tous', libelle: 'Tous les utilisateurs', filtres: {} },
  { cle: 'demandes', libelle: 'Demandes à traiter', nombre: demandesATraiter.value, filtres: { status: 'PENDING_APPROVAL' } },
  { cle: 'windows', libelle: 'Avec compte Windows', filtres: { authMethod: 'WINDOWS' } },
  { cle: 'formulaire', libelle: 'Connexion par formulaire', filtres: { authMethod: 'FORM' } },
  { cle: 'sans-acces', libelle: 'Sans accès', filtres: { status: 'NO_ACCOUNT' } },
  { cle: 'desactives', libelle: 'Désactivés', filtres: { status: 'DISABLED' } }
]);
const vueActive = computed(() => vues.value.find(v =>
  Object.entries({ ...FILTRES_VIDES, ...v.filtres }).every(([cle, valeur]) => filtres[cle] === valeur))?.cle ?? null);
const ouvrirVue = (vue) => {
  Object.assign(filtres, FILTRES_VIDES, vue.filtres);
  liste.rechercher(1);
};

const chargerReferences = async () => {
  try {
    const [r, tableauDeBord] = await Promise.all([adminService.getRoles(), adminService.getDashboard()]);
    roles.value = r;
    demandesATraiter.value = tableauDeBord.pendingApprovalAccounts || 0;
  } catch (e) {
    toast.error(e.message);
  }
};

onMounted(() => { chargerReferences(); liste.rechercher(1); });
</script>

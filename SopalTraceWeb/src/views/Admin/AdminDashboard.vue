<template>
  <EcranX3 titre="Tableau de bord" complement="Administrateur" :fil="[{ libelle: 'Tous' }, { libelle: 'Administration' }]"
           :sections="SECTIONS" :actions="actions" @action="a => a.executer()">
    <SectionFiche id="comptes" titre="Comptes">
      <IndicateurFiche libelle="Comptes actifs" :valeur="d.activeAccounts" />
      <IndicateurFiche libelle="Total des comptes" :valeur="d.totalAccounts" />
      <IndicateurFiche libelle="Demandes à traiter" :valeur="d.pendingApprovalAccounts" :ton="d.pendingApprovalAccounts ? 'attention' : ''">
        <router-link v-if="d.pendingApprovalAccounts" :to="{ name: 'admin-habilitations', query: { status: 'PENDING_APPROVAL' } }" class="text-blue-700 underline">Voir les demandes</router-link>
      </IndicateurFiche>
      <IndicateurFiche libelle="Invitations en cours" :valeur="d.invitedAccounts" />
      <IndicateurFiche libelle="Verrouillés" :valeur="d.lockedAccounts" :ton="d.lockedAccounts ? 'alerte' : ''" />
      <IndicateurFiche libelle="Désactivés" :valeur="d.disabledAccounts" />
    </SectionFiche>

    <SectionFiche id="connexions" titre="Connexions">
      <IndicateurFiche libelle="Utilisateurs connectés (7 jours max.)" :valeur="d.usersWithOpenSession" />
      <IndicateurFiche libelle="Connexions (24 h)" :valeur="d.successfulLogins24h" />
      <IndicateurFiche libelle="Échecs (24 h)" :valeur="d.failedLogins24h" :ton="d.failedLogins24h ? 'alerte' : ''" />
    </SectionFiche>

    <SectionFiche id="roles" titre="Comptes par profil">
      <div v-for="r in d.usersByRole || []" :key="r.role" class="repartition">
        <span>{{ r.roleLabel }}</span><strong>{{ r.users }}</strong>
        <i><b :style="{ width: `${pourcentage(r.users)}%` }"></b></i>
      </div>
    </SectionFiche>

    <SectionFiche id="journal" titre="Journal des connexions et de l'administration">
      <ChampFiche v-model="filtreAction" libelle="Événement" large :options="evenements" @change="chargerJournal(1)" />
      <TableauFiche :colonnes="COLONNES" :lignes="journal.items" :premier-numero="(journal.page - 1) * TAILLE_JOURNAL + 1" vide="Aucun événement.">
        <template #date="{ ligne }">{{ formaterDate(ligne.date) }}</template>
        <template #fullName="{ ligne }">{{ ligne.fullName || 'Inconnu' }}</template>
        <template #action="{ ligne }"><span :class="{ 'text-red-700 font-semibold': estEchecConnexion(ligne.action) }">{{ ACTIONS_JOURNAL[ligne.action] || ligne.action }}</span></template>
      </TableauFiche>
      <div class="col-span-full flex items-center justify-end gap-3 text-slate-600">
        <span>{{ journal.total }} événement(s)</span>
        <button type="button" title="Page précédente" aria-label="Page précédente" class="text-blue-700 disabled:text-slate-300" :disabled="journal.page <= 1" @click="chargerJournal(journal.page - 1)"><i class="pi pi-chevron-circle-left"></i></button>
        <button type="button" title="Page suivante" aria-label="Page suivante" class="text-blue-700 disabled:text-slate-300" :disabled="journal.page * TAILLE_JOURNAL >= journal.total" @click="chargerJournal(journal.page + 1)"><i class="pi pi-chevron-circle-right"></i></button>
      </div>
    </SectionFiche>
  </EcranX3>
</template>

<script setup>
import { computed, onMounted, ref } from 'vue';
import { useRouter } from 'vue-router';
import EcranX3 from '@/components/X3/EcranX3.vue';
import SectionFiche from '@/components/X3/SectionFiche.vue';
import ChampFiche from '@/components/X3/ChampFiche.vue';
import IndicateurFiche from '@/components/X3/IndicateurFiche.vue';
import TableauFiche from '@/components/X3/TableauFiche.vue';
import adminService from '@/services/adminService';
import { useAppToast } from '@/composables/useAppToast';
import { ACTIONS_JOURNAL, estEchecConnexion, formaterDate } from '@/constants/comptes';

const toast = useAppToast();
const router = useRouter();
const TAILLE_JOURNAL = 15;
const TOUS = 'TOUS';
const SECTIONS = [
  { id: 'comptes', libelle: 'Comptes' }, { id: 'connexions', libelle: 'Connexions' },
  { id: 'roles', libelle: 'Profils' }, { id: 'journal', libelle: 'Journal' }
];
const COLONNES = [
  { cle: 'date', libelle: 'Date', largeur: '13rem' }, { cle: 'matricule', libelle: 'Matricule', largeur: '7rem' },
  { cle: 'fullName', libelle: 'Utilisateur', largeur: '14rem' }, { cle: 'action', libelle: 'Événement', largeur: '16rem' }, { cle: 'details', libelle: 'Détails' }
];
const evenements = [{ valeur: TOUS, libelle: 'Tous les événements' }, ...Object.entries(ACTIONS_JOURNAL).map(([valeur, libelle]) => ({ valeur, libelle }))];

const chargement = ref(false);
const d = ref({});
const journal = ref({ items: [], total: 0, page: 1 });
const filtreAction = ref(TOUS);

const pourcentage = (n) => d.value.totalAccounts ? Math.round((n / d.value.totalAccounts) * 100) : 0;

const chargerJournal = async (page = 1) => {
  try {
    journal.value = await adminService.getConnectionLog({ action: filtreAction.value === TOUS ? undefined : filtreAction.value, page, pageSize: TAILLE_JOURNAL });
  } catch (e) {
    toast.error(e.message);
  }
};

const charger = async () => {
  chargement.value = true;
  try {
    d.value = await adminService.getDashboard();
    await chargerJournal(1);
  } catch (e) {
    toast.error(e.message);
  } finally {
    chargement.value = false;
  }
};

const actions = computed(() => [
  { cle: 'utilisateurs', libelle: 'Gérer les utilisateurs', icone: 'pi pi-users', principale: true, executer: () => router.push({ name: 'admin-habilitations' }) },
  { cle: 'actualiser', libelle: 'Actualiser', icone: 'pi pi-refresh', desactive: chargement.value, executer: charger }
]);

onMounted(charger);
</script>

<style scoped>
.repartition { display: grid; grid-template-columns: 1fr auto; gap: 0.5rem 0.75rem; }
.repartition strong { font-weight: 600; font-variant-numeric: tabular-nums; color: var(--x3-titre); }
.repartition i { grid-column: 1 / -1; height: 0.5rem; border-radius: 1rem; background: var(--x3-fond); overflow: hidden; }
.repartition b { display: block; height: 100%; border-radius: 1rem; background: var(--x3-accent); }
</style>

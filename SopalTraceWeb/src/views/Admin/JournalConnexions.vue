<template>
  <EcranX3 titre="Journal des connexions" :fil="[{ libelle: 'Tous', to: '/' }, { libelle: 'Administration' }, { libelle: 'Journal des connexions' }]"
           :actions="actions" @action="a => a.executer()">
    <SectionFiche id="filtres" titre="Recherche">
      <ChampFiche v-model="filtres.from" libelle="Du" type="date" data-test="du" @change="rechercher(1)" />
      <ChampFiche v-model="filtres.to" libelle="Au" type="date" data-test="au" @change="rechercher(1)" />
      <ChampFiche v-model="filtres.matricule" libelle="Matricule ou nom" data-test="matricule" @change="rechercher(1)" />
      <ChampFiche v-model="filtres.action" libelle="Événement" :options="EVENEMENTS" data-test="evenement" @change="rechercher(1)" />
    </SectionFiche>

    <SectionFiche id="evenements" titre="Événements">
      <TableauFiche :colonnes="COLONNES" :lignes="journal.items" :premier-numero="(journal.page - 1) * TAILLE_PAGE + 1" vide="Aucun événement.">
        <template #date="{ ligne }">{{ formaterDate(ligne.date) }}</template>
        <template #fullName="{ ligne }">{{ ligne.fullName || 'Inconnu' }}</template>
        <template #action="{ ligne }"><span :class="{ 'text-red-700 font-semibold': estEchecConnexion(ligne.action) }">{{ ACTIONS_JOURNAL[ligne.action] || ligne.action }}</span></template>
      </TableauFiche>
      <div class="col-span-full flex items-center justify-end gap-3 text-slate-600">
        <span>{{ journal.total }} événement(s)</span>
        <button type="button" title="Page précédente" aria-label="Page précédente" class="text-blue-700 disabled:text-slate-300" :disabled="chargement || journal.page <= 1" @click="rechercher(journal.page - 1)"><i class="pi pi-chevron-circle-left"></i></button>
        <button type="button" title="Page suivante" aria-label="Page suivante" class="text-blue-700 disabled:text-slate-300" :disabled="chargement || journal.page * TAILLE_PAGE >= journal.total" @click="rechercher(journal.page + 1)"><i class="pi pi-chevron-circle-right"></i></button>
      </div>
    </SectionFiche>
  </EcranX3>
</template>

<script setup>
import { computed, onMounted, reactive, ref } from 'vue';
import EcranX3 from '@/components/X3/EcranX3.vue';
import SectionFiche from '@/components/X3/SectionFiche.vue';
import ChampFiche from '@/components/X3/ChampFiche.vue';
import TableauFiche from '@/components/X3/TableauFiche.vue';
import { useAppToast } from '@/composables/useAppToast';
import { ACTIONS_JOURNAL, estEchecConnexion, formaterDate } from '@/constants/comptes';
import { debutPeriode, sansVides } from '@/constants/journaux';
import journauxService from '@/services/journauxService';
import { telechargerBlob } from '@/services/rapportsService';

const TAILLE_PAGE = 50;
const TOUS = 'TOUS';
const EVENEMENTS = [{ valeur: TOUS, libelle: 'Tous les événements' }, ...Object.entries(ACTIONS_JOURNAL).map(([valeur, libelle]) => ({ valeur, libelle }))];
const COLONNES = [
  { cle: 'date', libelle: 'Date', largeur: '12rem' }, { cle: 'matricule', libelle: 'Matricule', largeur: '7rem' },
  { cle: 'fullName', libelle: 'Utilisateur', largeur: '14rem' }, { cle: 'action', libelle: 'Événement', largeur: '15rem' },
  { cle: 'details', libelle: 'Détails' }, { cle: 'ipAddress', libelle: 'Adresse IP', largeur: '9rem' }
];

const toast = useAppToast();
const filtres = reactive({ from: debutPeriode('semaine'), to: '', matricule: '', action: TOUS });
const journal = ref({ items: [], total: 0, page: 1 });
const chargement = ref(false);
const exportEnCours = ref(false);

const criteres = () => sansVides({ ...filtres, action: filtres.action === TOUS ? '' : filtres.action });

const rechercher = async (page = 1) => {
  chargement.value = true;
  try {
    journal.value = await journauxService.getConnexions({ ...criteres(), page, pageSize: TAILLE_PAGE });
  } catch (e) {
    toast.error(e.message);
  } finally {
    chargement.value = false;
  }
};

const exporter = async () => {
  exportEnCours.value = true;
  try {
    telechargerBlob(await journauxService.exporterConnexions(criteres()), 'Journal des connexions.xlsx');
  } catch (e) {
    toast.error(e.message);
  } finally {
    exportEnCours.value = false;
  }
};

const actions = computed(() => [
  { cle: 'exporter', libelle: 'Exporter la liste filtrée vers Excel', icone: 'pi pi-file-excel', desactive: exportEnCours.value || !journal.value.total, executer: exporter },
  { cle: 'actualiser', libelle: 'Actualiser', icone: 'pi pi-refresh', desactive: chargement.value, executer: () => rechercher(journal.value.page) }
]);

onMounted(() => rechercher(1));
</script>

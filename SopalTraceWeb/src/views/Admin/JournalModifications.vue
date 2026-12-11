<template>
  <EcranX3 titre="Journal des modifications" :complement="operation ? operation.nom || operation.objet : ''"
           :fil="[{ libelle: 'Tous', to: '/' }, { libelle: 'Administration' }, { libelle: 'Journal des modifications' }]"
           :sections="operation ? SECTIONS : []" :actions="actions" :navigation="liste.navigation.value" :enregistrement="operation?.id"
           @naviguer="liste.naviguer" @action="a => a.executer()">
    <template #liste>
      <ListeSelection v-model:filtres="liste.filtres" titre="Modifications" cle="id" :colonnes="colonnes" :lignes="liste.lignes.value"
                      :selection="operation?.id" :total="liste.total.value" :page="liste.page.value" :nombre-pages="liste.nombrePages.value"
                      :chargement="liste.chargement.value" :vues="PERIODES" :vue="liste.filtres.date ? null : periode"
                      @selectionner="liste.selectionner" @page="liste.rechercher" @filtrer="liste.rechercher(1)" @vue="choisirPeriode">
        <template #date="{ ligne }">{{ formaterDate(ligne.date) }}</template>
        <template #utilisateur="{ ligne }">{{ auteur(ligne) }}</template>
        <template #action="{ ligne }">{{ ACTIONS_AUDIT[ligne.action] || ligne.action }}</template>
        <template #nom="{ ligne }">{{ ligne.nom || ligne.objet }}</template>
      </ListeSelection>
    </template>

    <p v-if="!operation" class="m-0 p-10 text-center text-sm text-slate-500">
      Choisissez une ligne pour voir ce qui a changé. Le bouton « Agrandir la liste » affiche tous les filtres.
    </p>
    <template v-else>
      <SectionFiche id="operation" titre="Opération">
        <ChampFiche libelle="Date" lecture :model-value="formaterDate(operation.date)" />
        <ChampFiche libelle="Utilisateur" lecture :model-value="auteur(operation)" :aide="operation.utilisateur ? `Matricule ${operation.utilisateurId}` : ''" />
        <ChampFiche libelle="Action" lecture :model-value="ACTIONS_AUDIT[operation.action] || operation.action" :ton="TONS[operation.action]" />
        <ChampFiche libelle="Adresse IP" lecture :model-value="operation.adresseIp" />
        <ChampFiche :libelle="operation.objet" lecture large :model-value="operation.nom" />
        <ChampFiche libelle="Fonction utilisée" lecture large :model-value="operation.fonction" />
      </SectionFiche>
      <SectionFiche id="changements" titre="Ce qui a changé">
        <TableauFiche :colonnes="COLONNES_CHAMPS" :lignes="changements" :vide="detail ? 'Aucune donnée modifiée.' : 'Chargement…'">
          <template #avant="{ ligne }"><span class="avant">{{ ligne.avant }}</span></template>
          <template #apres="{ ligne }"><span class="apres">{{ ligne.apres }}</span></template>
        </TableauFiche>
        <p v-if="detail && detail.lignes.length < operation.nombreLignes" class="col-span-full m-0 text-slate-600">
          {{ detail.lignes.length }} éléments affichés sur {{ operation.nombreLignes }} : l'export Excel les contient tous.
        </p>
      </SectionFiche>
    </template>
  </EcranX3>
</template>

<script setup>
import { computed, onMounted, ref, watch } from 'vue';
import EcranX3 from '@/components/X3/EcranX3.vue';
import ListeSelection from '@/components/X3/ListeSelection.vue';
import SectionFiche from '@/components/X3/SectionFiche.vue';
import ChampFiche from '@/components/X3/ChampFiche.vue';
import TableauFiche from '@/components/X3/TableauFiche.vue';
import { useAppToast } from '@/composables/useAppToast';
import { useListeSelection } from '@/composables/useListeSelection';
import { formaterDate } from '@/constants/comptes';
import { ACTIONS_AUDIT, PERIODES, debutPeriode, sansVides } from '@/constants/journaux';
import journauxService from '@/services/journauxService';
import { telechargerBlob } from '@/services/rapportsService';

const SECTIONS = [{ id: 'operation', libelle: 'Opération' }, { id: 'changements', libelle: 'Ce qui a changé' }];
const COLONNES_CHAMPS = [
  { cle: 'element', libelle: 'Élément', largeur: '24%' }, { cle: 'action', libelle: 'Action', largeur: '9rem' },
  { cle: 'champ', libelle: 'Champ', largeur: '18%' }, { cle: 'avant', libelle: 'Avant' }, { cle: 'apres', libelle: 'Après' }
];
const TONS = { DELETE: 'alerte', REFUS: 'alerte' };

const toast = useAppToast();
const periode = ref('semaine');
const objets = ref([]);
const detail = ref(null);
const exportEnCours = ref(false);

const colonnes = computed(() => [
  { cle: 'date', libelle: 'Date', largeur: '10.5rem', filtre: 'date' },
  { cle: 'utilisateur', libelle: 'Utilisateur', filtre: true },
  { cle: 'nom', libelle: 'Enregistrement', filtre: true },
  { cle: 'action', libelle: 'Action', largeur: '11rem', etendue: true, filtre: Object.entries(ACTIONS_AUDIT).map(([valeur, libelle]) => ({ valeur, libelle })) },
  { cle: 'objet', libelle: 'Type', etendue: true, filtre: objets.value },
  { cle: 'fonction', libelle: 'Fonction', etendue: true },
  { cle: 'adresseIp', libelle: 'Adresse IP', largeur: '9rem', etendue: true }
]);

/** Un jour choisi remplace la période. */
const criteres = ({ date, nom, utilisateur, action, objet }) => sansVides({
  du: date || debutPeriode(periode.value), au: date, texte: nom, utilisateur, action, objet
});

const liste = useListeSelection({
  charger: async ({ page, pageSize, ...filtres }) => {
    const resultat = await journauxService.getModifications({ ...criteres(filtres), page, taillePage: pageSize });
    return { items: resultat.lignes, total: resultat.total, page: resultat.page };
  },
  cle: 'id', filtres: { date: '', utilisateur: '', nom: '', action: '', objet: '' }, surErreur: e => toast.error(e.message)
});
const operation = liste.selection;

const auteur = (o) => o.utilisateur || o.utilisateurId || (o.fonction === 'Tâche automatique' ? 'Application' : 'Non connecté');

/** Un champ par ligne du tableau ; l'élément n'est écrit qu'une fois. */
const changements = computed(() => (detail.value?.lignes || []).flatMap(l => {
  const element = { element: [l.objet, l.nom].filter(Boolean).join(' : '), action: ACTIONS_AUDIT[l.action] || l.action };
  return l.champs.length ? l.champs.map((c, i) => ({ ...(i ? {} : element), ...c })) : [element];
}));

watch(operation, async (choisie) => {
  detail.value = null;
  if (!choisie) return;
  try {
    const lu = await journauxService.getModification(choisie.id);
    // Une autre ligne a pu être choisie entre-temps.
    if (operation.value?.id === choisie.id) detail.value = lu;
  } catch (e) {
    toast.error(e.message);
  }
});

const choisirPeriode = ({ cle }) => {
  periode.value = cle;
  liste.filtres.date = '';
  liste.rechercher(1);
};

const exporter = async () => {
  exportEnCours.value = true;
  try {
    telechargerBlob(await journauxService.exporterModifications(criteres(liste.filtres)), 'Journal des modifications.xlsx');
  } catch (e) {
    toast.error(e.message);
  } finally {
    exportEnCours.value = false;
  }
};

const actions = computed(() => [
  { cle: 'exporter', libelle: 'Exporter la liste filtrée vers Excel', icone: 'pi pi-file-excel', desactive: exportEnCours.value || !liste.total.value, executer: exporter },
  { cle: 'actualiser', libelle: 'Actualiser', icone: 'pi pi-refresh', desactive: liste.chargement.value, executer: liste.rafraichir }
]);

onMounted(async () => {
  liste.rechercher(1);
  try {
    objets.value = await journauxService.getObjets();
  } catch (e) {
    toast.error(e.message);
  }
});
</script>

<style scoped>
.avant { color: #a01f2b; text-decoration: line-through; text-decoration-color: #e3a3aa; }
.apres { color: #17633a; font-weight: 500; }
</style>

<template>
  <div class="p-4 md:p-6 w-full space-y-4">
    <EnTetePage titre="Registre de traçabilité" complement="consultation" retour @retour="router.back()">
      <template #actions>
        <button type="button" @click="imprimer" :disabled="!registre"
                class="min-h-[44px] px-4 rounded-xl border border-slate-200 bg-white text-slate-600 hover:bg-slate-50 text-sm font-semibold cursor-pointer flex items-center disabled:opacity-50">
          <i class="pi pi-print mr-2"></i> Imprimer
        </button>
      </template>
    </EnTetePage>

    <div v-if="chargement" class="py-16 text-center text-slate-500"><i class="pi pi-spin pi-spinner text-3xl"></i></div>
    <p v-else-if="erreur" class="rounded-2xl border border-red-200 bg-red-50 p-6 text-center text-red-700 m-0">{{ erreur }}</p>

    <!-- Un seul registre par poste, commun à toutes les équipes de l'OF -->
    <article v-else-if="registre" class="feuille mx-auto bg-white text-black shadow-md">
      <table class="grille entete">
        <tbody>
          <tr>
            <td rowspan="2" class="titre">Registre de traçabilité</td>
            <th>N° OF</th><td>{{ registre.numeroOf }}</td>
            <th>Poste</th><td>{{ registre.posteCode }}</td>
          </tr>
          <tr>
            <th>Article</th><td>{{ registre.codeArticle }}</td>
            <th>Désignation</th><td>{{ registre.designationArticle }}</td>
          </tr>
        </tbody>
      </table>

      <section class="bloc">
        <table class="grille">
          <thead>
            <tr>
              <th>Date / heure</th><th class="w-10">V.</th><th>Équipe</th><th>Corps</th><th>Volant</th>
              <th v-for="c in composants" :key="c.codeArticle">{{ c.designationComposant }}</th>
              <th>Opérateur</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="l in registre.lignes" :key="l.id" :class="{ annulee: l.annulee }">
              <td class="centre">{{ formater(l.dateHeure) }}</td>
              <td class="centre">{{ l.version }}</td>
              <td class="centre">{{ l.equipe }}</td>
              <td class="centre">{{ l.corps }}</td>
              <td class="centre">{{ l.volant }}</td>
              <td v-for="c in composants" :key="c.codeArticle" class="centre">{{ lot(l, c.codeArticle) }}</td>
              <td class="centre">
                {{ l.matriculeOperateur }}
                <div v-if="l.annulee" class="motif">Annulée : {{ l.motifAnnulation }}</div>
              </td>
            </tr>
            <tr v-if="!registre.lignes.length"><td :colspan="6 + composants.length" class="vide">Aucune ligne pour le moment.</td></tr>
          </tbody>
        </table>
      </section>

      <section class="bloc">
        <h3>Validations des équipes</h3>
        <table class="grille">
          <thead><tr><th>Équipe</th><th>Date</th><th>Opérateur</th></tr></thead>
          <tbody>
            <tr v-for="(v, i) in registre.confirmations" :key="i">
              <td class="centre">{{ v.equipe }}</td><td class="centre">{{ formater(v.date) }}</td><td class="centre">{{ v.matriculeOperateur }}</td>
            </tr>
            <tr v-if="!registre.confirmations.length"><td colspan="3" class="vide">Aucune équipe n'a encore validé.</td></tr>
          </tbody>
        </table>
      </section>
    </article>
  </div>
</template>

<script setup>
/** Registre de traçabilité d'un poste en lecture seule (responsable qualité), même pendant l'OF. */
import { ref, computed, onMounted } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import EnTetePage from '@/components/Shared/EnTetePage.vue'
import apiClient from '@/services/apiClient'

const route = useRoute()
const router = useRouter()
const registre = ref(null)
const chargement = ref(true)
const erreur = ref('')

/** Colonnes des composants : ceux préparés par le magasin, puis ceux présents dans les lignes. */
const composants = computed(() => {
  const liste = [...(registre.value?.composants || [])]
  for (const l of registre.value?.lignes || [])
    for (const c of l.composants || [])
      if (c.codeArticle && !liste.some(x => x.codeArticle === c.codeArticle)) liste.push({ codeArticle: c.codeArticle, designationComposant: c.designationComposant })
  return liste
})
const lot = (ligne, code) => ligne.composants?.find(c => c.codeArticle === code)?.lotSelectionne ?? ''
const formater = (d) => d ? new Date(d).toLocaleString('fr-FR', { dateStyle: 'short', timeStyle: 'short' }) : ''
const imprimer = () => window.print()

onMounted(async () => {
  try {
    registre.value = (await apiClient.get(`/consultation/registre/${route.params.statutId}`)).data
  } catch (e) {
    erreur.value = e.message || 'Impossible de charger le registre.'
  } finally {
    chargement.value = false
  }
})
</script>

<style scoped>
.feuille { max-width: 1200px; padding: 24px; font-family: Arial, Helvetica, sans-serif; font-size: 12px; }
.grille { width: 100%; border-collapse: collapse; }
.grille th, .grille td { border: 1px solid #000; padding: 4px 6px; vertical-align: middle; }
.grille thead th { background: #d9d9d9; font-weight: 700; text-align: center; }
.entete th { background: #f2f2f2; text-align: left; width: 110px; }
.entete .titre { font-size: 15px; font-weight: 700; text-align: center; width: 30%; }
.bloc { margin-top: 16px; }
.bloc h3 { margin: 0 0 4px; font-size: 13px; font-weight: 700; text-transform: uppercase; }
.centre { text-align: center; }
tr.annulee td { text-decoration: line-through; color: #9ca3af; }
.motif { text-decoration: none; font-size: 10px; font-style: italic; }
.vide { text-align: center; color: #6b7280; font-style: italic; }
@media print { .feuille { box-shadow: none; max-width: none; padding: 0; } }
</style>

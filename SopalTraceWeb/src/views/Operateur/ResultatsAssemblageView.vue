<template>
  <div class="p-4 md:p-6 w-full space-y-4">
    <EnTetePage titre="Résultats d'assemblage" complement="consultation" retour @retour="router.back()">
      <template #actions>
        <button type="button" @click="imprimer" :disabled="!donnees"
                class="min-h-[44px] px-4 rounded-xl border border-slate-200 bg-white text-slate-600 hover:bg-slate-50 text-sm font-semibold cursor-pointer flex items-center disabled:opacity-50">
          <i class="pi pi-print mr-2"></i> Imprimer
        </button>
      </template>
    </EnTetePage>

    <div v-if="chargement" class="py-16 text-center text-slate-500"><i class="pi pi-spin pi-spinner text-3xl"></i></div>
    <p v-else-if="erreur" class="rounded-2xl border border-red-200 bg-red-50 p-6 text-center text-red-700 m-0">{{ erreur }}</p>

    <!-- Feuille : même disposition que la fiche PDF -->
    <article v-else-if="donnees" class="feuille mx-auto bg-white text-black shadow-md">
      <table class="grille entete">
        <tbody>
          <tr>
            <td rowspan="2" class="titre">Résultats du contrôle en cours de fabrication — Assemblage</td>
            <th>Date</th><td>{{ c.Date }}</td>
            <th>Équipe</th><td>{{ c.Equipe }}</td>
          </tr>
          <tr>
            <th>Atelier</th><td>{{ c.Atelier }}</td>
            <th>Poste</th><td>{{ c.Poste }}<span v-if="c.DesignationPoste"> — {{ c.DesignationPoste }}</span></td>
          </tr>
          <tr>
            <th>Article</th><td>{{ c.CodeArticle }}</td>
            <th>Désignation</th><td colspan="2">{{ c.DesignationArticle }}</td>
          </tr>
          <tr>
            <th>N° OF</th><td>{{ c.NumeroOf }}</td>
            <th>Plan appliqué</th><td colspan="2">{{ c.NomDocument }}</td>
          </tr>
        </tbody>
      </table>

      <!-- Contrôles de lot : première pièce, réglages, 100 %, dernière pièce -->
      <section v-for="(s, i) in donnees.sections" :key="i" class="bloc">
        <h3>{{ s.champs.Numero }}. {{ s.champs.Libelle }}</h3>
        <table class="grille">
          <thead>
            <tr>
              <th class="w-8">N°</th><th>Caractéristique contrôlée</th><th class="w-10">C</th><th class="w-10">NC</th>
              <th>Non-conformité</th><th>Actions de correction</th><th class="w-24">Approbation</th><th class="w-16">Heure</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="(l, j) in s.lignes" :key="j" :class="{ nc: l.NonConforme }">
              <td class="centre">{{ l.Numero }}</td><td>{{ l.Caracteristique }}</td>
              <td class="centre">{{ l.Conforme }}</td><td class="centre">{{ l.NonConforme }}</td>
              <td>{{ l.Nc }}</td><td>{{ l.Actions }}</td><td class="centre">{{ l.Approbation }}</td><td class="centre">{{ l.Heure }}</td>
            </tr>
          </tbody>
        </table>
      </section>
      <p v-if="!donnees.sections.length" class="vide">Aucun contrôle de lot saisi.</p>

      <!-- Contrôles de production (ISO 2859-1) : une ligne par tranche horaire, de 6 h à 6 h -->
      <section class="bloc">
        <h3>{{ c.TitreProduction }}</h3>
        <table class="grille">
          <thead>
            <tr>
              <th class="w-24">Tranche</th><th class="w-10">C</th><th class="w-10">NC</th>
              <th>Non-conformité</th><th>Actions de correction</th><th class="w-24">Approbation</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="h in heures" :key="h" :class="{ nc: c[`${h}.NonConforme`], vide: !c[`${h}.Conforme`] && !c[`${h}.NonConforme`] }">
              <td class="centre">{{ c[`${h}.Libelle`] }}</td>
              <td class="centre">{{ c[`${h}.Conforme`] }}</td><td class="centre">{{ c[`${h}.NonConforme`] }}</td>
              <td>{{ c[`${h}.Nc`] }}</td><td>{{ c[`${h}.Actions`] }}</td><td class="centre">{{ c[`${h}.Approbation`] }}</td>
            </tr>
          </tbody>
        </table>
      </section>

      <footer class="pied">{{ [c.CodeFormulaire, c.VersionFormulaire].filter(Boolean).join('.') }}</footer>
    </article>
  </div>
</template>

<script setup>
import { ref, computed, onMounted } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import EnTetePage from '@/components/Shared/EnTetePage.vue'
import execAssemblageService from '@/services/execAssemblageService'

const route = useRoute()
const router = useRouter()

const donnees = ref(null)
const chargement = ref(true)
const erreur = ref('')
const c = computed(() => donnees.value?.champs ?? {})

/** Journée de production de 6 h à 6 h, comme sur la fiche. */
const heures = Array.from({ length: 24 }, (_, i) => `Heure${String((i + 6) % 24).padStart(2, '0')}`)

const imprimer = () => window.print()

onMounted(async () => {
  try {
    donnees.value = (await execAssemblageService.getResultatsAssemblage(route.params.statutId)).data
  } catch (e) {
    erreur.value = e.message || 'Impossible de charger les résultats.'
  } finally {
    chargement.value = false
  }
})
</script>

<style scoped>
.feuille { max-width: 1100px; padding: 24px; font-family: Arial, Helvetica, sans-serif; font-size: 12px; }
.grille { width: 100%; border-collapse: collapse; }
.grille th, .grille td { border: 1px solid #000; padding: 4px 6px; vertical-align: middle; }
.grille thead th { background: #d9d9d9; font-weight: 700; text-align: center; }
.entete th { background: #f2f2f2; text-align: left; width: 110px; }
.entete .titre { font-size: 15px; font-weight: 700; text-align: center; width: 30%; }
.bloc { margin-top: 16px; }
.bloc h3 { margin: 0 0 4px; font-size: 13px; font-weight: 700; text-transform: uppercase; }
.centre { text-align: center; }
tr.nc td { background: #fde2e2; }
tr.vide td { color: #9ca3af; }
.vide { margin: 12px 0 0; color: #6b7280; font-style: italic; }
.pied { margin-top: 16px; text-align: right; font-size: 10px; color: #444; }
@media print {
  .feuille { box-shadow: none; max-width: none; padding: 0; }
}
</style>

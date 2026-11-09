<template>
  <div class="mb-10">
    <div class="flex flex-col sm:flex-row sm:items-center justify-between mb-4 gap-3">
      <h3 class="text-[11px] font-black text-slate-500 uppercase tracking-widest">1. Informations générales</h3>
      <div class="flex items-center gap-3">
        <slot name="actions"></slot>
      </div>
    </div>
    <!-- RÉF. FORMULAIRE (obligatoire) : elle fixe famille, article et poste -->
    <div v-if="!isEditMode" class="bg-blue-50 border border-blue-100 p-4 rounded-xl flex flex-col md:flex-row gap-4 mb-6 shadow-inner">
      <div class="flex items-center text-blue-800 font-black tracking-widest text-xs min-w-[150px]">
        <i class="pi pi-file-import mr-2 text-lg text-blue-600"></i> RÉF. FORMULAIRE *
      </div>
      <div class="flex-1 flex gap-4 items-center relative">
        <select
          v-model="refFormulaireSelected"
          :disabled="isReadOnly"
          class="w-full md:w-1/2 rounded-lg px-4 py-2 text-sm font-bold shadow-sm focus:ring-2 focus:ring-blue-400 outline-none transition-shadow bg-white border border-blue-200 text-blue-900 cursor-pointer">
          <option value="">-- Choisir un formulaire générique --</option>
          <option v-for="ref in formulairesReferences" :key="ref.id" :value="ref.id">
            {{ ref.codeReference }} - {{ ref.designation }}
          </option>
        </select>
        <span class="text-xs font-bold text-blue-500 italic hidden md:block">
          Famille, article et poste sont remplis d'après le formulaire choisi.
        </span>
      </div>
    </div>

    <!-- Champ d'application du formulaire : seuls les champs renseignés sont affichés -->
    <div class="grid grid-cols-1 md:grid-cols-5 gap-4">
      <div v-if="store.entete.familleProduitCode">
        <label class="block text-[10px] font-bold text-slate-700 uppercase mb-1.5">Famille</label>
        <ChampFixe :valeur="store.entete.familleProduitCode" />
      </div>

      <!-- Toujours l'assemblage (seule opération des articles PF et PISTON) -->
      <div>
        <label class="block text-[10px] font-bold text-slate-700 uppercase mb-1.5">Opération</label>
        <ChampFixe :valeur="libelleOperation" />
      </div>

      <div v-if="store.entete.natureComposantCode">
        <label class="block text-[10px] font-bold text-slate-700 uppercase mb-1.5">Article</label>
        <ChampFixe :valeur="libelleArticle" />
      </div>

      <div v-if="store.entete.posteCode">
        <label class="block text-[10px] font-bold text-slate-700 uppercase mb-1.5">Poste</label>
        <ChampFixe :valeur="libellePoste" />
      </div>

      <div>
        <label class="block text-[10px] font-bold text-slate-700 uppercase mb-1.5">Libellé du plan *</label>
        <input
          v-model="store.entete.libelle"
          type="text"
          placeholder="Ex: Modèle Standard Corps..."
          :disabled="isEditMode || isReadOnly"
          :class="['w-full rounded px-3 py-2 text-sm font-semibold outline-none focus:border-blue-500 transition-shadow', (isEditMode || isReadOnly) ? 'bg-slate-100 border-slate-200 text-slate-500 cursor-not-allowed' : 'bg-white border border-slate-300 text-slate-800']">
      </div>
    </div>
  </div>
</template>

<script setup>
import { computed, watch, ref } from 'vue';
import { useAssPlanStore } from '@/stores/assPlanStore';
import { useReferentielStore } from '@/stores/referentielStore';
import ChampFixe from '@/components/Shared/ChampFixe.vue';

const store = useAssPlanStore();
const refStore = useReferentielStore();

const props = defineProps({
  isEditMode: {
    type: Boolean,
    default: false
  },
  isReadOnly: {
    type: Boolean,
    default: false
  }
});

const formulairesReferences = computed(() => refStore.formulairesReferencesByRole['EN_COURS_DE_ASSEMBLAGE'] || []);
const refFormulaireSelected = ref('');

watch(refFormulaireSelected, (newRefId) => {
  const refObj = formulairesReferences.value.find(r => r.id === newRefId);

  // Champ d'application du formulaire (référentiel) : une famille désigne un plan de produit fini, sans famille sa
  // nature (ex. PISTON). Sans formulaire, rien n'est renseigné.
  store.entete.familleProduitCode = refObj?.familleProduitFiniCode || '';
  store.entete.natureComposantCode = refObj ? (refObj.familleProduitFiniCode ? 'PF' : (refObj.natureArticleCode || '')) : '';
  store.entete.posteCode = refObj?.posteCode || '';
  store.entete.refFormulaireCodeReference = refObj?.codeReference || '';

  if (refObj?.configurationStructureJson) {
    try {
      store.entete.configurationColonnes = typeof refObj.configurationStructureJson === 'string'
        ? JSON.parse(refObj.configurationStructureJson)
        : refObj.configurationStructureJson;
    } catch (e) {
      console.error("Erreur parsing configuration colonnes:", e);
      store.entete.configurationColonnes = [];
    }
  } else {
    store.entete.configurationColonnes = [];
  }
});

// Un plan d'assemblage porte toujours l'opération d'assemblage (seule opération des articles PF et PISTON).
const OPERATION_ASSEMBLAGE = 'ASS';
watch(() => store.entete.operationCode, (code) => {
  if (!code) store.entete.operationCode = OPERATION_ASSEMBLAGE;
}, { immediate: true });

// Libellés des valeurs affichées.
const libelleOperation = computed(() => {
  const op = (refStore.operations || []).find(o => o.code === store.entete.operationCode);
  return op ? `${op.code} - ${op.libelle}` : store.entete.operationCode;
});
const libelleArticle = computed(() =>
  (refStore.naturesComposant || []).find(n => n.code === store.entete.natureComposantCode)?.libelle || store.entete.natureComposantCode);
const libellePoste = computed(() => {
  const poste = (refStore.postes || []).find(p => (p.code || p.codePoste) === store.entete.posteCode);
  return poste?.libelle || poste?.designation || store.entete.posteCode;
});

// Auto-remplissage du code modèle
watch(() => store.codeModeleAuto, (newVal, oldVal) => {
  if (!props.isEditMode && (!store.entete.code || store.entete.code === oldVal)) {
    store.entete.code = newVal;
  }
}, { immediate: true });
</script>

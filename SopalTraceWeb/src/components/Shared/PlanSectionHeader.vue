<template>
  <tr class="bg-[#f1f5f9] border-t-4 border-slate-300">
    <td colspan="100" class="p-3 px-4 relative">
      <div class="flex flex-col gap-3 pr-40">

        <!-- LIGNE D'INPUTS -->
        <div class="flex items-center gap-3">
          <span class="bg-blue-50 text-blue-600 text-[10px] font-black px-2 py-1.5 rounded border border-blue-100 uppercase tracking-widest shrink-0 shadow-sm">
              {{ label }} {{ index + 1 }}
          </span>

          <select v-model="localSection.typeSectionId" @change="verifierVariables" :disabled="isReadOnly" class="w-48 bg-white border border-slate-300 rounded-lg px-2 py-1.5 text-xs font-bold text-slate-800 outline-none focus:border-blue-500 shadow-sm cursor-pointer disabled:bg-slate-100 disabled:text-slate-500 disabled:cursor-not-allowed">
            <option value="" disabled>--{{ defaultTitle }}--</option>
            <option v-for="ts in typesProposes" :key="ts.id || ts.Id" :value="ts.id || ts.Id">{{ titreType(ts, { produitFini }) }}</option>
          </select>

          <input v-if="!localSection.typeSectionId" v-model="localSection.nom"
                 @input="verifierVariables"
                 :disabled="isReadOnly"
                 type="text"
                 placeholder="Titre de la section..."
                 class="w-48 bg-white border border-slate-300 rounded-lg px-2 py-1.5 text-xs font-bold text-slate-800 outline-none focus:border-blue-500 shadow-sm disabled:bg-slate-100 disabled:text-slate-500 disabled:cursor-not-allowed animate-in fade-in slide-in-from-left-2" />

          <select v-model="localSection.modeFreq" @change="handleModeFreqChange" :disabled="isReadOnly" class="bg-slate-100 border border-slate-300 rounded-lg px-2 py-1.5 text-[11px] font-bold text-slate-600 outline-none cursor-pointer disabled:text-slate-500 disabled:cursor-not-allowed">
            <option value="SANS">Sans périodicité</option>
            <option value="VARIABLE">➕ Périodicité</option>
          </select>

          <!-- SI VARIABLE -->
          <div v-if="localSection.modeFreq === 'VARIABLE'" class="flex items-center gap-2 animate-in fade-in slide-in-from-left-4 bg-white border border-slate-300 rounded-lg p-1 shadow-sm px-2" :class="{ 'bg-slate-100 border-slate-200': isReadOnly }">
              <template v-if="est100Pourcent">
                <div class="flex items-center gap-2 py-0.5 px-1">
                  <span class="bg-blue-600 text-white text-[10px] font-black px-2 py-1 rounded shadow-sm flex items-center gap-1">
                    <i class="pi pi-check-circle text-[9px]"></i>
                    100% DES PIÈCES
                  </span>
                  <button @click="switchToVariableManual"
                          v-if="!isReadOnly"
                          type="button"
                          class="text-slate-400 hover:text-blue-500 transition-colors ml-1 p-1 hover:bg-slate-50 rounded disabled:opacity-30 disabled:cursor-not-allowed"
                          title="Passer en saisie manuelle">
                    <i class="pi pi-pencil text-[10px]"></i>
                  </button>
                </div>
              </template>
              <template v-else>
                  <input type="number" v-model.number="localSection.freqNum" @change="verifierVariables" :disabled="isReadOnly" min="1" max="1000" class="w-12 text-blue-700 font-black text-center rounded px-1 py-1 outline-none focus:ring-1 focus:ring-blue-500 text-xs disabled:text-slate-500 disabled:cursor-not-allowed" :class="isReadOnly ? 'bg-slate-100' : 'bg-slate-100'" />
                  <span class="text-[10px] font-bold text-slate-500 uppercase">Pièce(s)</span>

                  <select v-model="localSection.typeVariable" @change="verifierVariables" :disabled="isReadOnly" class="bg-transparent text-slate-700 font-bold outline-none cursor-pointer text-xs ml-1 border-l border-slate-200 pl-2 disabled:text-slate-400 disabled:cursor-not-allowed">
                    <option value="HEURE">/ Heure(s)</option>
                    <option value="SERIE">par Série</option>
                    <option value="ECHANTILLON">Échantillons</option>
                  </select>

                  <template v-if="localSection.typeVariable === 'HEURE'">
                      <span class="text-[9px] font-bold text-slate-400 uppercase ml-1">Toutes les</span>
                      <input type="number" v-model.number="localSection.freqHours" @change="verifierVariables" :disabled="isReadOnly" min="1" class="w-10 text-blue-700 font-black text-center rounded px-1 py-1 text-xs border border-slate-200 disabled:text-slate-500 disabled:cursor-not-allowed" :class="isReadOnly ? 'bg-slate-100' : 'bg-slate-100'" />
                      <span class="text-[9px] font-bold text-slate-400 uppercase">H</span>
                  </template>

                  <!-- BOUTON RACCOURCI 100% -->
                  <button @click="set100Pourcent"
                          v-if="!isReadOnly"
                          type="button"
                          class="flex items-center ml-2 pl-2 border-l border-slate-200 transition-all hover:scale-110 active:scale-95 text-slate-300 hover:text-blue-400"
                          title="Appliquer 100% (100% des pièces/h)">
                    <span class="font-black text-[11px]">100%</span>
                  </button>
              </template>
          </div>

        </div>

        <!-- BARRE D'APERÇU -->
        <div class="w-full border text-[11px] font-black tracking-widest rounded px-3 py-2 flex items-center shadow-inner transition-colors bg-white border-slate-200 text-slate-700">
            <span class="text-blue-500 mr-2 uppercase">Aperçu :</span> {{ apercu }}
        </div>
      </div>

      <!-- BOUTONS DE DROITE -->
      <div class="flex items-center gap-4 absolute right-4 top-1/2 -translate-y-1/2">
        <button v-if="!isReadOnly && !hideAddLigne" @click="$emit('add-ligne')" class="text-blue-600 text-[11px] font-black uppercase tracking-widest hover:text-blue-800 flex items-center gap-1 transition-colors">
          <i class="pi pi-plus"></i> Ajouter ligne
        </button>
        <button v-if="!isReadOnly && !hideRemove" @click="$emit('remove')" class="text-slate-400 hover:text-red-600 transition-colors ml-2" title="Supprimer la section">
          <i class="pi pi-times-circle text-base"></i>
        </button>
      </div>
    </td>
  </tr>
</template>

<script setup>
import { ref, watch, computed, onMounted } from 'vue';
import { eqId, findTypeSection, normalizeTypeSectionId, titreSection, titreType, typeProposeDans } from '@/utils/sectionTitleUtils';

function stableStringify(obj) {
  if (obj === undefined) return undefined;
  if (obj === null || typeof obj !== 'object') return JSON.stringify(obj);
  if (Array.isArray(obj)) return '[' + obj.map(stableStringify).join(',') + ']';
  const keys = Object.keys(obj).sort();
  return '{' + keys.map(k => JSON.stringify(k) + ':' + stableStringify(obj[k])).join(',') + '}';
}

const props = defineProps({
  section: { type: Object, required: true },
  index: { type: Number, required: true },
  colspan: { type: Number, default: 8 },
  label: { type: String, default: 'SEC' },
  defaultTitle: { type: String, default: 'Caractéristiques à contrôler' },
  hideAddLigne: { type: Boolean, default: false },
  hideRemove: { type: Boolean, default: false },
  isReadOnly: { type: Boolean, default: false },
  typesSection: { type: Array, default: () => [] },
  periodicites: { type: Array, default: () => [] },
  /** Plan de produit fini : titres propres des types de section (TypeSection.LibelleProduitFini). */
  produitFini: { type: Boolean, default: false }
});

const emit = defineEmits(['add-ligne', 'remove', 'update:section']);

const localSection = ref({ ...props.section });
const isSyncingFromParent = ref(false);

watch(() => props.section, (newSection) => {
  if (!newSection) return;
  // Only sync from parent if the section data actually changed
  if (stableStringify(newSection) !== stableStringify(localSection.value)) {
    isSyncingFromParent.value = true;
    localSection.value = JSON.parse(JSON.stringify(newSection));

    if (localSection.value.typeSectionId) {
      localSection.value.typeSectionId = normalizeTypeSectionId(
        localSection.value.typeSectionId,
        props.typesSection
      );
    }

    // Auto-populate 'nom' from 'libelleSection' for custom sections
    if (!localSection.value.typeSectionId && !localSection.value.nom && localSection.value.libelleSection) {
      localSection.value.nom = localSection.value.libelleSection;
    }

    setTimeout(() => { isSyncingFromParent.value = false; }, 0);
  }
}, { deep: true, immediate: true });

onMounted(() => {
  verifierVariables(false);
});

watch(() => props.typesSection, (newTypes) => {
  if (newTypes?.length && localSection.value.typeSectionId) {
    localSection.value.typeSectionId = normalizeTypeSectionId(
      localSection.value.typeSectionId,
      newTypes
    );
    verifierVariables(false);
  }
}, { deep: true });

watch(localSection, (newVal) => {
  if (isSyncingFromParent.value) return;
  emit('update:section', newVal);
}, { deep: true });

// --- PROPRIÉTÉS CALCULÉES (Logique Métier Unifiée) ---

const est100Pourcent = computed(() => {
  const typeSec = findTypeSection(props.typesSection, localSection.value.typeSectionId);
  if (typeSec && (typeSec.libelle || typeSec.Libelle || '').toUpperCase().includes('100%')) return true;

  const libFreq = (localSection.value.frequenceLibelle || '').toLowerCase();
  if (libFreq.includes('100%')) return true;

  if (localSection.value.periodiciteId) {
    const p = (props.periodicites || []).find(per => {
      const perId = per.id || per.Id;
      return perId && typeof perId === 'string' && typeof localSection.value.periodiciteId === 'string' && perId.toLowerCase() === localSection.value.periodiciteId.toLowerCase();
    });
    if (p && (p.libelle || p.Libelle || '').toLowerCase().includes('100%')) return true;
  }

  return localSection.value.freqNum === 100 &&
         localSection.value.typeVariable === 'HEURE' &&
         (localSection.value.freqHours === 1 || !localSection.value.freqHours);
});

const frequenceCalculee = computed(() => {
  if (localSection.value.modeFreq === 'VARIABLE') {
    if (est100Pourcent.value) {
      const period100 = (props.periodicites || []).find(p => p.nbrPieces === 100 && p.unite === 'HEURE');
      return period100 ? period100.libelle : "100% des pièces/h";
    }

    const freqNum = localSection.value.freqNum || 0;
    if (freqNum === 0 && localSection.value.frequenceLibelle) {
      return localSection.value.frequenceLibelle;
    }

    const sP = freqNum > 1 ? 's' : '';
    if (localSection.value.typeVariable === 'HEURE') {
      const h = localSection.value.freqHours || 1;
      const sH = h > 1 ? 's' : '';
      return h === 1 ? `${freqNum || 1} pièce${sP} / heure` : `${freqNum || 1} pièce${sP} / ${h} heure${sH}`;
    }
    if (localSection.value.typeVariable === 'ECHANTILLON') {
      return `${freqNum || 1} échantillon${sP}`;
    }
    return `une série de ${freqNum || 1} pièces`;
  }

  if (localSection.value.periodiciteId) {
    const period = (props.periodicites || []).find(p => {
      const pId = p.id || p.Id;
      return pId && typeof pId === 'string' && typeof localSection.value.periodiciteId === 'string' && pId.toLowerCase() === localSection.value.periodiciteId.toLowerCase();
    });
    if (period) return period.libelle || period.Libelle;
  }

  return "";
});

// Règle unique du titre (utils/sectionTitleUtils.js → titreSection, identique à l'enregistrement côté serveur).
// Types proposés pour ce document (le type déjà choisi reste affiché, même s'il n'est plus proposé).
const typesProposes = computed(() => (props.typesSection || []).filter(ts =>
  typeProposeDans(ts, { produitFini: props.produitFini }) || eqId(ts.id || ts.Id, localSection.value.typeSectionId)));
const libelleSectionComplet = computed(() =>
  titreSection(localSection.value, props.typesSection, props.periodicites, { produitFini: props.produitFini }));

const apercu = computed(() => libelleSectionComplet.value);

// --- ACTIONS & ÉVÉNEMENTS ---

const verifierVariables = (isUserAction = true) => {
  // If called from an event (like @change or @input), isUserAction is the Event object, which is truthy
  if (isUserAction) {
    localSection.value.isFromDb = false;
    // Saisie manuelle : la périodicité est recalculée à partir des valeurs saisies.
    localSection.value.periodiciteId = null;
    if (localSection.value.modeFreq === 'SANS') {
        localSection.value.frequenceLibelle = null;
    }
  }

  if (localSection.value.isFromDb) return;

  localSection.value.libelleSection = libelleSectionComplet.value;
  localSection.value.frequenceLibelle = frequenceCalculee.value;
};

const handleModeFreqChange = () => {
  if (localSection.value.modeFreq === 'VARIABLE') {
    if (!localSection.value.freqNum) localSection.value.freqNum = 1;
    if (!localSection.value.typeVariable) localSection.value.typeVariable = 'HEURE';
    if (!localSection.value.freqHours) localSection.value.freqHours = 1;
  } else if (localSection.value.modeFreq === 'SANS') {
    localSection.value.periodiciteId = null;
    localSection.value.frequenceLibelle = null;
  }
  verifierVariables();
};

watch(() => localSection.value.typeSectionId, (newId) => {
  if (newId === 'custom') {
    localSection.value.typeSectionId = null;
    localSection.value.sectionType = 'CUSTOM';
    return;
  }
  const typeSec = findTypeSection(props.typesSection, newId);
  const typeSecLibelle = typeSec ? (typeSec.libelle || typeSec.Libelle || '') : '';
  const typeSecCode = typeSec ? (typeSec.code || typeSec.Code || typeSecLibelle) : '';

  // Clear stored nom & libelleSection so aperçu updates to the new section type title
  localSection.value.nom = '';
  localSection.value.libelleSection = '';
  if (typeSecCode) {
    localSection.value.sectionType = typeSecCode;
  }

  if (typeSecLibelle.toUpperCase().includes('100%')) {
    localSection.value.modeFreq = 'VARIABLE';
    localSection.value.freqNum = 100;
    localSection.value.typeVariable = 'HEURE';
    localSection.value.freqHours = 1;
  }
  verifierVariables();
});

const set100Pourcent = () => {
  if (props.isReadOnly) return;
  localSection.value.modeFreq = 'VARIABLE';
  localSection.value.freqNum = 100;
  localSection.value.typeVariable = 'HEURE';
  localSection.value.freqHours = 1;
  verifierVariables();
};

const switchToVariableManual = () => {
  if (props.isReadOnly) return;
  localSection.value.modeFreq = 'VARIABLE';
  localSection.value.freqNum = 2;
  localSection.value.typeVariable = 'HEURE';
  localSection.value.freqHours = 1;

  localSection.value.frequenceLibelle = "";
  localSection.value.periodiciteId = null;

  verifierVariables();
};
</script>

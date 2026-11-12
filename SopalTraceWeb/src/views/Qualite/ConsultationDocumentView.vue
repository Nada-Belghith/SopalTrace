<template>
  <div class="w-full">
    <!-- Impression avec le modèle rattaché au document ; sans modèle, le serveur le dit au clic -->
    <div class="bg-white border-b border-slate-200 px-4 md:px-6 py-3 flex flex-wrap items-center gap-3">
      <span class="text-sm font-bold text-slate-700 mr-auto">
        <i class="pi pi-eye mr-2 text-slate-400"></i>Consultation
        <span class="font-normal text-slate-500">· réponses des opérateurs, mises à jour à chaque ouverture</span>
      </span>
      <ActionsDocument :source="source" />
    </div>
    <component :is="ecran" />
  </div>
</template>

<script setup>
/**
 * Responsable qualité : un document rempli par les opérateurs, affiché avec le même écran qu'eux (lecture seule),
 * et ses actions d'impression avec le modèle rattaché (modèle absent : message au clic, jamais sur la carte).
 */
import { computed, defineAsyncComponent } from 'vue'
import { useRoute } from 'vue-router'
import ActionsDocument from '@/components/Qualite/ActionsDocument.vue'

const route = useRoute()

const ECRANS = {
  PLAN_ASS: () => import('@/views/Operateur/ResultatsAssemblageView.vue'),
  REGISTRE_TRACA: () => import('@/views/Qualite/RegistreConsultationView.vue'),
  VERIF_MACHINE: () => import('@/components/Operateur/OperateurVerifMachineExec.vue'),
  ECHANTILLONNAGE: () => import('@/views/Operateur/ExecEchantillonnageView.vue'),
  RESULTAT_CONTROLE_POSTE: () => import('@/views/Operateur/ExecRcPosteView.vue')
}

const ecran = computed(() => defineAsyncComponent(ECRANS[route.params.type]))
const source = computed(() => ({ execControleDocumentStatutId: route.params.statutId, nom: route.query.nom || route.params.type }))
</script>

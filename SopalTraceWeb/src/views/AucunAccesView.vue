<template>
  <div class="mx-auto mt-16 max-w-xl p-8 bg-white border border-slate-200 rounded-2xl text-center" data-test="aucun-acces">
    <i class="pi pi-lock text-4xl text-slate-400" aria-hidden="true"></i>
    <h1 class="mt-4 text-2xl font-semibold text-slate-800">{{ droitsStore.erreur ? 'Vos droits n\'ont pas pu être lus' : 'Aucun accès pour le moment' }}</h1>
    <p class="mt-2 text-lg text-slate-600">{{ droitsStore.erreur || 'Votre profil n\'a aucun droit dans SopalTrace. Demandez à l\'administrateur de lui en donner.' }}</p>
    <button type="button" class="mt-6 px-6 py-3 rounded-lg bg-blue-600 hover:bg-blue-700 text-white text-lg font-semibold" @click="reessayer">Réessayer</button>
  </div>
</template>

<script setup>
import { useDroitsStore } from '@/stores/droitsStore';

/** Page « / » : affichée seulement quand aucun droit n'ouvre de page (voir router/index.js). */
const droitsStore = useDroitsStore();
const reessayer = () => window.location.reload();
</script>

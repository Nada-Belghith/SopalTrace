<script setup>
/** Valeur imposée (formulaire choisi, document existant) : affichée comme un champ rempli plutôt qu'une liste grisée. */
defineProps({
  valeur: { type: String, default: '' },
  vide: { type: String, default: '—' }
})
</script>

<template>
  <input type="text" readonly tabindex="-1" :value="valeur || vide"
         class="w-full rounded-lg px-3 py-2 text-sm font-semibold bg-white border border-slate-300 text-slate-800 outline-none cursor-default" />
</template>

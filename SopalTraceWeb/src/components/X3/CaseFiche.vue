<template>
  <label class="case" :class="{ bloquee: disabled, large }">
    <input v-model="valeur" type="checkbox" :indeterminate="partiel" :disabled="disabled" v-bind="$attrs" />
    <span>{{ libelle }}<small v-if="aide">{{ aide }}</small></span>
  </label>
</template>

<script setup>
/**
 * Case à cocher d'une fiche, rangée en colonnes comme les <ChampFiche>. partiel : case « Tout » dont une partie seulement
 * est cochée. Les autres attributs (data-test…) vont à la case.
 */
defineOptions({ inheritAttrs: false });
defineProps({
  libelle: { type: String, required: true },
  aide: { type: String, default: '' },
  partiel: { type: Boolean, default: false },
  /** Sur toute la largeur de la section. */
  large: { type: Boolean, default: false },
  disabled: { type: Boolean, default: false }
});
const valeur = defineModel({ type: Boolean, default: false });
</script>

<style scoped>
.case { display: flex; margin-block: -0.5rem; align-items: flex-start; gap: 0.875rem; padding: 0.625rem 0.75rem; border-radius: var(--x3-rayon-petit); color: var(--x3-titre); line-height: 1.5rem; cursor: pointer; }
.case.large { grid-column: 1 / -1; }
.case:hover:not(.bloquee) { background: var(--x3-survol); }
.case.bloquee { cursor: default; }
input { flex: none; width: 1.5rem; height: 1.5rem; margin: 0; accent-color: var(--x3-accent); cursor: inherit; }
input:focus-visible { outline: 2px solid var(--x3-accent); outline-offset: 2px; }
small { display: block; font-size: 1.0625rem; color: var(--x3-discret); }
</style>

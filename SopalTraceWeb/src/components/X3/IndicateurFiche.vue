<template>
  <div class="indicateur" :class="ton">
    <span class="libelle">{{ libelle }}</span>
    <strong>{{ valeur ?? '—' }}</strong>
    <span v-if="$slots.default" class="aide"><slot /></span>
  </div>
</template>

<script setup>
/** Chiffre clé d'un tableau de bord. */
defineProps({
  libelle: { type: String, required: true },
  valeur: { type: [String, Number], default: null },
  /** 'alerte' ou 'attention' pour faire ressortir la valeur. */
  ton: { type: String, default: '' }
});
</script>

<style scoped>
.indicateur { display: flex; flex-direction: column; gap: 0.125rem; min-width: 0; }
.libelle { font-size: 1.0625rem; color: var(--x3-discret); }
strong { font-size: 2.5rem; font-weight: 600; line-height: 1.2; letter-spacing: -0.02em; font-variant-numeric: tabular-nums; color: var(--x3-titre); }
.alerte strong { color: var(--x3-danger); }
.attention strong { color: #8a5800; }
.aide { font-size: 1.0625rem; }
</style>

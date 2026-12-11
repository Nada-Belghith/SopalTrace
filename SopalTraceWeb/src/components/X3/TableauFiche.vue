<template>
  <div class="cadre">
    <table>
      <thead><tr><th class="numero" aria-label="Numéro"></th><th v-for="c in colonnes" :key="c.cle" :style="{ width: c.largeur }">{{ c.libelle }}</th></tr></thead>
      <tbody>
        <tr v-if="lignes.length === 0"><td :colspan="colonnes.length + 1" class="vide">{{ vide }}</td></tr>
        <tr v-for="(l, i) in lignes" :key="i">
          <td class="numero">{{ premierNumero + i }}</td>
          <td v-for="c in colonnes" :key="c.cle"><slot :name="c.cle" :ligne="l" :index="i">{{ l[c.cle] ?? '' }}</slot></td>
        </tr>
      </tbody>
    </table>
  </div>
</template>

<script setup>
/** Tableau de lignes numérotées dans une section ; cellules personnalisables par un slot du nom de la colonne. */
defineProps({
  /** [{ cle, libelle, largeur? }] */
  colonnes: { type: Array, required: true },
  lignes: { type: Array, required: true },
  /** Numéro de la première ligne, pour un tableau paginé. */
  premierNumero: { type: Number, default: 1 },
  vide: { type: String, default: 'Aucune ligne.' }
});
</script>

<style scoped>
.cadre { grid-column: 1 / -1; overflow-x: auto; border: 1px solid var(--x3-bordure); border-radius: var(--x3-rayon-petit); }
table { width: 100%; border-collapse: separate; border-spacing: 0; }
th { padding: 0.75rem 0.875rem; background: var(--x3-survol); border-bottom: 1px solid var(--x3-bordure); font-size: 1.0625rem; font-weight: 600; text-align: left; white-space: nowrap; color: var(--x3-discret); }
td { padding: 0.6875rem 0.875rem; border-bottom: 1px solid var(--x3-fond); overflow-wrap: anywhere; font-variant-numeric: tabular-nums; }
tr:last-child td { border-bottom: 0; }
tbody tr:hover td { background: var(--x3-survol); }
.numero { width: 3rem; text-align: right; color: var(--x3-discret); }
.vide { padding: 1.75rem; text-align: center; color: var(--x3-discret); }
</style>

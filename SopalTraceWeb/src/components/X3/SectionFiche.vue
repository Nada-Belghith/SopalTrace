<template>
  <section class="section" :data-section="id" :aria-label="titre">
    <header>
      <h2>{{ titre }}</h2>
      <slot name="entete" />
    </header>
    <div class="grille"><slot /></div>
  </section>
</template>

<script setup>
/** Bloc de la fiche, cible de l'onglet de même id. Les <ChampFiche> s'y rangent seuls en colonnes ; #entete : à droite du titre. */
defineProps({
  id: { type: String, required: true },
  titre: { type: String, required: true }
});
</script>

<style scoped>
.section { margin-bottom: 1rem; padding: 1.25rem 1.5rem 1.5rem; background: #fff; border: 1px solid var(--x3-bordure); border-radius: var(--x3-rayon); box-shadow: var(--x3-ombre); }
header { display: flex; align-items: center; justify-content: space-between; gap: 1rem; margin-bottom: 1.125rem; }
h2 { margin: 0; font-size: 1.375rem; font-weight: 600; letter-spacing: -0.01em; color: var(--x3-titre); }
.grille { display: grid; grid-template-columns: repeat(auto-fill, minmax(15rem, 1fr)); gap: 1.25rem 1.75rem; align-items: start; }
</style>

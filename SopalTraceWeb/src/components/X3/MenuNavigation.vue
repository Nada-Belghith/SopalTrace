<template>
  <nav ref="racine" class="menu" :class="{ deplie }" aria-label="Menu principal" @keydown.esc="fermer">
    <button type="button" class="bouton-menu" data-test="menu" aria-label="Menu" :aria-expanded="deplie" @click="deplie = !deplie">
      <i class="pi" :class="deplie ? 'pi-times' : 'pi-bars'"></i>
    </button>
    <ul class="entrees">
      <li v-for="(e, i) in entrees" :key="e.to || e.entrees[0].to">
        <router-link v-if="e.to" :to="e.to" class="entree" :class="{ active: entreeActive(e, chemin) }" @click="fermer">
          <i :class="e.icone"></i>{{ e.libelle }}
        </router-link>
        <template v-else>
          <button type="button" class="entree" :class="{ active: entreeActive(e, chemin) }" :aria-expanded="ouvert === i" @click="ouvert = ouvert === i ? null : i">
            <i :class="e.icone"></i>{{ e.libelle }}<i class="pi pi-angle-down fleche"></i>
          </button>
          <ul v-show="ouvert === i" class="sous-menu">
            <li v-for="s in e.entrees" :key="s.to">
              <router-link :to="s.to" class="sous-entree" :class="{ active: entreeActive(s, chemin) }" @click="fermer"><i :class="s.icone"></i>{{ s.libelle }}</router-link>
            </li>
          </ul>
        </template>
      </li>
    </ul>
  </nav>
</template>

<script setup>
import { onMounted, onUnmounted, ref } from 'vue';
import { entreeActive } from '@/constants/navigation';

/** Menu horizontal ; sur un écran étroit, il se replie derrière un bouton. Entrées : voir constants/navigation.js. */
defineProps({
  entrees: { type: Array, required: true },
  /** Adresse affichée (route.path). */
  chemin: { type: String, required: true }
});

const racine = ref(null);
const ouvert = ref(null);
const deplie = ref(false);
const fermer = () => { ouvert.value = null; deplie.value = false; };
const clicDehors = (e) => { if (!racine.value?.contains(e.target)) fermer(); };
onMounted(() => document.addEventListener('click', clicDehors));
onUnmounted(() => document.removeEventListener('click', clicDehors));
</script>

<style scoped>
.bouton-menu { display: none; width: 3.25rem; height: 3.25rem; border-radius: var(--x3-rayon-petit); color: var(--x3-titre); font-size: 1.375rem; }
.entrees { display: flex; gap: 0.25rem; margin: 0; padding: 0; list-style: none; }
.entrees > li { position: relative; }
.entree, .sous-entree { display: flex; align-items: center; gap: 0.625rem; width: 100%; border-radius: var(--x3-rayon-petit); color: var(--x3-texte); font-weight: 500; white-space: nowrap; transition: background-color 120ms, color 120ms; }
.entree { padding: 0.625rem 1rem; }
.sous-entree { padding: 0.75rem 0.875rem; }
.entree i, .sous-entree i { color: var(--x3-discret); }
.fleche { font-size: 0.875rem; }
.entree:hover, .sous-entree:hover { background: var(--x3-survol); color: var(--x3-titre); }
.entree.active, .sous-entree.active { background: var(--x3-selection); color: var(--x3-accent-fonce); font-weight: 600; }
.entree.active i, .sous-entree.active i { color: var(--x3-accent); }
.entree:focus-visible, .sous-entree:focus-visible, .bouton-menu:focus-visible { outline: 2px solid var(--x3-accent); outline-offset: 1px; }
.sous-menu { position: absolute; z-index: 60; top: calc(100% + 0.5rem); left: 0; min-width: 20rem; margin: 0; padding: 0.5rem; list-style: none; background: #fff; border: 1px solid var(--x3-bordure); border-radius: var(--x3-rayon); box-shadow: var(--x3-ombre-haute); }

@media (max-width: 1100px) {
  .bouton-menu { display: block; }
  .entrees { display: none; }
  .deplie .entrees { position: absolute; z-index: 60; top: 100%; left: 0; right: 0; display: flex; flex-direction: column; max-height: calc(100vh - 5rem); overflow-y: auto; padding: 0.75rem; background: #fff; border-bottom: 1px solid var(--x3-bordure); box-shadow: var(--x3-ombre-haute); }
  .entree, .sous-entree { padding: 1rem; }
  .sous-menu { position: static; min-width: 0; margin-left: 1.5rem; padding: 0; border: 0; box-shadow: none; }
}
</style>

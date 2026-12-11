<template>
  <section class="liste" :class="{ etendue }" :aria-label="titre">
    <header>
      <h2>{{ titre }}</h2>
      <span class="compteur">{{ total }}</span>
      <button type="button" title="Page précédente" aria-label="Page précédente" :disabled="page <= 1" @click="$emit('page', page - 1)"><i class="pi pi-chevron-circle-left"></i></button>
      <span class="page">{{ page }}/{{ nombrePages }}</span>
      <button type="button" title="Page suivante" aria-label="Page suivante" :disabled="page >= nombrePages" @click="$emit('page', page + 1)"><i class="pi pi-chevron-circle-right"></i></button>
      <button type="button" data-test="etendre-liste" :title="etendue ? 'Réduire la liste' : 'Agrandir la liste (toutes les colonnes)'"
              :aria-label="etendue ? 'Réduire la liste' : 'Agrandir la liste'" @click="etendue = !etendue">
        <i class="pi" :class="etendue ? 'pi-window-minimize' : 'pi-window-maximize'"></i>
      </button>
    </header>

    <div class="defilement">
      <table>
        <thead>
          <tr><th v-for="c in visibles" :key="c.cle" :style="{ width: c.largeur }">{{ c.libelle }}</th></tr>
          <tr class="filtres">
            <td v-for="c in visibles" :key="c.cle">
              <select v-if="Array.isArray(c.filtre)" v-model="filtres[c.cle]" :aria-label="`Filtrer : ${c.libelle}`" :data-test="`filtre-${c.cle}`" @change="$emit('filtrer')">
                <option value="">Tous</option>
                <option v-for="o in c.filtre" :key="o.valeur" :value="o.valeur">{{ o.libelle }}</option>
              </select>
              <input v-else-if="c.filtre" v-model="filtres[c.cle]" :type="c.filtre === 'date' ? 'date' : 'text'" placeholder="Filtrer" :aria-label="`Filtrer : ${c.libelle}`"
                     :data-test="`filtre-${c.cle}`" @input="filtrerAvecDelai" />
            </td>
          </tr>
        </thead>
        <tbody>
          <tr v-if="!chargement && lignes.length === 0"><td :colspan="visibles.length" class="vide">Aucun résultat.</td></tr>
          <tr v-for="l in lignes" :key="l[cle]" tabindex="0" data-test="ligne" class="ligne" :class="{ choisie: l[cle] === selection }"
              @click="choisir(l)" @keydown.enter="choisir(l)">
            <td v-for="c in visibles" :key="c.cle"><slot :name="c.cle" :ligne="l">{{ l[c.cle] ?? '' }}</slot></td>
          </tr>
        </tbody>
      </table>
    </div>

    <nav v-if="vues.length && !etendue" class="vues" aria-label="Listes prédéfinies">
      <button v-for="v in vues" :key="v.cle" type="button" :class="{ active: v.cle === vue }" :data-test="`vue-${v.cle}`" @click="$emit('vue', v)">
        {{ v.libelle }} <strong v-if="v.nombre">{{ v.nombre }}</strong>
      </button>
    </nav>
  </section>
</template>

<script setup>
import { computed, onUnmounted, ref } from 'vue';

/**
 * Liste de gauche : filtres sous les en-têtes, pages, listes prédéfinies en bas, et agrandissement sur tout l'écran.
 * Chaque cellule peut être personnalisée par un slot du nom de la colonne (#role="{ ligne }").
 */
const props = defineProps({
  titre: { type: String, required: true },
  /** [{ cle, libelle, largeur?, filtre?: true | 'date' | [{ valeur, libelle }], etendue?: true }] ; etendue : seulement en grand. */
  colonnes: { type: Array, required: true },
  lignes: { type: Array, required: true },
  /** Champ qui identifie une ligne. */
  cle: { type: String, required: true },
  /** Valeur de ce champ pour la ligne affichée. */
  selection: { type: [String, Number], default: null },
  total: { type: Number, default: 0 },
  page: { type: Number, default: 1 },
  nombrePages: { type: Number, default: 1 },
  chargement: { type: Boolean, default: false },
  /** Listes prédéfinies : [{ cle, libelle, nombre? }] */
  vues: { type: Array, default: () => [] },
  vue: { type: String, default: null }
});
/** Objet réactif { [cle de colonne]: valeur } */
const filtres = defineModel('filtres', { type: Object, default: () => ({}) });
const emit = defineEmits(['selectionner', 'page', 'filtrer', 'vue']);

const etendue = ref(false);
const visibles = computed(() => props.colonnes.filter(c => etendue.value || !c.etendue));

const choisir = (ligne) => {
  etendue.value = false;
  emit('selectionner', ligne);
};

let delai = null;
const filtrerAvecDelai = () => {
  clearTimeout(delai);
  delai = setTimeout(() => emit('filtrer'), 300);
};
onUnmounted(() => clearTimeout(delai));
</script>

<style scoped>
.liste { display: flex; flex-direction: column; height: 100%; background: #fff; border: 1px solid var(--x3-bordure); border-radius: var(--x3-rayon); box-shadow: var(--x3-ombre); overflow: hidden; }
.liste.etendue { position: absolute; z-index: 20; inset: 1rem; height: auto; }
header { display: flex; align-items: center; gap: 0.125rem; padding: 1rem 0.75rem 0.75rem 1.25rem; }
header h2 { margin: 0; font-size: 1.375rem; font-weight: 600; color: var(--x3-titre); white-space: nowrap; }
header button { width: 2.25rem; height: 2.25rem; border-radius: var(--x3-rayon-petit); color: var(--x3-accent); font-size: 1.1875rem; }
header button:hover:not(:disabled) { background: var(--x3-selection); }
header button:disabled { color: var(--x3-inactif); }
.compteur { margin: 0 auto 0 0.625rem; padding: 0 0.625rem; border-radius: 1rem; background: var(--x3-fond); font-size: 1.0625rem; line-height: 1.625rem; color: var(--x3-discret); }
.page { font-size: 1.0625rem; font-variant-numeric: tabular-nums; color: var(--x3-discret); }
.defilement { flex: 1; min-height: 0; overflow: auto; scrollbar-width: thin; scrollbar-color: var(--x3-bordure-champ) transparent; }
table { width: 100%; border-collapse: separate; border-spacing: 0; table-layout: fixed; }
thead { position: sticky; top: 0; z-index: 1; background: #fff; }
th { padding: 0.25rem 0.5rem 0.25rem 1.25rem; font-size: 1.0625rem; font-weight: 600; text-align: left; color: var(--x3-discret); }
.filtres td { padding: 0 0.25rem 0.625rem 0.75rem; border-bottom: 1px solid var(--x3-bordure); }
.filtres input, .filtres select { width: 100%; height: 2.375rem; padding: 0 0.5rem; border: 1px solid transparent; border-radius: var(--x3-rayon-petit); background: var(--x3-fond); font-size: 1.125rem; color: var(--x3-titre); }
.filtres input::placeholder { color: #6b7d95; }
.filtres input:focus, .filtres select:focus { outline: 2px solid var(--x3-accent); background: #fff; }
.ligne { cursor: pointer; }
.ligne td { padding: 0.5625rem 0.5rem 0.5625rem 1.25rem; border-bottom: 1px solid var(--x3-fond); white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
.ligne:hover td { background: var(--x3-survol); }
.ligne.choisie td { background: var(--x3-selection); font-weight: 600; color: var(--x3-titre); }
.ligne:focus-visible { outline: 2px solid var(--x3-accent); outline-offset: -2px; }
.vide { padding: 2rem 1rem; text-align: center; color: var(--x3-discret); }
.vues { flex: none; max-height: 45%; padding: 0.5rem; overflow-y: auto; border-top: 1px solid var(--x3-bordure); }
.vues button { display: flex; justify-content: space-between; align-items: center; width: 100%; padding: 0.5rem 0.75rem; border-radius: var(--x3-rayon-petit); text-align: left; color: var(--x3-texte); }
.vues button:hover { background: var(--x3-survol); }
.vues button.active { background: var(--x3-selection); color: var(--x3-accent-fonce); font-weight: 600; }
.vues strong { padding: 0 0.625rem; border-radius: 1rem; background: var(--x3-danger); color: #fff; font-size: 1.0625rem; font-weight: 600; }
button:focus-visible { outline: 2px solid var(--x3-accent); outline-offset: -2px; }
</style>

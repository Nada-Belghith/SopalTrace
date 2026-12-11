<template>
  <div class="ecran">
    <!-- Liste de sélection, repliable -->
    <div v-if="$slots.liste" v-show="listeOuverte" class="volet-liste"><slot name="liste" /></div>
    <button v-if="$slots.liste" type="button" class="poignee" :aria-expanded="listeOuverte" data-test="replier-liste"
            :title="listeOuverte ? 'Masquer la liste' : 'Afficher la liste'" @click="listeOuverte = !listeOuverte">
      <i class="pi" :class="listeOuverte ? 'pi-angle-left' : 'pi-angle-right'"></i>
    </button>

    <div class="corps">
      <header class="entete">
        <nav v-if="fil.length" class="fil" aria-label="Fil d'Ariane">
          <template v-for="(f, i) in fil" :key="i">
            <span v-if="i" aria-hidden="true">›</span>
            <router-link v-if="f.to" :to="f.to">{{ f.libelle }}</router-link>
            <span v-else>{{ f.libelle }}</span>
          </template>
        </nav>

        <div class="ligne-titre">
          <div v-if="navigation" class="fleches">
            <button v-for="n in FLECHES" :key="n.sens" type="button" :title="n.libelle" :aria-label="n.libelle" :data-test="`nav-${n.sens}`"
                    :disabled="!navigation[n.sens]" @click="$emit('naviguer', n.sens)"><i :class="n.icone"></i></button>
          </div>
          <h1>{{ titre }}<span v-if="complement">{{ complement }}</span></h1>
          <slot name="etat" />
          <button v-if="principale" type="button" class="principale" data-test="action-principale"
                  :disabled="principale.desactive" @click="$emit('action', principale)">{{ principale.libelle }}</button>
        </div>

        <div v-if="sections.length" class="onglets" role="tablist">
          <button v-for="s in sections" :key="s.id" type="button" role="tab" :aria-selected="actif === s.id"
                  :class="{ actif: actif === s.id }" @click="allerA(s.id)">{{ s.libelle }}</button>
        </div>
      </header>

      <div ref="contenu" class="contenu" @scroll.passive="suivreDefilement"><slot /></div>
    </div>

    <BarreActions v-if="secondaires.length" :actions="secondaires" @action="a => $emit('action', a)" />
  </div>
</template>

<script setup>
import { computed, ref, watch } from 'vue';
import BarreActions from './BarreActions.vue';

/**
 * Écran de gestion à la manière de Sage X3 : liste à gauche, fiche en sections au centre, barre d'icônes à droite.
 * Les onglets font défiler jusqu'à la <SectionFiche> de même id. Voir README.md pour migrer une vue.
 */
const props = defineProps({
  titre: { type: String, required: true },
  /** Enregistrement affiché, à la suite du titre. */
  complement: { type: String, default: '' },
  /** Fil d'Ariane : [{ libelle, to? }] */
  fil: { type: Array, default: () => [] },
  /** Onglets : [{ id, libelle }] */
  sections: { type: Array, default: () => [] },
  /** Voir BarreActions ; l'action « principale » est affichée à côté du titre, et seulement là. */
  actions: { type: Array, default: () => [] },
  /** { premier, precedent, suivant, dernier } : déplacements possibles ; null : pas de flèches. */
  navigation: { type: Object, default: null },
  /** Identifiant de l'enregistrement affiché : sur un écran étroit, en choisir un referme la liste. */
  enregistrement: { type: [String, Number], default: null }
});
defineEmits(['naviguer', 'action']);

const FLECHES = [
  { sens: 'premier', libelle: 'Premier', icone: 'pi pi-angle-double-up' },
  { sens: 'precedent', libelle: 'Précédent', icone: 'pi pi-angle-up' },
  { sens: 'suivant', libelle: 'Suivant', icone: 'pi pi-angle-down' },
  { sens: 'dernier', libelle: 'Dernier', icone: 'pi pi-angle-double-down' }
];
const DUREE_DEFILEMENT_MS = 600;

const listeOuverte = ref(true);
const contenu = ref(null);
const actif = ref(props.sections[0]?.id);
const principale = computed(() => props.actions.find(a => a.principale));
const secondaires = computed(() => props.actions.filter(a => a !== principale.value));

const section = (id) => contenu.value?.querySelector(`[data-section="${id}"]`);

let clicLe = 0;
const allerA = (id) => {
  clicLe = Date.now();
  actif.value = id;
  section(id)?.scrollIntoView?.({ block: 'start', behavior: 'smooth' });
};

/** L'onglet suit la section visible en haut de la fiche (sauf pendant le défilement lancé par un onglet). */
const suivreDefilement = () => {
  if (Date.now() - clicLe < DUREE_DEFILEMENT_MS) return;
  const haut = contenu.value.getBoundingClientRect().top + 40;
  const visibles = props.sections.filter(s => section(s.id)?.getBoundingClientRect().top <= haut);
  actif.value = (visibles.at(-1) || props.sections[0])?.id;
};

watch(() => props.enregistrement, (id) => {
  if (id != null && window.matchMedia?.('(max-width: 900px)').matches) listeOuverte.value = false;
});
watch(() => props.sections.map(s => s.id).join(), () => {
  if (!props.sections.some(s => s.id === actif.value)) actif.value = props.sections[0]?.id;
});
</script>

<style scoped>
.ecran { position: relative; display: flex; height: 100%; min-height: 0; padding: 1rem; background: var(--x3-fond); color: var(--x3-texte); font-family: var(--x3-police); font-size: 1.1875rem; }
.volet-liste { flex: 0 0 25rem; min-width: 0; min-height: 0; }
.poignee { flex: 0 0 1.5rem; display: grid; place-items: center; color: var(--x3-discret); }
.poignee i { display: grid; place-items: center; width: 1.125rem; height: 3.5rem; border-radius: 1rem; font-size: 0.875rem; transition: background-color 120ms; }
.poignee:hover i { background: var(--x3-accent); color: #fff; }
.corps { flex: 1; min-width: 0; display: flex; flex-direction: column; gap: 1rem; }
.entete { padding: 1rem 1.5rem 0; background: #fff; border: 1px solid var(--x3-bordure); border-radius: var(--x3-rayon); box-shadow: var(--x3-ombre); }
.fil { display: flex; gap: 0.5rem; font-size: 1.0625rem; color: var(--x3-discret); }
.fil a { color: var(--x3-accent-fonce); }
.fil a:hover { text-decoration: underline; }
.ligne-titre { display: flex; align-items: center; flex-wrap: wrap; gap: 0.5rem 1rem; min-height: 3.5rem; padding: 0.375rem 0; }
.ligne-titre h1 { margin: 0; font-size: 1.75rem; font-weight: 600; letter-spacing: -0.015em; color: var(--x3-titre); }
.ligne-titre h1 span { margin-left: 0.75rem; font-weight: 400; color: var(--x3-discret); }
.fleches { display: flex; margin-left: -0.5rem; }
.fleches button { width: 2.25rem; height: 2.5rem; border-radius: var(--x3-rayon-petit); color: var(--x3-accent); font-size: 1.1875rem; }
.fleches button:hover:not(:disabled) { background: var(--x3-selection); }
.fleches button:disabled { color: var(--x3-inactif); }
.principale { margin-left: auto; padding: 0.75rem 1.5rem; border-radius: var(--x3-rayon-petit); background: var(--x3-accent); color: #fff; font-weight: 600; transition: background-color 120ms; }
.principale:hover:not(:disabled) { background: var(--x3-accent-fonce); }
.principale:disabled { background: var(--x3-fond); color: #66788f; }
.onglets { display: flex; gap: 2rem; overflow-x: auto; }
.onglets button { padding: 0.625rem 0 0.75rem; box-shadow: inset 0 -3px 0 transparent; color: var(--x3-discret); white-space: nowrap; transition: color 120ms, box-shadow 120ms; }
.onglets button:hover { color: var(--x3-titre); }
.onglets button.actif { box-shadow: inset 0 -3px 0 var(--x3-accent); color: var(--x3-titre); font-weight: 600; }
.contenu { flex: 1; min-height: 0; overflow-y: auto; scrollbar-width: thin; scrollbar-color: var(--x3-bordure-champ) transparent; border-radius: var(--x3-rayon); }
button:focus-visible { outline: 2px solid var(--x3-accent); outline-offset: -2px; }

@media (max-width: 900px) {
  .ecran { padding: 0.625rem; }
  .volet-liste { position: absolute; z-index: 10; inset: 0.625rem 0.625rem 0.625rem 2.125rem; }
  .entete { padding-inline: 1rem; }
}
</style>

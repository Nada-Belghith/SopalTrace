<template>
  <figure class="courbe" :aria-label="titre">
    <figcaption>
      <span class="titre">{{ titre }}</span>
      <span class="valeur">{{ derniere }}</span>
    </figcaption>
    <div ref="cadre" class="cadre" tabindex="0" role="img" :aria-label="resume"
         @pointermove="survoler" @pointerleave="index = null" @keydown="clavier" @blur="index = null">
      <svg :width="largeur" :height="HAUTEUR" aria-hidden="true">
        <line v-for="g in grille" :key="g.y" :x1="MARGE_G" :x2="largeur - MARGE_D" :y1="g.y" :y2="g.y" class="grille" />
        <text v-for="g in grille" :key="'t' + g.y" :x="MARGE_G - 6" :y="g.y + 4" text-anchor="end" class="axe">{{ g.texte }}</text>
        <text :x="MARGE_G" :y="HAUTEUR - 4" class="axe">{{ heure(points[0]?.debut) }}</text>
        <text :x="largeur - MARGE_D" :y="HAUTEUR - 4" text-anchor="end" class="axe">{{ heure(points[points.length - 1]?.debut) }}</text>
        <path v-for="(s, i) in segments" :key="'a' + i" :d="s.aire" class="aire" />
        <line v-if="ySeuil !== null" :x1="MARGE_G" :x2="largeur - MARGE_D" :y1="ySeuil" :y2="ySeuil" class="seuil" />
        <text v-if="ySeuil !== null" :x="largeur - MARGE_D" :y="ySeuil - 5" text-anchor="end" class="axe">{{ seuilLibelle }} {{ formater(seuil) }}</text>
        <path v-for="(s, i) in segments" :key="'l' + i" :d="s.ligne" class="ligne" />
        <circle v-for="(s, i) in isoles" :key="'p' + i" :cx="s.x" :cy="s.y" r="3" class="point" />
        <g v-if="survol">
          <line :x1="survol.x" :x2="survol.x" :y1="MARGE_H" :y2="HAUTEUR - MARGE_B" class="reticule" />
          <circle v-if="survol.y !== null" :cx="survol.x" :cy="survol.y" r="4.5" class="point actif" />
        </g>
      </svg>
      <div v-if="survol" class="infobulle" :style="{ left: Math.min(Math.max(survol.x, 70), largeur - 70) + 'px' }">
        <strong>{{ survol.valeur }}</strong>
        <span>{{ survol.date }}</span>
      </div>
    </div>
  </figure>
</template>

<script setup>
import { computed, onBeforeUnmount, onMounted, ref } from 'vue';

/**
 * Courbe d'un seul indicateur dans le temps (une série, un axe), avec un seuil facultatif en pointillé.
 * Survol ou flèches du clavier : valeur et date de la tranche. Une tranche sans valeur (null) coupe la ligne.
 */
const props = defineProps({
  titre: { type: String, required: true },
  /** [{ debut: date ISO, valeur: nombre | null }] */
  points: { type: Array, required: true },
  /** Mise en forme d'une valeur (unité comprise). */
  formater: { type: Function, default: v => (v === null || v === undefined ? '—' : Number(v).toLocaleString('fr-FR')) },
  seuil: { type: Number, default: null },
  seuilLibelle: { type: String, default: 'Seuil' },
  /** Pas des tranches (minutes) : au-delà d'un jour, la date s'affiche avec l'heure. */
  pasMinutes: { type: Number, default: 1 }
});

const HAUTEUR = 170;
const MARGE_G = 52, MARGE_D = 8, MARGE_H = 12, MARGE_B = 22;

const cadre = ref(null);
const largeur = ref(600);
const index = ref(null);
let observateur;
onMounted(() => {
  if (typeof ResizeObserver === 'undefined') return;
  observateur = new ResizeObserver(([e]) => { largeur.value = Math.max(200, Math.round(e.contentRect.width)); });
  observateur.observe(cadre.value);
});
onBeforeUnmount(() => observateur?.disconnect());

const valeurs = computed(() => props.points.map(p => p.valeur));
/** Haut de l'axe : arrondi au-dessus du maximum (et du seuil s'il est proche). */
const haut = computed(() => {
  const max = Math.max(0, ...valeurs.value.filter(v => v !== null && v !== undefined));
  const avecSeuil = props.seuil !== null && props.seuil <= max * 1.5 ? Math.max(max, props.seuil) : max;
  if (avecSeuil <= 0) return 1;
  const puissance = 10 ** Math.floor(Math.log10(avecSeuil));
  return [1, 2, 2.5, 5, 10].map(m => m * puissance).find(v => v >= avecSeuil * 1.05) ?? 10 * puissance;
});
const x = i => MARGE_G + (props.points.length <= 1 ? 0 : i * (largeur.value - MARGE_G - MARGE_D) / (props.points.length - 1));
const y = v => MARGE_H + (1 - v / haut.value) * (HAUTEUR - MARGE_H - MARGE_B);
const bas = HAUTEUR - MARGE_B;

const grille = computed(() => [0, 0.5, 1].map(f => ({ y: y(haut.value * f), texte: props.formater(haut.value * f) })));
const ySeuil = computed(() => (props.seuil !== null && props.seuil <= haut.value ? y(props.seuil) : null));

/** Suites de points sans trou : une ligne et une aire chacune. */
const morceaux = computed(() => {
  const liste = [];
  let courant = [];
  valeurs.value.forEach((v, i) => {
    if (v === null || v === undefined) { if (courant.length) liste.push(courant); courant = []; }
    else courant.push([x(i), y(v)]);
  });
  if (courant.length) liste.push(courant);
  return liste;
});
const segments = computed(() => morceaux.value.filter(m => m.length > 1).map(m => {
  const ligne = m.map(([px, py], i) => `${i ? 'L' : 'M'}${px.toFixed(1)},${py.toFixed(1)}`).join('');
  return { ligne, aire: `${ligne}L${m[m.length - 1][0].toFixed(1)},${bas}L${m[0][0].toFixed(1)},${bas}Z` };
}));
const isoles = computed(() => morceaux.value.filter(m => m.length === 1).map(([[px, py]]) => ({ x: px, y: py })));

const dateComplete = iso => new Date(iso).toLocaleString('fr-FR', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' });
const heure = iso => {
  if (!iso) return '';
  const d = new Date(iso);
  return props.pasMinutes >= 120 ? d.toLocaleDateString('fr-FR', { day: '2-digit', month: '2-digit' })
    : d.toLocaleTimeString('fr-FR', { hour: '2-digit', minute: '2-digit' });
};

const derniere = computed(() => {
  const v = [...valeurs.value].reverse().find(x => x !== null && x !== undefined);
  return v === undefined ? '' : props.formater(v);
});
const resume = computed(() => `${props.titre} : ${props.points.length} tranches, dernière valeur ${derniere.value || 'aucune'}. Flèches gauche et droite pour parcourir.`);

const survol = computed(() => {
  const i = index.value;
  if (i === null || !props.points[i]) return null;
  const v = props.points[i].valeur;
  return {
    x: x(i), y: v === null || v === undefined ? null : y(v),
    valeur: v === null || v === undefined ? 'Aucune mesure' : props.formater(v), date: dateComplete(props.points[i].debut)
  };
});

const survoler = e => {
  if (!props.points.length) return;
  const rect = cadre.value.getBoundingClientRect();
  const pas = props.points.length <= 1 ? 1 : (largeur.value - MARGE_G - MARGE_D) / (props.points.length - 1);
  index.value = Math.min(props.points.length - 1, Math.max(0, Math.round((e.clientX - rect.left - MARGE_G) / pas)));
};
const clavier = e => {
  if (!props.points.length || !['ArrowLeft', 'ArrowRight', 'Home', 'End'].includes(e.key)) return;
  e.preventDefault();
  const dernier = props.points.length - 1;
  const i = index.value ?? dernier;
  index.value = e.key === 'Home' ? 0 : e.key === 'End' ? dernier : Math.min(dernier, Math.max(0, i + (e.key === 'ArrowLeft' ? -1 : 1)));
};
</script>

<style scoped>
.courbe { margin: 0; min-width: 0; }
figcaption { display: flex; align-items: baseline; justify-content: space-between; gap: 1rem; margin-bottom: 0.375rem; }
.titre { font-size: 1.0625rem; color: var(--x3-discret); }
.valeur { font-size: 1.25rem; font-weight: 600; font-variant-numeric: tabular-nums; color: var(--x3-titre); }
.cadre { position: relative; outline: none; border-radius: var(--x3-rayon-petit); }
.cadre:focus-visible { box-shadow: 0 0 0 2px var(--x3-accent); }
svg { display: block; overflow: visible; }
.grille { stroke: var(--x3-fond); stroke-width: 1; }
.axe { font-size: 0.8125rem; fill: var(--x3-discret); font-variant-numeric: tabular-nums; }
.aire { fill: var(--x3-accent); opacity: 0.1; }
.ligne { fill: none; stroke: var(--x3-accent); stroke-width: 2; stroke-linejoin: round; stroke-linecap: round; }
.seuil { stroke: var(--x3-discret); stroke-width: 1.5; stroke-dasharray: 6 4; }
.reticule { stroke: var(--x3-inactif); stroke-width: 1; }
.point { fill: var(--x3-accent); stroke: #fff; stroke-width: 2; }
.infobulle { position: absolute; top: 0; transform: translateX(-50%); display: flex; flex-direction: column; padding: 0.375rem 0.625rem; background: #fff; border: 1px solid var(--x3-bordure); border-radius: var(--x3-rayon-petit); box-shadow: var(--x3-ombre-haute); pointer-events: none; white-space: nowrap; }
.infobulle strong { font-size: 1.0625rem; color: var(--x3-titre); font-variant-numeric: tabular-nums; }
.infobulle span { font-size: 0.875rem; color: var(--x3-discret); }
</style>

<template>
  <div class="champ" :class="{ large }">
    <label :for="id">{{ libelle }}<span v-if="obligatoire" class="etoile" title="Obligatoire"> *</span></label>
    <output v-if="lecture" :id="id" class="lecture" :class="ton" v-bind="$attrs">{{ valeurLue }}</output>
    <select v-else-if="options" :id="id" v-model="valeur" :required="obligatoire" v-bind="$attrs">
      <option value="" disabled>Choisir</option>
      <option v-for="o in options" :key="o.valeur" :value="o.valeur">{{ o.libelle }}</option>
    </select>
    <input v-else :id="id" v-model="valeur" :type="type" :required="obligatoire" v-bind="$attrs" />
    <p v-if="aide || $slots.aide" class="aide"><slot name="aide">{{ aide }}</slot></p>
  </div>
</template>

<script setup>
import { computed, useId } from 'vue';

/**
 * Champ de fiche : saisie, liste de choix (options) ou lecture seule (lecture). Les autres attributs (maxlength,
 * placeholder, disabled, data-test…) vont au champ lui-même.
 */
defineOptions({ inheritAttrs: false });
const props = defineProps({
  libelle: { type: String, required: true },
  type: { type: String, default: 'text' },
  /** [{ valeur, libelle }] : affiche une liste de choix. */
  options: { type: Array, default: null },
  lecture: { type: Boolean, default: false },
  obligatoire: { type: Boolean, default: false },
  large: { type: Boolean, default: false },
  /** Lecture seule : 'alerte' ou 'attention' pour faire ressortir la valeur. */
  ton: { type: String, default: '' },
  aide: { type: String, default: '' }
});
const valeur = defineModel({ type: [String, Number, null], default: '' });
const id = useId();
const valeurLue = computed(() => props.options?.find(o => o.valeur === valeur.value)?.libelle ?? (valeur.value || valeur.value === 0 ? valeur.value : '—'));
</script>

<style scoped>
.champ { min-width: 0; }
.champ.large { grid-column: span 2; }
label { display: block; margin-bottom: 0.3125rem; font-size: 1.0625rem; color: var(--x3-discret); }
.etoile { color: var(--x3-danger); font-weight: 700; }
input, select { display: block; width: 100%; height: 3rem; padding: 0 0.75rem; border: 1px solid var(--x3-bordure-champ); border-radius: var(--x3-rayon-petit); background: #fff; font-size: 1.1875rem; color: var(--x3-titre); transition: border-color 120ms; }
input:hover:not(:disabled), select:hover:not(:disabled) { border-color: var(--x3-accent); }
input:focus, select:focus { outline: 2px solid var(--x3-accent); outline-offset: -1px; }
input::placeholder { color: #6b7d95; }
input:disabled, select:disabled { background: var(--x3-fond); color: var(--x3-discret); }
/* Lecture seule : texte sans cadre, pour distinguer d'un coup d'œil ce qui se modifie. */
.lecture { display: block; padding: 0.25rem 0; font-size: 1.25rem; line-height: 1.4; font-weight: 500; overflow-wrap: anywhere; color: var(--x3-titre); }
.lecture.alerte, .lecture.attention { display: inline-block; padding: 0.25rem 0.75rem; border-radius: var(--x3-rayon-petit); }
.lecture.alerte { background: #fdeaec; color: #a01f2b; }
.lecture.attention { background: #fff3d6; color: #7a4d00; }
.aide { margin: 0.375rem 0 0; font-size: 1.0625rem; line-height: 1.4; color: var(--x3-discret); }
@media (max-width: 600px) { .champ.large { grid-column: auto; } }
</style>

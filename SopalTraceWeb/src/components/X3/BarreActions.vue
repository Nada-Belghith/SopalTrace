<template>
  <div class="emplacement"><div class="barre" role="toolbar" aria-label="Actions" aria-orientation="vertical">
    <button v-for="a in actions" :key="a.cle" type="button" :title="a.libelle" :disabled="a.desactive"
            :class="{ principale: a.principale, danger: a.danger }" :data-test="`action-${a.cle}`" @click="$emit('action', a)">
      <i :class="a.icone"></i><span>{{ a.libelle }}</span>
    </button>
  </div></div>
</template>

<script setup>
/**
 * Barre d'icônes verticale. Toutes les actions de l'écran restent visibles ; celles qui ne s'appliquent pas à
 * l'enregistrement affiché sont grisées. La barre s'élargit au survol (ou au clavier) pour montrer les libellés.
 */
defineProps({
  /** [{ cle, libelle, icone, desactive?, principale?, danger? }] ; l'objet entier est renvoyé par l'événement. */
  actions: { type: Array, required: true }
});
defineEmits(['action']);
</script>

<style scoped>
.emplacement { position: relative; flex: 0 0 4rem; margin-left: 1rem; }
.barre { position: absolute; z-index: 5; top: 0; right: 0; display: flex; flex-direction: column; gap: 0.125rem; width: 4rem; max-height: 100%; padding: 0.5rem; background: #fff; border: 1px solid var(--x3-bordure); border-radius: var(--x3-rayon); box-shadow: var(--x3-ombre); overflow: hidden auto; scrollbar-width: none; transition: width 160ms ease-out 200ms, box-shadow 160ms 200ms; }
.barre:hover, .barre:has(:focus-visible) { width: 24rem; box-shadow: var(--x3-ombre-haute); }
button { flex: none; display: flex; align-items: center; gap: 0.875rem; height: 2.875rem; border-radius: var(--x3-rayon-petit); color: var(--x3-titre); text-align: left; white-space: nowrap; overflow: hidden; }
button i { flex: 0 0 2.875rem; text-align: center; font-size: 1.3125rem; color: var(--x3-accent); }
button span { overflow: hidden; text-overflow: ellipsis; }
button:hover:not(:disabled) { background: var(--x3-survol); }
button.principale:not(:disabled) { background: var(--x3-accent); color: #fff; }
button.principale:not(:disabled) i { color: #fff; }
button.danger:not(:disabled), button.danger:not(:disabled) i { color: var(--x3-danger); }
button:disabled { color: #7587a0; cursor: default; }
button:disabled i { color: var(--x3-inactif); }
button:focus-visible { outline: 2px solid var(--x3-accent); outline-offset: -2px; }
@media (max-width: 600px) { .emplacement { margin-left: 0.5rem; } }
@media (prefers-reduced-motion: reduce) { .barre { transition: none; } }
</style>

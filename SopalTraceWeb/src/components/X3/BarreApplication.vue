<template>
  <header class="barre">
    <router-link to="/" class="marque" title="Accueil"><LogoSopalTrace class="logo" /><span>SopalTrace</span></router-link>
    <MenuNavigation :entrees="entrees" :chemin="chemin" />
    <div class="utilisateur">
      <div class="identite" data-test="identite">
        <strong>{{ identifiant }}</strong>
        <span>{{ role }}</span>
      </div>
      <span class="avatar" aria-hidden="true">{{ initiales }}</span>
      <button type="button" :title="titreDeconnexion" :aria-label="titreDeconnexion" data-test="deconnexion" @click="$emit('deconnexion')"><i class="pi pi-power-off"></i></button>
    </div>
  </header>
</template>

<script setup>
import { computed } from 'vue';
import LogoSopalTrace from '@/components/Shared/LogoSopalTrace.vue';
import MenuNavigation from './MenuNavigation.vue';

/** Barre du haut de tous les écrans : menu du rôle et utilisateur connecté. Elle remplace le menu latéral. */
const props = defineProps({
  /** Voir constants/navigation.js */
  entrees: { type: Array, default: () => [] },
  chemin: { type: String, default: '' },
  /** Compte Windows de la session (SOPAL\prenom.nom), sinon nom de l'utilisateur. */
  identifiant: { type: String, default: '' },
  role: { type: String, default: '' },
  titreDeconnexion: { type: String, default: 'Déconnexion' }
});
defineEmits(['deconnexion']);
/** « SOPAL\nada.belguith » et « Nada Belguith » donnent NB. */
const initiales = computed(() => props.identifiant.split('\\').pop().split(/[ .]/).filter(Boolean).map(n => n[0]).join('').slice(0, 2).toUpperCase());
</script>

<style scoped>
.barre { position: relative; z-index: 50; flex: none; display: flex; align-items: center; gap: 1.5rem; height: 4.75rem; padding: 0 1.25rem; background: #fff; border-bottom: 1px solid var(--x3-bordure); font-family: var(--x3-police); font-size: 1.1875rem; color: var(--x3-texte); }
.marque { display: flex; align-items: center; gap: 0.75rem; font-size: 1.4375rem; font-weight: 700; letter-spacing: -0.01em; color: var(--x3-titre); }
.logo { width: 2.5rem; height: 2.5rem; }
.utilisateur { display: flex; align-items: center; gap: 0.75rem; min-width: 0; margin-left: auto; }
.identite { min-width: 0; line-height: 1.3; text-align: right; }
.identite strong, .identite span { display: block; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.identite strong { font-weight: 600; color: var(--x3-titre); }
.identite span { font-size: 1.0625rem; color: var(--x3-discret); }
.avatar { flex: none; display: grid; place-items: center; width: 3rem; height: 3rem; border-radius: 50%; background: var(--x3-titre); color: #fff; font-size: 1.0625rem; font-weight: 600; }
button { flex: none; width: 3rem; height: 3rem; border-radius: var(--x3-rayon-petit); color: var(--x3-discret); font-size: 1.25rem; }
button:hover { background: var(--x3-survol); color: var(--x3-danger); }
button:focus-visible, .marque:focus-visible { outline: 2px solid var(--x3-accent); outline-offset: 1px; }
@media (max-width: 1100px) { .marque { order: 1; } .utilisateur { order: 2; } .barre { gap: 0.75rem; } }
@media (max-width: 600px) { .identite { display: none; } }
</style>

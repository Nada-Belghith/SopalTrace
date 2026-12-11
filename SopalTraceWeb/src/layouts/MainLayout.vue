<script setup>
import { computed } from 'vue';
import { useRoute } from 'vue-router';
import { useAuthStore } from '@/stores/authStore';
import BarreApplication from '@/components/X3/BarreApplication.vue';
import { useDroitsStore } from '@/stores/droitsStore';
import { menuPour } from '@/constants/navigation';

const authStore = useAuthStore();
const droitsStore = useDroitsStore();
const route = useRoute();

const menu = computed(() => menuPour(droitsStore.peut, authStore.userRole));

const titreDeconnexion = computed(() => authStore.lieASessionWindows ? 'Rouvrir mon espace (accès lié à la session Windows)' : 'Déconnexion');
</script>

<template>
  <div class="flex flex-col h-screen overflow-hidden bg-slate-50 font-sans">
    <BarreApplication :entrees="menu" :chemin="route.path"
                      :role="droitsStore.nomRole" :identifiant="authStore.identifiant"
                      :titre-deconnexion="titreDeconnexion" @deconnexion="authStore.logout()" />
    <!-- Écran migré (meta.ecran = 'x3') : il occupe toute la place et gère son propre défilement. -->
    <main class="flex-1 min-h-0" :class="route.meta.ecran === 'x3' ? 'overflow-hidden' : 'overflow-y-auto p-4 md:p-6 lg:p-8'">
      <router-view :key="$route.fullPath" />
    </main>
  </div>
</template>

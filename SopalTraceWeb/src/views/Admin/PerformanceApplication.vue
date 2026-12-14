<template>
  <EcranX3 titre="Performance" :fil="[{ libelle: 'Tous', to: '/' }, { libelle: 'Administration' }, { libelle: 'Performance' }]"
           :sections="SECTIONS" :actions="actions" @action="a => a.executer()">
    <SectionFiche id="periode" titre="Période">
      <ChampFiche v-model="periode" libelle="Afficher" :options="PERIODES" data-test="periode" @change="charger" />
      <ChampFiche libelle="Mis à jour" lecture :model-value="t ? heure(t.fin) : ''" data-test="mise-a-jour" />
      <ChampFiche libelle="Version" lecture :model-value="t?.version || ''" />
      <ChampFiche libelle="En service depuis" lecture :model-value="t ? duree(t.demarrage) : ''" />
    </SectionFiche>

    <div :class="{ 'opacity-60': chargement && t }">
      <SectionFiche id="etat" titre="Disponibilité">
        <IndicateurFiche libelle="État de l'application" :valeur="sante.libelle" :ton="sante.ton" data-test="sante">
          <i :class="sante.icone" aria-hidden="true"></i> {{ sante.detail }}
        </IndicateurFiche>
        <IndicateurFiche libelle="Base : données" :valeur="mo(t?.base?.donneesMo)" />
        <IndicateurFiche libelle="Base : journal" :valeur="mo(t?.base?.journalMo)" />
        <TableauFiche v-if="t?.sante?.length" :colonnes="COLONNES_SANTE" :lignes="t.sante" vide="Aucun contrôle.">
          <template #statut="{ ligne }">
            <span :class="classeSante(ligne.statut)"><i :class="ETATS_SANTE[ligne.statut]?.icone" aria-hidden="true"></i> {{ ETATS_SANTE[ligne.statut]?.libelle || ligne.statut }}</span>
          </template>
          <template #dureeMs="{ ligne }">{{ ms(ligne.dureeMs) }}</template>
        </TableauFiche>
      </SectionFiche>

      <SectionFiche id="indicateurs" titre="Indicateurs de la période">
        <IndicateurFiche libelle="Requêtes" :valeur="nombre(i?.requetes)">{{ nombre(i?.debitParMinute) }} par minute</IndicateurFiche>
        <IndicateurFiche libelle="Utilisateurs actifs" :valeur="nombre(i?.utilisateursActifs)">15 dernières minutes</IndicateurFiche>
        <IndicateurFiche libelle="Taux d'erreur serveur" :valeur="pourcent(i?.tauxErreur.valeur)" :ton="ton(i?.tauxErreur)" data-test="taux-erreur">
          <Etat :indicateur="i?.tauxErreur" /> {{ nombre(i?.erreurs5xx) }} erreur(s) 5xx · {{ nombre(i?.erreurs4xx) }} refus 4xx
        </IndicateurFiche>
        <IndicateurFiche libelle="Apdex (satisfaction)" :valeur="decimal(i?.apdex.valeur)" :ton="ton(i?.apdex)">
          <Etat :indicateur="i?.apdex" /> 1 = tous satisfaits
        </IndicateurFiche>
        <IndicateurFiche libelle="Temps de réponse médian" :valeur="ms(i?.p50Ms.valeur)">moyenne {{ ms(i?.moyenneMs) }}</IndicateurFiche>
        <IndicateurFiche libelle="Temps de réponse p95" :valeur="ms(i?.p95Ms.valeur)" :ton="ton(i?.p95Ms)" data-test="p95">
          <Etat :indicateur="i?.p95Ms" /> 95 % des requêtes plus rapides
        </IndicateurFiche>
        <IndicateurFiche libelle="Temps de réponse p99" :valeur="ms(i?.p99Ms.valeur)">maximum {{ ms(i?.maxMs) }}</IndicateurFiche>
      </SectionFiche>

      <SectionFiche id="evolution" titre="Évolution">
        <div class="courbes">
          <CourbeFiche titre="Requêtes" :points="serie('requetes')" :pas-minutes="t?.pasMinutes ?? 1" :formater="nombre" />
          <CourbeFiche titre="Erreurs serveur (5xx)" :points="serie('erreurs5xx')" :pas-minutes="t?.pasMinutes ?? 1" :formater="nombre" />
          <CourbeFiche titre="Temps de réponse p95" :points="serie('p95Ms')" :pas-minutes="t?.pasMinutes ?? 1" :formater="ms"
                       :seuil="t?.seuils.p95AlerteMs ?? null" seuil-libelle="Alerte" />
          <CourbeFiche titre="Processeur" :points="serie('cpuPourcent')" :pas-minutes="t?.pasMinutes ?? 1" :formater="pourcent"
                       :seuil="t?.seuils.cpuAlerte ?? null" seuil-libelle="Alerte" />
        </div>
        <p class="note">Une tranche = {{ pasLibelle }}. Survoler une courbe, ou la sélectionner et utiliser les flèches, pour lire chaque valeur.</p>
      </SectionFiche>

      <SectionFiche id="serveurs" titre="Serveurs">
        <TableauFiche :colonnes="COLONNES_SERVEURS" :lignes="t?.serveurs ?? []" vide="Aucune mesure depuis 5 minutes : l'API vient de démarrer.">
          <template #cpuPourcent="{ ligne }"><span :class="classeTon(ligne.cpuPourcent.etat)">{{ pourcent(ligne.cpuPourcent.valeur) }}</span></template>
          <template #memoireMo="{ ligne }">{{ mo(ligne.memoireMo) }}</template>
          <template #tasGcMo="{ ligne }">{{ mo(ligne.tasGcMo) }}</template>
          <template #fileAttente="{ ligne }"><span :class="classeTon(ligne.fileAttente.etat)">{{ nombre(ligne.fileAttente.valeur) }}</span></template>
        </TableauFiche>
      </SectionFiche>

      <SectionFiche v-for="c in CLASSEMENTS" :id="c.id" :key="c.id" :titre="c.titre">
        <TableauFiche :colonnes="COLONNES_ROUTES" :lignes="t?.[c.cle] ?? []" :vide="c.vide" :data-test="c.id">
          <template #requetes="{ ligne }">{{ nombre(ligne.requetes) }}</template>
          <template #tauxErreur="{ ligne }"><span :class="{ 'text-red-700 font-semibold': ligne.erreurs5xx }">{{ pourcent(ligne.tauxErreur) }} ({{ ligne.erreurs5xx }})</span></template>
          <template #p50Ms="{ ligne }">{{ ms(ligne.p50Ms) }}</template>
          <template #p95Ms="{ ligne }"><span :class="classeTon(etatP95(ligne.p95Ms))">{{ ms(ligne.p95Ms) }}</span></template>
          <template #p99Ms="{ ligne }">{{ ms(ligne.p99Ms) }}</template>
          <template #maxMs="{ ligne }">{{ ms(ligne.maxMs) }}</template>
        </TableauFiche>
      </SectionFiche>
    </div>
  </EcranX3>
</template>

<script setup>
import { computed, h, onBeforeUnmount, onMounted, ref } from 'vue';
import EcranX3 from '@/components/X3/EcranX3.vue';
import SectionFiche from '@/components/X3/SectionFiche.vue';
import ChampFiche from '@/components/X3/ChampFiche.vue';
import TableauFiche from '@/components/X3/TableauFiche.vue';
import IndicateurFiche from '@/components/X3/IndicateurFiche.vue';
import CourbeFiche from '@/components/X3/CourbeFiche.vue';
import { useAppToast } from '@/composables/useAppToast';
import performanceService from '@/services/performanceService';

/** Rafraîchissement automatique : les mesures sont enregistrées chaque minute. */
const ACTUALISATION_MS = 60000;
const PERIODES = [
  { valeur: '1h', libelle: 'Dernière heure' }, { valeur: '24h', libelle: 'Dernières 24 heures' },
  { valeur: '7j', libelle: '7 derniers jours' }, { valeur: '30j', libelle: '30 derniers jours' }
];
const CLASSEMENTS = [
  { id: 'lentes', cle: 'plusLentes', titre: 'Routes les plus lentes (p95)', vide: 'Aucune route avec au moins 5 requêtes.' },
  { id: 'erreurs', cle: 'enErreur', titre: 'Routes en erreur', vide: 'Aucune erreur serveur sur la période.' },
  { id: 'demandees', cle: 'plusDemandees', titre: 'Routes les plus demandées', vide: 'Aucune requête sur la période.' }
];
const SECTIONS = [
  { id: 'periode', libelle: 'Période' }, { id: 'etat', libelle: 'Disponibilité' }, { id: 'indicateurs', libelle: 'Indicateurs' },
  { id: 'evolution', libelle: 'Évolution' }, { id: 'serveurs', libelle: 'Serveurs' },
  ...CLASSEMENTS.map(c => ({ id: c.id, libelle: c.titre.replace(/^Routes /, '').replace(/ \(p95\)$/, '') }))
];
const COLONNES_ROUTES = [
  { cle: 'methode', libelle: 'Méthode', largeur: '6rem' }, { cle: 'route', libelle: 'Route' },
  { cle: 'requetes', libelle: 'Requêtes', largeur: '7rem' }, { cle: 'tauxErreur', libelle: 'Erreurs 5xx', largeur: '9rem' },
  { cle: 'p50Ms', libelle: 'Médiane', largeur: '7rem' }, { cle: 'p95Ms', libelle: 'p95', largeur: '7rem' },
  { cle: 'p99Ms', libelle: 'p99', largeur: '7rem' }, { cle: 'maxMs', libelle: 'Maximum', largeur: '7rem' }
];
const COLONNES_SERVEURS = [
  { cle: 'serveur', libelle: 'Serveur' }, { cle: 'cpuPourcent', libelle: 'Processeur' }, { cle: 'memoireMo', libelle: 'Mémoire' },
  { cle: 'tasGcMo', libelle: 'Mémoire .NET' }, { cle: 'threads', libelle: 'Threads' }, { cle: 'fileAttente', libelle: "File d'attente" },
  { cle: 'requetesEnCours', libelle: 'Requêtes en cours' }
];
const COLONNES_SANTE = [{ cle: 'nom', libelle: 'Contrôle', largeur: '14rem' }, { cle: 'statut', libelle: 'État', largeur: '11rem' }, { cle: 'description', libelle: 'Détail' }, { cle: 'dureeMs', libelle: 'Durée', largeur: '7rem' }];
const ETATS_SANTE = {
  Healthy: { libelle: 'Disponible', icone: 'pi pi-check-circle', ton: '' },
  Degraded: { libelle: 'Dégradé', icone: 'pi pi-exclamation-triangle', ton: 'attention' },
  Unhealthy: { libelle: 'Indisponible', icone: 'pi pi-times-circle', ton: 'alerte' }
};
/** Un état n'est jamais montré par la seule couleur : icône et mot l'accompagnent. */
const ETATS = {
  ok: { libelle: 'Bon', icone: 'pi pi-check-circle' },
  attention: { libelle: 'À surveiller', icone: 'pi pi-exclamation-triangle' },
  alerte: { libelle: 'Alerte', icone: 'pi pi-times-circle' }
};

const Etat = (props) => {
  const e = ETATS[props.indicateur?.etat];
  return e ? h('span', { class: 'etat' }, [h('i', { class: e.icone, 'aria-hidden': 'true' }), ` ${e.libelle} ·`]) : null;
};
Etat.props = ['indicateur'];

const toast = useAppToast();
const periode = ref('1h');
const t = ref(null);
const chargement = ref(false);
const i = computed(() => t.value?.indicateurs);

const charger = async () => {
  chargement.value = true;
  try {
    t.value = await performanceService.getTableau(periode.value);
  } catch (e) {
    toast.error(e.message);
  } finally {
    chargement.value = false;
  }
};

const nombre = v => (v === null || v === undefined ? '—' : Number(v).toLocaleString('fr-FR', { maximumFractionDigits: 1 }));
const decimal = v => (v === null || v === undefined ? '—' : Number(v).toLocaleString('fr-FR', { minimumFractionDigits: 2, maximumFractionDigits: 2 }));
const pourcent = v => (v === null || v === undefined ? '—' : `${Number(v).toLocaleString('fr-FR', { maximumFractionDigits: 2 })} %`);
const ms = v => (v === null || v === undefined ? '—' : v >= 1000 ? `${(v / 1000).toLocaleString('fr-FR', { maximumFractionDigits: 1 })} s` : `${Math.round(v)} ms`);
const mo = v => (v === null || v === undefined ? '—' : v >= 1024 ? `${(v / 1024).toLocaleString('fr-FR', { maximumFractionDigits: 1 })} Go` : `${Math.round(v)} Mo`);
const heure = iso => new Date(iso).toLocaleString('fr-FR', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' });
const duree = iso => {
  const minutes = Math.max(0, Math.round((Date.now() - new Date(iso).getTime()) / 60000));
  if (minutes < 60) return `${minutes} min`;
  if (minutes < 1440) return `${Math.floor(minutes / 60)} h ${minutes % 60} min`;
  return `${Math.floor(minutes / 1440)} j ${Math.floor((minutes % 1440) / 60)} h`;
};
const ton = ind => (ind?.etat === 'alerte' || ind?.etat === 'attention' ? ind.etat : '');
const classeTon = etat => ({ 'text-red-700 font-semibold': etat === 'alerte', 'text-amber-700 font-semibold': etat === 'attention' });
const classeSante = statut => classeTon(ETATS_SANTE[statut]?.ton);
const etatP95 = v => {
  const s = t.value?.seuils;
  return !s || v === null ? '' : v >= s.p95AlerteMs ? 'alerte' : v >= s.p95AttentionMs ? 'attention' : '';
};
const serie = cle => (t.value?.serie ?? []).map(p => ({ debut: p.debut, valeur: p[cle] }));
const pasLibelle = computed(() => {
  const pas = t.value?.pasMinutes ?? 1;
  return pas < 60 ? `${pas} minute${pas > 1 ? 's' : ''}` : `${pas / 60} heures`;
});

/** État global : le pire des contrôles de santé. */
const sante = computed(() => {
  const controles = t.value?.sante ?? [];
  if (!t.value) return { libelle: null, ton: '', icone: '', detail: '' };
  const pire = ['Unhealthy', 'Degraded'].find(s => controles.some(c => c.statut === s)) ?? 'Healthy';
  const etat = ETATS_SANTE[pire];
  const enDefaut = controles.filter(c => c.statut !== 'Healthy').map(c => c.nom);
  return { libelle: etat.libelle, ton: etat.ton, icone: etat.icone, detail: enDefaut.length ? enDefaut.join(', ') : `${controles.length} contrôle(s) au vert` };
});

const actions = computed(() => [
  { cle: 'actualiser', libelle: 'Actualiser', icone: 'pi pi-refresh', desactive: chargement.value, executer: charger }
]);

let minuterie;
onMounted(() => {
  charger();
  minuterie = setInterval(() => { if (!document.hidden) charger(); }, ACTUALISATION_MS);
});
onBeforeUnmount(() => clearInterval(minuterie));
</script>

<style scoped>
.courbes { grid-column: 1 / -1; display: grid; grid-template-columns: repeat(auto-fill, minmax(26rem, 1fr)); gap: 1.5rem 2rem; }
.note { grid-column: 1 / -1; margin: 0; color: var(--x3-discret); }
.etat { white-space: nowrap; }
</style>

<template>
  <EcranX3 titre="Profils et droits" :complement="creation ? 'Nouveau profil' : role?.label"
           :fil="[{ libelle: 'Tous', to: '/' }, { libelle: 'Administration' }, { libelle: 'Profils et droits' }]"
           :sections="role ? sections : []" :actions="actions" :navigation="liste.navigation.value" :enregistrement="creation ? 'nouveau' : role?.code"
           @naviguer="liste.naviguer" @action="a => a.executer()">
    <template #liste>
      <ListeSelection v-model:filtres="liste.filtres" titre="Profils" cle="code" :colonnes="COLONNES" :lignes="liste.lignes.value"
                      :selection="role?.code" :total="liste.total.value" :chargement="liste.chargement.value"
                      @selectionner="liste.selectionner" @filtrer="liste.rechercher(1)">
        <template #rights="{ ligne }">{{ ligne.rights.length }}</template>
      </ListeSelection>
    </template>

    <template #etat>
      <span v-if="role && !creation" class="text-slate-600">{{ role.users }} utilisateur{{ role.users > 1 ? 's' : '' }}</span>
    </template>

    <p v-if="!role" class="m-0 p-10 text-center text-sm text-slate-500">
      Choisissez un profil dans la liste pour voir et modifier ses droits{{ droitsStore.peut(DROITS.rolesDroits.creer) ? ', ou créez-en un avec « Nouveau profil »' : '' }}.
    </p>
    <form v-else data-test="droits" @submit.prevent>
      <p v-if="role.protected" class="protege" data-test="protege">
        Ce profil a plus de droits que le vôtre sur les utilisateurs ou les profils : vous pouvez le consulter, pas le modifier.
      </p>
      <SectionFiche id="general" titre="Général">
        <ChampFiche v-model="fiche.nom.value" libelle="Nom du profil" large obligatoire maxlength="100" :disabled="bloque" data-test="nom"
                    :aide="creation ? 'Une fois enregistré, il se donne aux employés dans l\'écran Utilisateurs.' : ''" />
        <CaseFiche v-bind="caseTout(tousLesCodes)" libelle="Tous les droits" data-test="tout" :aide="`${fiche.choisis.value.length} droits cochés sur ${tousLesCodes.length}`"
                   @update:model-value="v => fiche.definir(tousLesCodes, v)" />
      </SectionFiche>
      <SectionFiche v-for="m in modules" :id="m.code" :key="m.code" :titre="m.label">
        <template v-if="m.rights.length > 1" #entete>
          <CaseFiche v-bind="caseTout(codesDe(m))" libelle="Tout" :data-test="`tout-${m.code}`" @update:model-value="v => fiche.definir(codesDe(m), v)" />
        </template>
        <CaseFiche v-for="d in m.rights" :key="d.code" :model-value="!!fiche.coches[d.code]" :libelle="d.label" :data-test="d.code"
                   :disabled="bloque || fiche.estVerrouille(d.code)" :aide="raisonVerrou(d.code)"
                   @update:model-value="v => fiche.definir([d.code], v)" />
      </SectionFiche>
    </form>
  </EcranX3>
</template>

<script setup>
import { computed, onMounted, ref } from 'vue';
import EcranX3 from '@/components/X3/EcranX3.vue';
import ListeSelection from '@/components/X3/ListeSelection.vue';
import ChampFiche from '@/components/X3/ChampFiche.vue';
import SectionFiche from '@/components/X3/SectionFiche.vue';
import CaseFiche from '@/components/X3/CaseFiche.vue';
import { confirmer } from '@/composables/useConfirmation';
import { useAppToast } from '@/composables/useAppToast';
import { useDroitsRole } from '@/composables/useDroitsRole';
import { useListeSelection } from '@/composables/useListeSelection';
import { DROITS } from '@/constants/droits';
import droitsService from '@/services/droitsService';
import { useAuthStore } from '@/stores/authStore';
import { useDroitsStore } from '@/stores/droitsStore';

const COLONNES = [
  { cle: 'label', libelle: 'Profil', filtre: true },
  { cle: 'rights', libelle: 'Droits', largeur: '6rem' }
];

const NOUVEAU = { code: null, label: '', users: 0, rights: [], lockedRights: [], builtIn: false, protected: false };

const toast = useAppToast();
const authStore = useAuthStore();
const droitsStore = useDroitsStore();
const modules = ref([]);

const abandonnerSaisie = async () => {
  if (!fiche.modifie.value) return true;
  const { confirme } = await confirmer({
    titre: fiche.nom.value || 'Nouveau profil', message: 'Les modifications de ce profil ne sont pas enregistrées. Les abandonner ?',
    danger: true, libelleConfirmer: 'Abandonner'
  });
  return confirme;
};

/** Une dizaine de rôles : tous lus d'un coup, filtrés ici. */
const charger = async ({ label }) => {
  const ecran = await droitsService.getRoles();
  modules.value = ecran.modules;
  const items = ecran.roles.filter(r => r.label.toLowerCase().includes(label.trim().toLowerCase()));
  return { items, total: items.length, page: 1 };
};

const liste = useListeSelection({
  charger, cle: 'code', filtres: { label: '' }, peutQuitter: abandonnerSaisie, surErreur: e => toast.error(e.message)
});
const role = liste.selection;
const creation = computed(() => !!role.value && !role.value.code);
const codesDe = (module) => module.rights.map(d => d.code);
const tousLesCodes = computed(() => modules.value.flatMap(codesDe));

const fiche = useDroitsRole({
  role,
  droits: computed(() => modules.value.flatMap(m => m.rights)),
  enregistrer: (code, saisie) => (code ? droitsService.enregistrer(code, saisie) : droitsService.creer(saisie)),
  surEnregistre: (aJour) => {
    const cree = creation.value;
    role.value = aJour;
    liste.rechercher();
    // Son propre rôle : le menu suit aussitôt.
    if (aJour.code === authStore.userRole) droitsStore.charger();
    toast.success(cree
      ? `Profil « ${aJour.label} » créé : donnez-le aux employés dans l'écran Utilisateurs.`
      : `Profil « ${aJour.label} » enregistré. Ses droits s'appliquent dès maintenant.`);
  },
  surErreur: e => toast.error(e.message)
});

const nouveau = async () => {
  if (await abandonnerSaisie()) role.value = { ...NOUVEAU };
};

const supprimer = async () => {
  const { code, label } = role.value;
  const { confirme } = await confirmer({
    titre: label, message: 'Supprimer ce profil ? Il ne sera plus proposé dans l\'écran Utilisateurs.', danger: true, libelleConfirmer: 'Supprimer'
  });
  if (!confirme) return;
  try {
    await droitsService.supprimer(code);
    role.value = null;
    toast.success(`Profil « ${label} » supprimé.`);
    liste.rechercher();
  } catch (e) {
    toast.error(e.message);
  }
};

const raisonVerrou = (code) => {
  if (role.value.protected || !fiche.estVerrouille(code)) return '';
  return fiche.coches[code]
    ? 'Verrouillé : aucun autre profil attribué à un utilisateur actif ne gère tous les accès'
    : 'Vous n\'avez pas ce droit : vous ne pouvez pas le donner';
};

const peutModifier = computed(() => !role.value?.protected && droitsStore.peut(creation.value ? DROITS.rolesDroits.creer : DROITS.rolesDroits.modifier));
const bloque = computed(() => !peutModifier.value || fiche.enCours.value);
const caseTout = (codes) => {
  const { tout, partiel } = fiche.etat(codes);
  return { modelValue: tout, partiel, disabled: bloque.value || codes.every(fiche.estVerrouille) };
};

const sections = computed(() => [{ id: 'general', libelle: 'Général' }, ...modules.value.map(m => ({ id: m.code, libelle: m.label }))]);

const actions = computed(() => [
  ...(role.value && peutModifier.value ? [
    { cle: 'enregistrer', libelle: 'Enregistrer', principale: true, desactive: !fiche.enregistrable.value, executer: fiche.enregistrer },
    { cle: 'annuler', libelle: 'Annuler les modifications', icone: 'pi pi-undo', desactive: !fiche.modifie.value, executer: fiche.annuler }
  ] : []),
  ...(droitsStore.peut(DROITS.rolesDroits.creer) ? [
    { cle: 'nouveau', libelle: 'Nouveau profil', icone: 'pi pi-plus', desactive: creation.value, executer: nouveau }
  ] : []),
  ...(droitsStore.peut(DROITS.rolesDroits.supprimer) ? [{
    cle: 'supprimer', icone: 'pi pi-trash', danger: true, executer: supprimer,
    libelle: role.value?.builtIn ? 'Profil d\'origine : ne se supprime pas' : 'Supprimer le profil',
    desactive: !role.value || creation.value || role.value.builtIn || role.value.protected || fiche.enCours.value
  }] : []),
  { cle: 'actualiser', libelle: 'Actualiser', icone: 'pi pi-refresh', desactive: liste.chargement.value || creation.value, executer: liste.rafraichir }
]);

onMounted(() => liste.rechercher(1));
</script>

<style scoped>
.protege { margin: 0 0 1rem; padding: 0.875rem 1.25rem; border-radius: var(--x3-rayon); background: #fff3d6; color: #7a4d00; }
</style>

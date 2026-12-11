import { computed, reactive, ref, watch } from 'vue';

const memes = (a, b) => a.length === b.length && a.every(x => b.includes(x));

/**
 * Saisie du rôle affiché dans l'écran « Profils et droits » : son nom et ses cases.
 * @param {object} options
 * @param {import('vue').Ref<object|null>} options.role rôle affiché ({ code, label, rights, lockedRights }) ; code null : rôle à créer
 * @param {import('vue').Ref<{ code: string, requires?: string }[]>} options.droits tous les droits ; requires : droit de
 *   consultation coché avec celui-ci, et qui le décoche avec lui
 * @param {(code: string|null, saisie: { label: string, rights: string[], displayedRights: string[] }) => Promise<object>} options.enregistrer
 *   renvoie le rôle à jour
 * @param {(role: object) => void} options.surEnregistre
 * @param {(erreur: Error) => void} options.surErreur
 */
export function useDroitsRole({ role, droits, enregistrer: envoyer, surEnregistre, surErreur }) {
  /** { [code du droit]: true } */
  const coches = reactive({});
  const nom = ref('');
  const enCours = ref(false);

  const annuler = () => {
    nom.value = role.value?.label ?? '';
    Object.keys(coches).forEach(c => delete coches[c]);
    role.value?.rights.forEach(c => { coches[c] = true; });
  };
  watch(role, annuler, { immediate: true });

  const choisis = computed(() => Object.keys(coches).filter(c => coches[c]));
  const modifie = computed(() => !!role.value && (nom.value.trim() !== role.value.label || !memes(choisis.value, role.value.rights)));
  const enregistrable = computed(() => modifie.value && !!nom.value.trim() && !enCours.value);
  const estVerrouille = (code) => !!role.value?.lockedRights.includes(code);

  /** Coche ou décoche des droits avec ceux qui en dépendent ; un droit verrouillé ne change pas. */
  const definir = (codes, valeur) => {
    const lies = droits.value.filter(d => d.requires && codes.includes(valeur ? d.code : d.requires)).map(d => (valeur ? d.requires : d.code));
    [...codes, ...lies].filter(c => !estVerrouille(c)).forEach(c => { coches[c] = valeur; });
  };

  /** État d'une case « Tout » : { tout, partiel }. */
  const etat = (codes) => {
    const nombre = codes.filter(c => coches[c]).length;
    return { tout: codes.length > 0 && nombre === codes.length, partiel: nombre > 0 && nombre < codes.length };
  };

  const enregistrer = async () => {
    enCours.value = true;
    try {
      surEnregistre(await envoyer(role.value.code, { label: nom.value.trim(), rights: choisis.value, displayedRights: role.value.rights }));
    } catch (e) {
      surErreur(e);
    } finally {
      enCours.value = false;
    }
  };

  return { nom, coches, choisis, enCours, modifie, enregistrable, estVerrouille, definir, etat, annuler, enregistrer };
}

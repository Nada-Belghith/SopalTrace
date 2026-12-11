import { computed, reactive, ref } from 'vue';

/**
 * Liste paginée et enregistrement choisi d'un écran de gestion (EcranX3 + ListeSelection).
 * @param {object} options
 * @param {(criteres: object) => Promise<{ items: object[], total: number, page: number }>} options.charger filtres, page et pageSize
 * @param {string} options.cle champ qui identifie un enregistrement
 * @param {object} options.filtres valeurs initiales
 * @param {number} [options.taillePage]
 * @param {() => Promise<boolean>} [options.peutQuitter] faux : l'utilisateur garde sa saisie en cours
 * @param {(erreur: Error) => void} options.surErreur
 */
export function useListeSelection({ charger, cle, filtres: initiaux, taillePage = 50, peutQuitter = async () => true, surErreur }) {
  const lignes = ref([]);
  const total = ref(0);
  const page = ref(1);
  const chargement = ref(false);
  const selection = ref(null);
  const filtres = reactive({ ...initiaux });
  const nombrePages = computed(() => Math.max(1, Math.ceil(total.value / taillePage)));

  let derniere = 0;
  const rechercher = async (p = page.value) => {
    const numero = ++derniere;
    chargement.value = true;
    try {
      const resultat = await charger({ ...filtres, page: p, pageSize: taillePage });
      // Une réponse lente ne remplace pas celle d'une recherche plus récente.
      if (numero !== derniere) return;
      lignes.value = resultat.items;
      total.value = resultat.total;
      page.value = resultat.page;
    } catch (e) {
      if (numero === derniere) surErreur(e);
    } finally {
      if (numero === derniere) chargement.value = false;
    }
  };

  const trouver = (id) => lignes.value.findIndex(l => l[cle] === id);

  /** Recharge la liste et l'enregistrement affiché (s'il est dans la page). */
  const rafraichir = async () => {
    if (!await peutQuitter()) return;
    await rechercher();
    const i = trouver(selection.value?.[cle]);
    if (i >= 0) selection.value = lignes.value[i];
  };

  const selectionner = async (ligne) => {
    if (selection.value?.[cle] === ligne[cle] || !await peutQuitter()) return;
    selection.value = ligne;
  };

  /** Rang de l'enregistrement affiché dans toute la liste ; -1 s'il n'est pas dans la page. */
  const rang = computed(() => {
    const i = trouver(selection.value?.[cle]);
    return i < 0 ? -1 : (page.value - 1) * taillePage + i;
  });
  const navigation = computed(() => ({
    premier: total.value > 0 && rang.value !== 0,
    precedent: rang.value > 0,
    suivant: rang.value >= 0 && rang.value < total.value - 1,
    dernier: total.value > 0 && rang.value !== total.value - 1
  }));

  /** @param {'premier'|'precedent'|'suivant'|'dernier'} sens change de page si nécessaire */
  const naviguer = async (sens) => {
    if (!navigation.value[sens]) return;
    const cible = { premier: 0, precedent: rang.value - 1, suivant: rang.value + 1, dernier: total.value - 1 }[sens];
    if (!await peutQuitter()) return;
    const pageCible = Math.floor(cible / taillePage) + 1;
    if (pageCible !== page.value) await rechercher(pageCible);
    const ligne = lignes.value[cible % taillePage];
    if (ligne) selection.value = ligne;
  };

  return { lignes, total, page, nombrePages, chargement, filtres, selection, navigation, rechercher, rafraichir, selectionner, naviguer };
}

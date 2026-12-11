import { DROITS } from '@/constants/droits';
import { useDroitsStore } from '@/stores/droitsStore';

/** Droits d'écriture de chaque catégorie de document (celles de /hub) ; même règle que DroitsDocument.cs dans l'API. */
const PAR_CATEGORIE = {
  MODELE_FAB: DROITS.modelesFabrication,
  PLAN_FAB: DROITS.plansFabrication,
  VM: DROITS.verifMachine,
  ECH: DROITS.echantillonnage,
  // Une structure n'a pas de droit d'archivage à part : c'est une modification.
  PRC_STRUCT: { ...DROITS.structures, archiver: DROITS.structures.modifier }
};

/**
 * Actions permises sur un document ({ category, statut }), pour afficher ou non ses boutons.
 * @param {'MODELE_FAB'|'PLAN_FAB'} fabrication ce que désigne la catégorie « FAB » sur cet écran
 */
export function useActionsDocument(fabrication = 'PLAN_FAB') {
  const store = useDroitsStore();
  const droitsDe = ({ category }) => PAR_CATEGORIE[category === 'FAB' ? fabrication : category] ?? DROITS.plansControle;
  const peut = (...droits) => store.peut(...droits.filter(Boolean));

  return {
    /** Un brouillon appartient encore à la création. */
    peutModifier: (d) => (d.statut === 'BROUILLON' ? peut(droitsDe(d).creer, droitsDe(d).modifier) : peut(droitsDe(d).modifier)),
    peutArchiver: (d) => peut(droitsDe(d).archiver),
    peutSupprimer: (d) => peut(droitsDe(d).supprimer)
  };
}

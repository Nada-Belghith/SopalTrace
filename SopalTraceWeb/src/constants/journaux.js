/** Actions du journal (miroir d'ActionsAudit côté serveur). */
export const ACTIONS_AUDIT = Object.freeze({
  INSERT: 'Création',
  UPDATE: 'Modification',
  DELETE: 'Suppression',
  REFUS: 'Accès refusé',
  EXPORT: 'Téléchargement'
});

const jour = (date) => [date.getFullYear(), date.getMonth() + 1, date.getDate()].map(n => String(n).padStart(2, '0')).join('-');

/** Périodes proposées ; jours : nombre de jours, aujourd'hui compris. */
export const PERIODES = Object.freeze([
  { cle: 'jour', libelle: 'Aujourd\'hui', jours: 1 },
  { cle: 'semaine', libelle: '7 derniers jours', jours: 7 },
  { cle: 'mois', libelle: '30 derniers jours', jours: 30 },
  { cle: 'tout', libelle: 'Depuis le début' }
]);

/** Premier jour d'une période (AAAA-MM-JJ) ; undefined : depuis le début. */
export const debutPeriode = (cle, aujourdhui = new Date()) => {
  const jours = PERIODES.find(p => p.cle === cle)?.jours;
  return jours && jour(new Date(aujourdhui.getFullYear(), aujourdhui.getMonth(), aujourdhui.getDate() - jours + 1));
};

/** Retire les critères vides, que le serveur prendrait pour des valeurs. */
export const sansVides = (criteres) => Object.fromEntries(Object.entries(criteres).filter(([, v]) => v !== '' && v != null));

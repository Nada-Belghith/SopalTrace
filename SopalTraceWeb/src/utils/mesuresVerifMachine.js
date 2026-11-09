/**
 * Mesures obligatoires d'une vérification machine : la pression d'entrée et le ΔP (ou la fuite) affichés sont à saisir
 * sur chaque point où l'écran les propose, c'est-à-dire les lignes « risques » (seulement les lignes étalon quand la
 * machine sépare ses tableaux), sauf si la machine est sans pression ou sans ΔP.
 *
 * @param {Array} lignesRisques lignes risques du plan (groups[].periodiciteMachineId, groups[].rows[].id)
 * @param {Object} config configuration de la machine (sansPression, sansDeltaP, tablesEtalonSeparees)
 * @param {Array|null} idsMoment périodicités du moment contrôlé (null : toutes)
 * @param {Array} reponses réponses saisies (documentVerifMachineEcheanceId, pressionEntree, fuiteAffichee)
 * @returns {number} nombre de points dont une mesure obligatoire est vide
 */
export function mesuresManquantes(lignesRisques, config, idsMoment, reponses) {
  const pression = !config?.sansPression
  const dp = pression && !config?.sansDeltaP
  if (!pression && !dp) return 0

  const vide = v => v === null || v === undefined || v === ''
  const parPoint = new Map((reponses || []).map(r => [r.documentVerifMachineEcheanceId, r]))
  let manquants = 0
  for (const ligne of lignesRisques || []) {
    if (config?.tablesEtalonSeparees && !ligne.isEtalon) continue
    for (const groupe of ligne.groups || []) {
      if (idsMoment && !idsMoment.includes(groupe.periodiciteMachineId)) continue
      for (const row of groupe.rows || []) {
        if (!row.id) continue
        const r = parPoint.get(row.id)
        if ((pression && vide(r?.pressionEntree)) || (dp && vide(r?.fuiteAffichee))) manquants++
      }
    }
  }
  return manquants
}

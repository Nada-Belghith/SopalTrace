import apiClient from './apiClient';

// Un classeur de plusieurs milliers de lignes prend plus de temps qu'un appel courant.
const DELAI_EXPORT = 120000;
const exporter = (url, params) => apiClient.get(url, { params, responseType: 'blob', timeout: DELAI_EXPORT }).then(r => r.data);

/** Écran « Journaux », en lecture seule. */
const journauxService = {
  /**
   * Une ligne par action d'un utilisateur : { lignes: [{ id, date, utilisateurId, utilisateur, action, objet, nom, fonction, adresseIp, nombreLignes }], total, page }.
   * @param {{ du?: string, au?: string, utilisateur?: string, action?: string, objet?: string, texte?: string, page?: number, taillePage?: number }} criteres
   */
  getModifications: (criteres) => apiClient.get('/journaux/modifications', { params: criteres }).then(r => r.data),

  /** { operation, lignes: [{ objet, nom, action, champs: [{ champ, avant, apres }] }] } */
  getModification: (id) => apiClient.get(`/journaux/modifications/${id}`).then(r => r.data),

  /** Types d'objets présents dans le journal : [{ valeur, libelle }]. */
  getObjets: () => apiClient.get('/journaux/objets').then(r => r.data),

  exporterModifications: (criteres) => exporter('/journaux/modifications/export', criteres),

  /** @param {{ from?: string, to?: string, matricule?: string, action?: string, page?: number, pageSize?: number }} criteres */
  getConnexions: (criteres) => apiClient.get('/journaux/connexions', { params: criteres }).then(r => r.data),

  exporterConnexions: (criteres) => exporter('/journaux/connexions/export', criteres)
};

export default journauxService;

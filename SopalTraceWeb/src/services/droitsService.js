import apiClient from './apiClient';

const droitsService = {
  /** Droits de l'utilisateur connecté : { role, nomRole, droits: ['MAGASIN.PREPARATION', …] }. */
  getMiens: () => apiClient.get('/droits/miens').then(r => r.data),

  /** Écran « Profils et droits » : { modules: [{ code, label, rights }], roles: [{ code, label, users, rights, lockedRights, builtIn, protected }] }. */
  getRoles: () => apiClient.get('/droits/roles').then(r => r.data),

  /** @param {{ label: string, rights: string[] }} role renvoyé avec son code, choisi par le serveur */
  creer: (role) => apiClient.post('/droits/roles', role).then(r => r.data),

  /**
   * @param {string} code
   * @param {{ label: string, rights: string[], displayedRights: string[] }} role rights : tous les droits cochés ;
   *   displayedRights : ceux affichés avant la saisie (409 s'ils ont changé entre-temps)
   */
  enregistrer: (code, role) => apiClient.put(`/droits/roles/${encodeURIComponent(code)}`, role).then(r => r.data),

  supprimer: (code) => apiClient.delete(`/droits/roles/${encodeURIComponent(code)}`)
};

export default droitsService;

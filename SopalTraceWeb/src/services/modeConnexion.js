/**
 * Mode de connexion de la session en cours, lu par tout ce qui appelle l'API.
 * - 'windows' : session Windows à chaque requête (le navigateur fournit la preuve lui-même), sans jeton ;
 * - 'form'    : matricule et mot de passe, jeton JWT.
 */
export const MODE_WINDOWS = 'windows';
export const MODE_FORMULAIRE = 'form';

const API = import.meta.env.VITE_API_URL || '/api';
/**
 * Adresse de l'API en mode Windows, si elle diffère. Utile en NTLM (poste de développement, IIS local) : il authentifie la
 * connexion réseau et ne traverse pas bien un relais ; le navigateur appelle alors l'API directement.
 */
const API_WINDOWS = import.meta.env.VITE_API_WINDOWS_URL || API;

/** Refus de l'accès Windows lui-même (et non d'une simple action) : la session doit être quittée. */
export const REFUS_ACCES_WINDOWS = ['NTLM_REFUSE', 'DOMAINE_NON_AUTORISE', 'ECHEC_KERBEROS', 'COMPTE_WINDOWS_NON_ASSOCIE', 'COMPTE_DESACTIVE'];

/** @param {{ methode?: string } | null} user utilisateur enregistré par authStore */
export const modeDe = (user) => (user?.methode === 'WINDOWS' ? MODE_WINDOWS : MODE_FORMULAIRE);

export const modeCourant = () => {
  try {
    return modeDe(JSON.parse(localStorage.getItem('user')));
  } catch {
    return MODE_FORMULAIRE;
  }
};

export const adresseApi = (mode = modeCourant()) => (mode === MODE_WINDOWS ? API_WINDOWS : API);

/** En-têtes d'authentification : jamais de jeton en mode Windows, jamais X-Auth-Mode en mode formulaire. */
export const enTetesAuthentification = (mode = modeCourant()) => {
  if (mode === MODE_WINDOWS) return { 'X-Auth-Mode': 'windows' };
  const token = localStorage.getItem('token');
  return token ? { Authorization: `Bearer ${token}` } : {};
};

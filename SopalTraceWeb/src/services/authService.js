import axios from 'axios';
import apiClient from './apiClient';
import { MODE_WINDOWS, adresseApi, enTetesAuthentification } from './modeConnexion';

export const authService = {
  /**
   * Profil de la session Windows (test d'entrée du mode Windows). Aucun jeton n'est renvoyé : le navigateur prouve son
   * identité à chaque requête, en plaçant lui-même son ticket Kerberos dans l'en-tête Authorization.
   * Appel direct, hors apiClient : le mode n'est pas encore choisi.
   * Erreurs : 404 (désactivée), 401 (aucun ticket présenté), 403 (refus motivé, champ code).
   */
  async loginWindows() {
    const response = await axios.get(`${adresseApi(MODE_WINDOWS)}/auth/windows`, {
      headers: enTetesAuthentification(MODE_WINDOWS),
      withCredentials: true,
      timeout: 15000
    });
    return response.data;
  },

  /**
   * Connexion avec matricule et mot de passe
   */
  async login(matricule, motDePasse) {
    const response = await apiClient.post('/auth/login', {
      matricule,
      motDePasse
    });
    return response.data;
  },

  /**
   * Demande d'accès : réponse identique dans tous les cas (le serveur ne confirme pas l'existence du matricule)
   */
  async register(matricule, email) {
    const response = await apiClient.post('/auth/register', {
      matricule,
      email
    });
    return response.data;
  },

  /**
   * Activation du compte : jeton du lien reçu par e-mail (usage unique) et mot de passe choisi
   */
  async setupPassword(token, nouveauMotDePasse) {
    const response = await apiClient.post('/auth/setup-password', {
      token,
      nouveauMotDePasse
    });
    return response.data;
  },

  /**
   * Déconnexion
   */
  async logout() {
    const response = await apiClient.post('/auth/logout');
    return response.data;
  },

  /**
   * Rafraîchissement du token
   */
  async refreshToken(token) {
    const response = await apiClient.post('/auth/refresh', { token });
    return response.data;
  },

  /**
   * Demande de réinitialisation de mot de passe (envoi code)
   */
  async forgotPassword(email) {
    const response = await apiClient.post('/auth/forgot-password', { email });
    return response.data;
  },

  /**
   * Réinitialisation effective du mot de passe avec le code reçu
   */
  async resetPassword(email, code, nouveauMotDePasse) {
    const response = await apiClient.post('/auth/reset-password', {
      email,
      code,
      nouveauMotDePasse
    });
    return response.data;
  }
};

# Authentification de SopalTrace

Deux modes, choisis à chaque requête par son en-tête :

| | Session Windows | Formulaire |
|---|---|---|
| Pour qui | employé ayant un `CompteWindows` | employé sans `CompteWindows` |
| En-tête envoyé | `X-Auth-Mode: windows` | `Authorization: Bearer <jeton>` |
| Preuve | ticket Kerberos, fourni par le navigateur à chaque requête | jeton JWT d'une heure |
| Renouvellement | aucun | cookie de 7 jours, illisible par JavaScript |

Un administrateur ayant un compte Windows garde les deux. Sans aucun de ces en-têtes, la requête est traitée comme une
requête du formulaire : un poste hors domaine ne voit donc jamais de fenêtre d'identification Windows.

Le rôle vient toujours de SopalTrace (`UtilisateursApp`), jamais de l'Active Directory ni de l'ERP. Ce que chaque rôle peut
faire : [DROITS.md](DROITS.md).

## Session Windows : ce que fait l'API à chaque requête

1. Le serveur (Kestrel ou IIS) vérifie le ticket et donne un nom : `SOPAL\prenom.nom`.
2. Protocole : Kerberos obligatoire (NTLM seulement si `AutoriserNtlm`, réservé au développement).
3. Domaine : dans `Auth:Windows:Domaines`.
4. Un accès SopalTrace existe pour l'employé qui a ce `CompteWindows`.
5. L'employé est actif (`Employe.Actif`).
6. Le compte est actif. Un compte « invité » est activé à ce moment.

Les étapes 4 à 6 sont gardées en mémoire 30 secondes au plus. Un changement fait dans l'écran Administration s'applique
aussitôt ; un changement fait directement en base, en 30 secondes. Un refus n'est jamais gardé.

L'identité Windows est ensuite **remplacée** par l'identité SopalTrace (identifiant, matricule, rôle) : un groupe AD nommé
comme un rôle ne donne donc aucun droit. Si un contrôle échoue, la réponse est 403 sur toutes les routes, avec un code.

## Ouverture de l'application

- `GET /api/auth/windows` renvoie le profil (nom, rôle, matricule, compte Windows), sans jeton ni cookie.
- Le front l'appelle à l'ouverture de l'application et sur la page de connexion.

| Réponse | Suite |
|---|---|
| 200 | l'espace du rôle s'ouvre |
| 401, ou 403 lié au poste (`NTLM_REFUSE`, `DOMAINE_NON_AUTORISE`, `ECHEC_KERBEROS`) | formulaire ; nouvel essai automatique après 24 h sur ce poste |
| 403 `COMPTE_WINDOWS_NON_ASSOCIE` ou `COMPTE_DESACTIVE` | message et formulaire ; nouvel essai à chaque visite |
| 404 | connexion Windows désactivée sur le serveur : formulaire |

## Déconnexion

| | Effet |
|---|---|
| Utilisateur Windows | aucune session à fermer : son espace se rouvre. Pour changer de personne, changer de session Windows |
| Administrateur Windows | formulaire, avec le bouton « Revenir à ma session Windows » (dans cet onglet) |
| Formulaire | jeton effacé, cookie révoqué, formulaire |

« Fermer les sessions » n'agit que sur le formulaire. Pour couper un utilisateur Windows, désactiver son compte.

## Journal (`JournalConnexions`)

- `CONNEXION_WINDOWS` : une ligne à la première requête, puis une nouvelle seulement après 30 minutes sans requête, une
  déconnexion ou une modification du compte.
- `CONNEXION_WINDOWS_ECHEC` : chaque refus ; un même refus répété est écrit une fois par 30 secondes au plus.

## Limite connue

Le profil est gardé dans la mémoire de l'API : avec plusieurs instances, une désactivation s'applique aussitôt sur celle qui
la reçoit, et en 30 secondes au plus sur les autres.

## Dans le code

- Choix du mode : `SopalTrace.Api/Authentification/AuthentificationWindows.cs`
- Identité SopalTrace : `SopalTrace.Api/Authentification/TransformationIdentiteWindows.cs`
- Contrôles : `SopalTrace.Application/Services/AuthWindowsService.cs`
- Mémoire et journal : `SopalTrace.Infrastructure/Services/Security/MemoireAccesWindows.cs`
- Front : `src/services/modeConnexion.js`, `src/services/apiClient.js`, `src/stores/authStore.js`
- Tests : `SopalTrace.Api.Tests`

Installation sur un serveur : [INSTALLATION.md](../SopalTraceApp/deploy/INSTALLATION.md).

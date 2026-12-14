# Installation de SopalTrace sur un serveur

Deux façons d'héberger SopalTrace, toutes deux construites et éprouvées par la CI ; rien n'est compilé sur place :

| | Docker | IIS (Windows Server) |
|---|---|---|
| Livraison | images sur GitHub Container Registry + `sopaltrace-<version>.zip` | `sopaltrace-iis-<version>.zip` |
| Base | SQL Server dans un conteneur | SQL Server (Express ou autre), même serveur ou serveur à part |
| Conversion PDF | service `gotenberg` inclus | service Gotenberg à fournir (voir « Documents générés ») |
| Installation | « Première installation » ci-dessous | « Installation sous IIS » ci-dessous |

## Contenu de la livraison

| Fichier | Rôle |
|---|---|
| `docker-compose.prod.yml` | SQL Server, API, front (nginx), conversion PDF (Gotenberg) et initialisation de la base |
| `.env.prod.example` | modèle de configuration à copier en `.env` |
| `docker-compose.https.yml` + `nginx-https.conf` | HTTPS (redirection HTTP → HTTPS, HSTS) quand le certificat est disponible |
| `docker-compose.windows.yml` | connexion Windows sans saisie (Kerberos), facultative |
| `iis/` | `web.config` de l'API et du front, pour IIS avec connexion Windows |
| `sql/` | scripts de la base : `01` schéma, `02` référentiels (production), `03` copie Sage et `04` démonstration (recette uniquement) |

## Première installation

```bash
cp .env.prod.example .env          # puis compléter les secrets
docker login ghcr.io               # si images privées : jeton GitHub avec le droit « read:packages »
docker compose -f docker-compose.prod.yml pull
docker compose -f docker-compose.prod.yml --profile init run --rm init-db
docker compose -f docker-compose.prod.yml up -d
```

Vérification : `http://<serveur>/api/health` répond `Healthy`, puis la page de connexion s'affiche.

### Premier administrateur

Toute inscription est une demande validée par un administrateur. Le tout premier administrateur est donc
désigné à l'installation, en pré-attribuant le rôle à son matricule Sage :

Requête à exécuter sur la base `SopalTraceDB` (SSMS, ou `sqlcmd` dans le conteneur `sqlserver`
avec l'utilisateur `sa` et le mot de passe `DB_PASSWORD` du fichier `.env`) :

```sql
INSERT INTO dbo.PreassignedRole (EmployeId, RoleId, AssignedBy)
SELECT e.Id, r.Id, 'INSTALLATION'
FROM dbo.Employe e JOIN dbo.AppRole r ON r.Code = 'ADMIN' WHERE e.Matricule = '<matricule>';
```

Cette personne s'inscrit ensuite depuis la page d'inscription (matricule + e-mail de l'ERP) et reçoit
directement son lien d'activation. Les autres comptes se gèrent ensuite dans « Gestion des habilitations » :
validation ou refus motivé des demandes, rôles pré-attribués avant l'inscription.

## Installation sous IIS (Windows Server)

Paquet `sopaltrace-iis-<version>.zip` (page « Releases » du dépôt) :

| Dossier | Contenu |
|---|---|
| `api/` | API publiée (lancée par IIS avec `dotnet SopalTrace.Api.dll`) |
| `web/` | front compilé |
| `iis/` | `installer-iis.ps1`, `mettre-a-jour-iis.ps1`, `web.config` de l'API (connexion Windows) et du front |
| `scripts-sauvegarde/` | sauvegardes automatiques (voir « Sauvegardes de la base ») |
| `sql/` | `01` et `02` (base neuve) et `Migrations/` (base existante) |

**Prérequis**, installés une fois par la DSI : rôle IIS, **Hosting Bundle .NET 10** (après IIS), **URL Rewrite**,
**Application Request Routing 3**, `sqlcmd`, et SQL Server (Express suffit). Windows Server 2016 ou plus récent
(IIS 10, Windows PowerShell 5.1). Le script les vérifie et liste ce qui manque.

Décompresser le paquet, puis dans Windows PowerShell **en tant qu'administrateur**, depuis le dossier `iis` :

```powershell
# SQL Server Express sur le même serveur
.\installer-iis.ps1 -AdresseSite 'http://sopaltrace.sopal.local' -MatriculeAdmin '<matricule Sage>'

# SQL Server sur un autre serveur : compte du domaine pour le pool (le même que celui du SPN si connexion Windows)…
.\installer-iis.ps1 -ServeurSql 'SRV-SQL\SQLEXPRESS' -ComptePool 'SOPAL\svc-sopaltrace' -MotDePassePool '…'
# … ou compte SQL créé par l'administrateur de la base
.\installer-iis.ps1 -ServeurSql 'SRV-SQL\SQLEXPRESS' -CompteSql 'sopaltrace_app' -MotDePasseSql '…'
```

Le script crée la base (`01` + `02`) si elle n'existe pas, deux pools et deux sites (`SopalTrace-Web` sur le port 80,
qui relaie `/api` vers `SopalTrace-Api` sur le port 5000, fermé au réseau), `appsettings.Production.json` avec une clé
JWT générée (lisible seulement par les administrateurs et le pool), puis vérifie que tout répond. Il est rejouable.

- Accès SQL du pool : lecture, écriture et procédures stockées (`db_datareader`, `db_datawriter`, `EXECUTE`), ni
  `db_owner` ni administrateur du serveur. Un compte SQL fourni (`-CompteSql`) doit avoir les mêmes droits.
- Options : `-ConnexionWindows -Domaines SOPAL,SOPAL.BIZ` (voir « Connexion Windows »), `-GotenbergUrl` (PDF),
  `-PortFront`, `-PortApi`, `-Racine` (défaut `C:\SopalTrace`).
- À compléter ensuite dans `C:\SopalTrace\api\appsettings.Production.json` : `EmailSettings` (serveur SMTP de Sopal).
- Puis installer les sauvegardes, avec le compte du pool pour que `/api/health` les surveille :
  `C:\SopalTrace\scripts-sauvegarde\installer-sauvegardes.ps1 -Dossier 'D:\Sauvegardes\SopalTrace' -CompteApplication 'IIS AppPool\SopalTrace-Api'`
  (avec `-ComptePool`, donner ce compte à la place).
- Journaux de l'API : `C:\SopalTrace\api\logs` ; erreurs de démarrage : Observateur d'événements, journal Application.

**Mise à jour** : décompresser le nouveau paquet, puis depuis son dossier `iis` :

```powershell
.\mettre-a-jour-iis.ps1 -DossierSauvegardes 'D:\Sauvegardes\SopalTrace'
```

Sauvegarde complète vérifiée, API hors ligne (page « mise à jour en cours »), migrations de `sql\Migrations`, copie de
la nouvelle version (l'ancienne est gardée dans `api.precedente` et `web.precedente`), redémarrage. Si la nouvelle
version ne répond pas, l'ancienne est remise automatiquement. `appsettings.Production.json`, les journaux et le
`web.config` de la connexion Windows sont gardés.

La CI rejoue tout ce chemin sur un Windows Server neuf (job « Recette IIS ») : prérequis, installation, sauvegardes,
mise à jour, puis des suites E2E à travers le site IIS.

## HTTPS (obligatoire en production)

Le cookie de session est marqué `Secure` : sans HTTPS, les sessions ne se renouvellent pas.
Placer le certificat dans `./certs` (`sopaltrace.crt` = chaîne complète, `sopaltrace.key`), puis :

```bash
docker compose -f docker-compose.prod.yml -f docker-compose.https.yml up -d
```

## Connexion Windows (Kerberos) — facultative

Sur un poste du domaine, SopalTrace s'ouvre directement avec la session Windows de l'utilisateur, sans saisie.
Partout ailleurs (poste hors domaine, tablette, compte non associé), la page de connexion habituelle
(matricule + mot de passe) reste disponible. Les deux modes coexistent :

- **session Windows** : vérifiée à chaque requête, sans jeton JWT ni cookie ;
- **formulaire** : jeton JWT et cookie de renouvellement de 7 jours.

Fonctionnement détaillé : [docs/AUTHENTIFICATION.md](../../docs/AUTHENTIFICATION.md).

- **Kerberos uniquement** : NTLM est refusé (pas d'authentification mutuelle, vulnérable au relais, et inutilisable
  derrière nginx). Un poste qui ne peut faire que du NTLM bascule simplement sur le formulaire.
- **Association explicite** : un compte Windows n'ouvre un compte SopalTrace que si l'administrateur l'a associé
  (écran Utilisateurs). Ne jamais associer un compte Windows **partagé** (poste d'atelier
  commun) : tous ses utilisateurs seraient enregistrés sous le même matricule.
- Les règles du compte ne changent pas : compte actif, employé actif dans l'ERP, rôle, désactivation et
  fermeture des sessions par l'administrateur s'appliquent de la même façon.

### 1. Active Directory (administrateur du domaine)

Exemple : domaine `SOPAL` / `SOPAL.LOCAL`, application publiée à `https://sopaltrace.sopal.local`.

1. Enregistrement DNS **de type A** (pas un CNAME) pour `sopaltrace.sopal.local`. Les utilisateurs doivent ouvrir
   l'application par ce nom : avec une adresse IP, Kerberos est impossible.
2. Compte de service dédié (mot de passe fort, n'expire pas), avec AES activé
   (« Ce compte prend en charge le chiffrement AES 256 bits »), puis son SPN :
   ```bat
   setspn -S HTTP/sopaltrace.sopal.local SOPAL\svc-sopaltrace
   ```
   `setspn -S` refuse un doublon : un SPN présent sur deux comptes empêche toute connexion Kerberos.
3. Keytab du compte de service :
   ```bat
   ktpass -princ HTTP/sopaltrace.sopal.local@SOPAL.LOCAL -mapuser SOPAL\svc-sopaltrace -pass * ^
          -crypto AES256-SHA1 -ptype KRB5_NT_PRINCIPAL -out sopaltrace.keytab
   ```
   Le keytab équivaut au mot de passe du compte : le transférer par un canal sûr, ne jamais le versionner.
   À refaire si le mot de passe du compte de service change.

### 2. Serveur SopalTrace (Docker)

Dans le dossier de déploiement, créer `kerberos/` avec :

- `sopaltrace.keytab` (lisible par l'utilisateur de l'API : `sudo chown 1654 kerberos/sopaltrace.keytab && sudo chmod 400 kerberos/sopaltrace.keytab`) ;
- `krb5.conf` :
  ```ini
  [libdefaults]
      default_realm = SOPAL.LOCAL
      dns_lookup_kdc = true
      rdns = false
  ```

Dans `.env` : `AD_DOMAINE_NETBIOS=SOPAL` et `AD_ROYAUME=SOPAL.LOCAL`, puis :

```bash
docker compose -f docker-compose.prod.yml -f docker-compose.https.yml -f docker-compose.windows.yml up -d
```

L'horloge du serveur doit être synchronisée avec le domaine (écart maximal Kerberos : 5 min).

### 3. Navigateurs des postes (stratégie de groupe)

Un navigateur n'envoie un ticket Kerberos qu'aux sites autorisés. Par GPO :

- Edge et Chrome : *Liste des attributions de sites aux zones* → `https://sopaltrace.sopal.local` = `1` (Intranet local),
  ou la stratégie `AuthServerAllowlist` = `sopaltrace.sopal.local` ;
- Firefox : `network.negotiate-auth.trusted-uris` = `https://sopaltrace.sopal.local`.

Sans cette stratégie, le navigateur peut afficher une fenêtre d'identification Windows : l'annuler mène au formulaire
habituel et SopalTrace ne retente plus la connexion Windows automatiquement sur ce poste pendant 24 h.

### 4. Table des utilisateurs : qui se connecte comment

SopalTrace n'interroge pas l'Active Directory. Deux tables, sans information en double :

- `dbo.Employe`, fournie par l'ERP et seulement lue par l'application : `Matricule`, `Nom`, `CompteWindows`
  (`SOPAL\prenom.nom` ; `NULL` s'il n'en a pas), `Email`, `RoleMetier` (rôle dans Sopal, information sans aucun droit), `Actif` ;
- `dbo.UtilisateursApp`, l'accès donné par l'administrateur : `EmployeId` (→ `Employe.Id`), `RoleId` (→ `AppRole.Id`), mot de
  passe et état du compte. Un employé sans ligne ici n'a aucun accès.

Le domaine écrit dans `CompteWindows` est le premier de `Auth__Windows__Domaines`, qui doit donc être le nom NetBIOS
(`SOPAL`). La synchronisation avec l'ERP rapproche les lignes par matricule et met `Actif` à 0 au départ d'un employé ; elle
ne vide jamais la table (les `Id` et les matricules sont référencés).

Base existante : sauvegarder, arrêter l'application, puis appliquer la migration
`2026-12-11_ConnexionWindowsEtEmploye.sql`. La vue `dbo.V_AccesUtilisateurs` montre chaque employé avec son compte Windows, son rôle et sa
méthode de connexion ; les connexions elles-mêmes sont dans `dbo.JournalConnexions`.

| `CompteWindows` | Connexion | Déconnexion |
|---|---|---|
| renseigné | session Windows, sans saisie ; le formulaire est refusé | l'espace se rouvre aussitôt : l'accès suit la session Windows |
| `NULL` | formulaire matricule / mot de passe | retour au formulaire |
| renseigné, rôle administrateur | session Windows, ou formulaire si un mot de passe est défini | retour au formulaire |

Conséquence : un utilisateur ayant un compte Windows ne peut pas entrer depuis un poste ouvert sous un autre compte. Si
`Auth__Windows__Active` est à `false`, le formulaire redevient accepté pour tous les comptes ayant un mot de passe.

L'écran **Administration → Utilisateurs** affiche tous les employés actifs de l'ERP. Sélectionner une ligne, choisir
le rôle, enregistrer ; l'identité et la méthode de connexion viennent de `Employe` :

- avec un compte Windows, l'accès est actif aussitôt, sans mot de passe ;
- sans compte Windows, l'employé reçoit par e-mail un lien pour choisir son mot de passe ;
- sans compte Windows ni e-mail, l'accès ne peut pas être donné : compléter l'ERP.

Si l'ERP retire plus tard le compte Windows d'un utilisateur sans mot de passe, il en définit un par « Mot de passe oublié ».

Un administrateur créé sans mot de passe en définit un par « Mot de passe oublié » pour disposer aussi du formulaire.

`Employe.CompteWindows` ne doit jamais contenir un compte partagé (poste d'atelier commun) : tous ses utilisateurs
entreraient sous un même matricule. Un employé devenu inactif dans `Employe` n'a plus accès à SopalTrace.

Les connexions et refus apparaissent dans le journal (« Connexion Windows », « Échec de connexion Windows »).
Exemples pour un poste de test : `ScriptsSQL/3_Exemples/Demo_Utilisateurs.sql` (jamais en production).

### Hébergement sous IIS (au lieu de Docker)

Deux sites : le front, qui relaie `/api`, et l'API. Les deux fichiers `web.config` sont fournis dans `iis/`.

1. Installer la fonctionnalité Windows « Authentification Windows » d'IIS, puis déverrouiller une fois ses sections :
   ```bat
   %windir%\system32\inetsrv\appcmd unlock config -section:system.webServer/security/authentication/windowsAuthentication
   %windir%\system32\inetsrv\appcmd unlock config -section:system.webServer/security/authentication/anonymousAuthentication
   ```
2. Copier `iis/api.web.config` sous le nom `web.config` dans le dossier de l'API, et `iis/front.web.config` sous le nom
   `web.config` dans celui du front. `installer-iis.ps1 -ConnexionWindows` le fait, et `mettre-a-jour-iis.ps1` le refait
   à chaque mise à jour.
3. Le pool d'applications de l'API tourne sous le compte de service portant le SPN (`useAppPoolCredentials`) ; pas de keytab.
4. Configuration : `Auth__Windows__Active=true`, `Auth__Windows__Domaines__0=SOPAL`, `Auth__Windows__Domaines__1=SOPAL.BIZ`.

Trois réglages de `api.web.config` à ne pas modifier :

| Réglage | Sans lui |
|---|---|
| authentification Windows active à la racine | l'API ne démarre pas (erreur 500.30) |
| authentification Windows désactivée sur `/api` | IIS ajoute « Negotiate » aux 401 du formulaire : fenêtre Windows sur les postes hors domaine |
| `authPersistSingleRequest="true"` | l'identité reste attachée à la connexion réseau, que le relais partage : une personne pourrait agir sous le nom d'une autre |

Le mode Windows passe donc par `/win/api/...`, un chemin interne : le navigateur appelle toujours `/api/...`.

### Poste local et serveur

| | Poste local (`localhost`) | Serveur |
|---|---|---|
| Protocole | NTLM | Kerberos uniquement |
| `Auth__Windows__AutoriserNtlm` | `true` | `false` (défaut) |
| Appel de l'API en mode Windows | direct, sans relais | relais possible (nginx, IIS) |
| Navigateurs | rien à régler en général | site déclaré en intranet (§ 3) |

NTLM authentifie la connexion réseau : il ne traverse pas bien un relais. En développement, `.env.poste` fait donc appeler
l'API directement (`VITE_API_WINDOWS_URL`). Pour un IIS **local**, `iis/publier-local.ps1` compile,
publie et fait les deux premiers réglages :

- dans le `web.config` de l'API, remplacer `Negotiate:Kerberos` par `Negotiate` et mettre `Auth__Windows__AutoriserNtlm=true` ;
- compiler le front avec `VITE_API_WINDOWS_URL=http://localhost:5000/win/api` ;
- autoriser l'adresse du front (`appsettings.Production.json`) : `Cors__AllowedOrigins__0=http://localhost:8080`.

Ne jamais reprendre ces trois réglages sur le vrai serveur.

Essayer Kerberos avec un IIS local : `iis/publier-local.ps1 -Kerberos` publie avec les réglages du vrai serveur. Ouvrir ensuite
`http://NOM-DU-PC:8080` depuis un **autre** poste du domaine (port 8080 ouvert dans le pare-feu) : Windows utilise toujours NTLM vers
son propre poste. `iis/tester-kerberos.ps1` envoie un vrai ticket et affiche la réponse, y compris depuis le poste lui-même.

### Dépannage

| Symptôme | Cause probable |
|---|---|
| Formulaire affiché, journal vide | le navigateur n'envoie pas de ticket : stratégie de zone intranet (§ 3), poste hors domaine, accès par IP |
| « seul Kerberos est accepté » | SPN absent ou en double, nom DNS en CNAME, accès par un autre nom que celui du SPN |
| « session Windows n'a pas pu être vérifiée » | keytab périmé (mot de passe du compte changé), horloge décalée, chiffrement AES non activé |
| « n'a pas d'accès à SopalTrace » | donner un rôle à l'employé dans Administration → Utilisateurs |
| Erreur 500.30 au démarrage (IIS) | authentification Windows d'IIS non active à la racine du site de l'API : reprendre `iis/api.web.config` |
| Fenêtre Windows sur un poste hors domaine (IIS) | authentification Windows active sur `/api` : reprendre `iis/api.web.config` |
| Erreur 400 « Request Header Too Large » | ticket volumineux : `large_client_header_buffers` du nginx (déjà 64 Ko dans les fichiers livrés) |

## Mise à jour

```bash
# dans .env : SOPALTRACE_VERSION=v1.3.0
docker compose -f docker-compose.prod.yml pull
docker compose -f docker-compose.prod.yml up -d
```

Faire une sauvegarde de la base avant chaque mise à jour (voir « Sauvegardes de la base » ci-dessous) :
`docker compose -f docker-compose.prod.yml exec sauvegarde bash /scripts/sauvegarde.sh complete`, ou sous IIS
`scripts-sauvegarde\sauvegarde.ps1 -Type Complete -Dossier <dossier>`.

Une base neuve se crée avec `01` et `02`, qui contiennent tout le schéma : aucune migration.
Base existante : `2026-12-12_DroitsParRole.sql`, `2026-12-13_DroitsParAction.sql`, `2026-12-14_GestionDesRoles.sql`, `2026-12-15_LibellesProfil.sql`, `2026-12-16_Journaux.sql` puis `2026-12-17_Performance.sql` se passent, application arrêtée,
**avant** de démarrer la version qui gère les droits par rôle ([docs/DROITS.md](../../docs/DROITS.md)) ; sans elles, l'API
refuse les requêtes. Elles gardent les choix déjà faits par l'administrateur.
Si une version ultérieure change le schéma, elle livrera ses scripts dans `sql/Migrations/` (dépôt : `ScriptsSQL/1_Creation/Migrations/`) : les appliquer à la
base existante dans l'ordre de leur date (SSMS ou `sqlcmd -b -i <script>`), puis redémarrer l'API.

## Sauvegardes de la base

Tout est dans la base, PDF et modèles Excel compris : la sauvegarder suffit. Scripts : `scripts-sauvegarde/`.

| Quoi | Quand | Permet |
|---|---|---|
| Sauvegarde complète | chaque nuit (01:00) | repartir de la nuit précédente |
| Sauvegarde du journal | toutes les 15 minutes | revenir **à la minute près** (perte maximale : 15 minutes) |
| Test de restauration | chaque dimanche (03:00), et à l'installation | prouver que les sauvegardes se restaurent vraiment |

- Chaque sauvegarde est **relue** aussitôt écrite (`RESTORE VERIFYONLY`, sommes de contrôle).
- Le test restaure la dernière sauvegarde complète **et tous les journaux qui la suivent** dans une copie
  (`SopalTraceDB_TestRestauration`), contrôle son intégrité (`DBCC CHECKDB`), puis la supprime. La base en service n'est
  jamais touchée.
- Conservation : 14 jours (`SAUVEGARDE_JOURS` ou `-JoursConservation`), nettoyage seulement après une sauvegarde réussie.
- La base passe en mode de récupération **FULL** (nécessaire pour les sauvegardes du journal).
- Chaque passage est écrit dans `journal-sauvegardes.txt`, à côté des sauvegardes.
- `/api/health` répond **`Degraded`** (au lieu de `Healthy`) si une sauvegarde est en retard : complète de plus de 26 h,
  journal de plus d'une heure, test de plus de 8 jours. Le détail est dans les journaux de l'API. Réglage :
  `Sauvegardes__Surveiller=true` (déjà mis dans `docker-compose.prod.yml`).

**Copier les sauvegardes hors du serveur.** Une sauvegarde restée sur le même disque disparaît avec lui (panne, vol,
rançongiciel). Règle habituelle : 3 copies, sur 2 supports, dont 1 hors du site.

### Docker

Rien à faire : le service `sauvegarde` démarre avec les autres et écrit dans `SOPALTRACE_BACKUP_DIR` (défaut `./sauvegardes`).
Copier ce dossier ailleurs (NAS, autre serveur) avec l'outil de la DSI. Il contient toutes les données : il n'est lisible que
par SQL Server et `root` (lire le journal : `sudo tail sauvegardes/journal-sauvegardes.txt`).

### IIS (Windows, SQL Server Express)

Express n'a pas d'Agent SQL : ce sont des tâches du Planificateur de tâches Windows (dossier `\SopalTrace\`). Une seule fois,
dans PowerShell **en tant qu'administrateur**, avec un compte administrateur de SQL Server :

```powershell
cd <dossier de livraison>\scripts-sauvegarde
.\installer-sauvegardes.ps1 -Dossier 'D:\Sauvegardes\SopalTrace' -CopieVers '\\serveur-fichiers\Sauvegardes\SopalTrace'
```

- Les tâches tournent sous `SYSTEM`. Le script ne lui donne que les droits utiles : propriétaire de la base SopalTrace
  seulement (la sauvegarder ; dans la copie de test, qui reprend ses utilisateurs, la contrôler puis la supprimer), créer
  la copie de test, lire l'historique des sauvegardes. Aucun droit sur les autres bases de l'instance.
- `-CopieVers` : sur un partage réseau, donner l'écriture au compte ordinateur du serveur (`DOMAINE\NOMSERVEUR$`).
- `-CompteApplication <compte SQL de l'API>` : à ajouter si l'API n'utilise pas un compte administrateur ; sinon
  `/api/health` ne peut pas lire l'historique.
- Puis mettre `Sauvegardes__Surveiller=true` dans la configuration de l'API.
- Le script finit par une sauvegarde complète et un test de restauration : s'il affiche « Sauvegardes automatiques
  installées », tout fonctionne. Il est rejouable.

### Restaurer la base

La restauration se fait toujours dans une **nouvelle** base : la base en service n'est jamais écrasée, on compare d'abord.

1. Arrêter l'API (`docker compose ... stop sopaltrace.api`, ou le pool d'applications IIS).
2. Restaurer dans `SopalTraceDB_Restauree`, à l'état le plus récent (`MAINTENANT`) ou à une heure donnée, par exemple juste
   avant une erreur de manipulation (heure du serveur SQL) :
   ```bash
   # Docker
   docker compose -f docker-compose.prod.yml exec -e SOPAL_CIBLE=SopalTraceDB_Restauree -e "SOPAL_JUSQUA=2026-12-14 10:30" \
     -e SOPAL_SUPPRIMER=0 -e SOPAL_BASE=SopalTraceDB sauvegarde bash -c \
     '/opt/mssql-tools18/bin/sqlcmd -C -S sqlserver -U sa -P "$MSSQL_SA_PASSWORD" -b -I -i /scripts/restaurer.sql'
   ```
   ```powershell
   # IIS
   $env:SOPAL_BASE='SopalTraceDB'; $env:SOPAL_CIBLE='SopalTraceDB_Restauree'; $env:SOPAL_JUSQUA='2026-12-14 10:30'; $env:SOPAL_SUPPRIMER='0'
   sqlcmd -S localhost\SQLEXPRESS -E -C -b -I -f 65001 -i scripts-sauvegarde\restaurer.sql
   ```
   Le script indique jusqu'à quelle heure la copie va, contrôle son intégrité et affiche quelques chiffres.
3. Vérifier la copie, puis échanger les noms (SSMS ou `sqlcmd`) :
   ```sql
   ALTER DATABASE SopalTraceDB SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
   ALTER DATABASE SopalTraceDB MODIFY NAME = SopalTraceDB_Ancienne;
   ALTER DATABASE SopalTraceDB_Ancienne SET MULTI_USER;
   ALTER DATABASE SopalTraceDB_Restauree MODIFY NAME = SopalTraceDB;
   ALTER DATABASE SopalTraceDB SET RECOVERY FULL;
   ```
4. Redémarrer l'API. La sauvegarde suivante repart d'elle-même : le premier journal devient une sauvegarde complète.
   Garder `SopalTraceDB_Ancienne` quelques jours, puis la supprimer.

Sur un serveur neuf (ancien serveur perdu), restaurer le fichier `.bak` le plus récent copié hors du serveur
(SSMS : « Restaurer la base de données », ou `RESTORE DATABASE ... FROM DISK`), puis ses fichiers `.trn` dans l'ordre.

## Documents générés (PDF)

Les documents qualité (plans) et les documents remplis par les opérateurs sont mis en forme en PDF à partir des
modèles Excel de Sopal : l'API remplit le modèle avec les données de la base, le service `gotenberg` (LibreOffice,
sans port publié) le convertit en PDF, puis le PDF et l'Excel rempli sont conservés en base (empreinte SHA-256).

- Un PDF est produit **à la demande** (consultation, impression), jamais en arrière-plan, puis réutilisé tant que
  les données du document ne changent pas.
- Chaque document est mis en forme avec le **modèle en vigueur à sa création** : la base numérote dans l'ordre réel
  d'enregistrement les documents et les publications de modèles (séquence `CreationOrderSequence`, sans dépendre des
  horloges). Les publications sont un historique jamais modifié (`ReportTemplateAssignment`).
- L'application ne livre aucun modèle Excel : l'administrateur envoie lui-même chaque fichier. Les modèles d'exemple
  de Sopal sont dans `tests/fixtures/modeles` (utilisés par les tests). Un fichier déjà envoyé n'est jamais dupliqué :
  sa version existante est reprise.
- Le superviseur qualité définit les formulaires (page « Formulaires ») ; l'administrateur leur rattache leur modèle
  Excel (page « Modèles Excel ») : le fichier est vérifié contre les colonnes du formulaire, enregistré en brouillon,
  prévisualisé vierge (identité du formulaire, jamais les données d'un document), puis rattaché. Les documents sans
  formulaire reçoivent un modèle par défaut (même page).
- Si `gotenberg` est arrêté, la consultation d'un PDF répond « service de conversion indisponible » ; rien n'est perdu.
- Sous IIS, Gotenberg n'est pas dans le paquet : il tourne dans un conteneur Linux (`gotenberg/gotenberg:8.20.1`), sur une
  autre machine de la DSI par exemple. Son adresse se donne avec `installer-iis.ps1 -GotenbergUrl http://<machine>:3000`
  (ou `Rapports.GotenbergUrl` dans `appsettings.Production.json`). Sans lui, tout fonctionne sauf la consultation en PDF.
- Les PDF et les modèles Excel rattachés sont stockés dans la base (aucun dossier) : la sauvegarde de la base les inclut.
  Un nouveau PDF est archivé chaque fois que le contenu du document change ; les précédents restent consultables.
- Nom d'un modèle : « désignation du formulaire — CODE.version.numéro du modèle » (donné par l'application).
- Mise en page du PDF : le texte trop long d'une case passe à la ligne (ligne agrandie) et la feuille tient toujours sur
  la largeur d'une page, même avec des colonnes ajoutées.
- Chaque formulaire reçoit son modèle de l'administrateur ; une version de formulaire dont les colonnes changent n'a plus de modèle tant que l'administrateur ne lui
  en rattache pas un : ses PDF sont refusés avec un message clair.
- Le formulaire d'un document se trouve par son rôle et son champ d'application (famille, poste, machine…), jamais par
  son code : le superviseur qualité crée les formulaires et précise leurs codes (page « Formulaires »). À la création
  d'un document, le formulaire choisi impose son champ d'application (champs remplis et verrouillés).
- Version de départ : donnée une seule fois, par le superviseur qualité, à la création du code de formulaire (page
  « Formulaires », celle de la fiche Sopal) ; ensuite la version augmente toute seule. Les éditeurs de documents n'ont
  plus de champ « version de départ » ; le document prend la version de son formulaire (les plans de fabrication
  spécifiques, propres à chaque article, gardent leur propre numérotation).
- Modèle dédié : chaque formulaire a son propre modèle Excel. Une version de modèle appartient à un seul formulaire
  (`ReportTemplateVersion.FormGroupId`, qui suit ses versions et ses changements de code), porte un nom propre
  (« Plan de contrôle d'assemblage (FE0594) — FE-ASS-MANU ») et est numérotée dans ce formulaire. Un même fichier Excel
  est envoyé à nouveau pour chaque formulaire ; la base refuse de rattacher le modèle d'un autre formulaire.
- Nature des types (`FormRole.Nature`) : DOCUMENT (contenu défini par le superviseur qualité) ou RESPONSE_SHEET (fiche de
  réponse remplie par les opérateurs : résultats du contrôle en cours d'assemblage et de fabrication).
- Relation « code + version → modèle » : toujours écrite dans l'historique des rattachements, tout est conservé.
  - Nouvelle version aux mêmes colonnes, ou changement de code : le modèle est recopié (« Repris de CODE.version »).
  - Nouvelle version aux colonnes changées, ou nouveau code de formulaire : demande automatique à l'administrateur
    (`ReportTemplateRequest`, origine NEW_STRUCTURE / NEW_FORM).
  - Le superviseur qualité demande un nouveau modèle (page « Formulaires », bouton « Demander un nouveau modèle ») avec
    son choix : même version (les documents déjà créés gardent leur modèle, ceux créés ensuite prennent le nouveau) ou
    version suivante (formulaire en version suivante, documents actifs archivés tels quels puis recréés). L'administrateur
    traite la demande (page « Modèles Excel », partie « Demandes ») : le choix du superviseur s'applique tel quel.
  - Les modèles d'un formulaire sont numérotés M1, M2… ; le fichier téléchargé est nommé `CODE_M2.xlsx`.
- Fiches de réponse (remplies par les opérateurs, aucun document à gérer), chacune avec son formulaire (code, version,
  modèle dédié) fixé à sa création :
  - résultats du contrôle en cours d'assemblage (famille, type de robinet, poste) ;
  - résultats du contrôle en cours de fabrication (famille donc type de robinet, et poste s'il existe) : ses lignes
    viennent du plan suivi par l'OF (plan de fabrication, ou plan d'assemblage du poste) ; le document générique
    « Résultat Contrôle C.F. » n'est plus à créer. Son modèle Excel viendra avec la fiche vide de Sopal ;
  - registre de traçabilité (formulaire FE0129, type `REGISTRE_TRACABILITE`).
  Contrôle au poste, vérification machine et échantillonnage : la fiche remplie a le même formulaire que le plan.
- Un nouveau logo change toujours de version (document ou fiche) : le superviseur choisit « Nouveau logo » dans sa
  demande ; seules une mise en page ou une autre correction peuvent garder la même version.
- Un OF garde, pour toute sa durée, le modèle en vigueur à la première utilisation de chaque formulaire (fiche
  d'exécution), même si un modèle change pendant l'OF ; les OF suivants prennent le nouveau.
- Rôles des formulaires : table `FormRole` (libellé, ordre, nature, critères permis : famille, poste, machine, nature,
  type de robinet). Un nouveau type de document s'y ajoute par une ligne (avec son écran de saisie et, s'il est mis en forme,
  son modèle Excel). La base refuse un critère que le rôle ne prévoit pas ; nature et type de robinet ne désignent un
  formulaire que sans famille. Avec une famille, le type de robinet est toujours celui de la famille (repris par la
  base, jamais saisi à part).
- Une ligne de formulaire = un code et une version, figés dès qu'un document l'utilise (garanti par la base). Changer
  de code garde la version : l'ancienne ligne et ses documents génériques sont archivés tels quels, une nouvelle ligne
  les remplace avec les mêmes documents recréés (journal `FormCodeChange`). Un document générique actif par formulaire
  (hors modèles de fabrication). Les OF déjà démarrés continuent avec leurs documents.
- Base de test : pour repartir sans formulaires ni modèles (tout créer soi-même), exécuter `ScriptsSQL/3_Exemples/Vider_Formulaires_Et_Modeles.sql`. Jamais en production.
- Tests : `Rapports:ImporterModelesLivres=true` et `Rapports:DossierModelesLivres=<dossier>` importent au démarrage
  les fichiers `{CODE}.xlsx` du dossier (réglé par `tests/e2e/run_e2e.py`). Désactivé par défaut.
- Nouveau logo ou nouvelle mise en page : demande du superviseur qualité (même version ou version suivante), traitée
  par l'administrateur. En version suivante, le formulaire passe à sa version suivante avec ce modèle et tous ses
  documents actifs sont archivés tels quels puis recréés, le tout d'un seul tenant ; les documents spécifiques ne sont
  pas recréés. Le même fichier que le modèle actuel est refusé.
- Historique (bouton « Historique » d'un formulaire) : tous les modèles rattachés au formulaire, toutes versions et
  anciens codes compris, avec date, motif, auteur, aperçu et fichier Excel.
- Pied de page des fiches et documents : « code.version » du formulaire (`{{CodeFormulaire}}.{{VersionFormulaire}}`),
  rempli par l'application.

## Documents externes (achats, commercial, qualité)

- Quatre rôles déposent des documents (attribués par l'administrateur, écran « Gestion des habilitations ») :
  `SERVICE_QUALITE` (rapports de contrôle, certificats de conformité, rapports de contrôle rapide du produit fini),
  `SERVICE_ACHATS` (bons de commande fournisseur), `SERVICE_COMMERCIAL` (bons de livraison, bons de commande client),
  `SERVICE_DI` (plans de définition du produit fini : dessin d'ensemble technique de l'article).
  Page « Déposer un document » : type, numéros exigés, fichier PDF (10 Mo au plus par défaut).
- Le nom du fichier est formé par la base à partir des numéros : rapport `NumRapport-NumCdeFrs`, certificat
  `CodeArticle-NumCdeFrs`, BC fournisseur `NumCdeFrs`, BL `NumBL-RefCdeClient`, BC client `RefCdeClient`, rapport du
  produit fini `NumOF`, plan de définition `CodeArticle`. Les numéros sont vérifiés dans les copies des tables Sage
  (articles, OF, commandes fournisseurs `PORDER`, commandes clients `SORDER`, BL `SDELIVERY`).
- Commandes clients : à la réception d'un bon de commande, le commercial crée dans Sage une commande ouverte
  (ex. `SOPCOV-2508002`) qui porte la référence de commande du client (ex. `9400108469`). Un BL renvoie à la commande
  Sage (`SDELIVERY.NumeroCommande`), une commande peut avoir plusieurs BL. Pour déposer un BL, le commercial saisit le
  n° du BL et celui de la commande Sage : l'application reprend la référence client de la commande (affichée pendant
  la saisie) et l'enregistre avec le BL. Le bon de commande client se dépose par sa référence
  (`SORDER.ReferenceCommandeClient`), reprise telle qu'écrite dans Sage (espaces et « / » deviennent « _ » dans le nom
  du fichier). Un BL dont la commande Sage n'a pas de référence client ne peut pas être déposé.
- Les documents sont stockés dans la base (sauvegardés avec elle) ; un document n'est jamais modifié ni supprimé. S'il
  est déjà déposé, le nouveau fichier le remplace avec un motif et l'ancien reste consultable.
- Copie facultative dans le répertoire partagé des services : `DocumentsExternes__RepertoirePartage=<chemin>` (un
  sous-dossier par type : Rapports_Controle, Certificats_Conformite, BC_Frs, BL, BC_Client, Rapports_Produit_Fini,
  Plans_Definition_Produit_Fini). Le
  compte de l'API doit pouvoir y écrire ; en Docker, monter ce répertoire dans le conteneur de l'API. Une erreur de
  copie n'annule jamais le dépôt. `DocumentsExternes__TailleMaximaleMo` change la taille maximale.
- Traçabilité par OF (responsable qualité seulement) : pour chaque lot scanné par le magasinier, le rapport de
  contrôle (n° de l'étiquette), puis le bon de commande fournisseur et le certificat de l'article retrouvés par la
  commande du rapport ; pour chaque BL de l'expédition, le BL et le bon de commande client (référence de la commande
  Sage du BL) ; pour un produit fini, le plan produit fini de sa famille (géré par le superviseur qualité), le plan de
  définition de son article (service DI) et le rapport de contrôle rapide. Chaque document est « disponible » ou
  « manquant » avec la raison.

## Installation de démonstration (recette sur un poste)

Mettre dans `.env` :
`INIT_SCRIPTS=01_Create_SopalTraceDB.sql 02_ReferenceData_SopalTraceDB.sql 03_SageMirrorData_SopalTraceDB.sql 04_DemoData_SopalTraceDB.sql`

Comptes de démonstration des services qui déposent les documents externes (déjà actifs, matricule + mot de passe
`Passw0rdE2E!`) : exécuter `ScriptsSQL/3_Exemples/Demo_Comptes_Services.sql` après les scripts 01 à 04
(rejouable) — 88881 achats, 88882 commercial, 88883 qualité (réception), 88884 développement industriel. Jamais en
production. `ScriptsSQL/3_Exemples/Demo_Commandes_Sage.sql` remplit des exemples de commandes fournisseurs, commandes clients
ouvertes (avec leur référence client) et BL, et prépare la traçabilité de l'OF OF2607ASS02 (rejouable).

## Points restant à traiter avant la production

- Certificat HTTPS fourni par la DSI (voir la section HTTPS).
- Docker : compte SQL applicatif à droits limités (`DB_USER`) au lieu de `sa` (sous IIS, `installer-iis.ps1` le fait déjà).
- IIS : service de conversion PDF (Gotenberg) à héberger, voir « Documents générés ».
- Sauvegardes automatiques : déjà prévues (« Sauvegardes de la base ») ; reste à organiser la copie hors du serveur avec la DSI.
- Alimentation des tables Sage (articles, OF, besoins, annuaire, BL et leur commande, commandes fournisseurs `PORDER`,
  commandes clients `SORDER` avec leur référence client) depuis Sage X3.

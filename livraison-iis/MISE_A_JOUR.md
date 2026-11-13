# SopalTrace — Mise à jour d'un serveur déjà installé (version du 13/11/2026)

Pour un serveur où SopalTrace tourne déjà avec sa base `SopalTraceDB`. **Ne pas restaurer `SopalTraceDB.bak`** : cela
effacerait les données. La base se met à jour avec les deux scripts de migration ci-dessous.
Pour une première installation, suivre `INSTALLATION_IIS.md`.

## 1. Sauvegarder

- SSMS → clic droit sur `SopalTraceDB` → **Tâches → Sauvegarder…** (sauvegarde complète).
- Copier les dossiers `C:\SopalTrace\api` et `C:\SopalTrace\web` actuels ailleurs (retour arrière possible).

## 2. Mettre à jour la base (SSMS, dans cet ordre)

| Ordre | Script (`base\migrations\`) | Contenu |
|---|---|---|
| 1 | `2026-11-08_TitresSections.sql` | Titres des sections des plans (plans en cours / produit fini) |
| 2 | `2026-11-08_ReceptionsEtDemandesMagasin.sql` | Contrôle des réceptions au scan du magasin (table `Reception`), demandes de scan des opérateurs (`Mag_DemandeScan`), suppression de la colonne inutilisée `NatureArticle.PlanGenerique` |

Ouvrir chaque script, vérifier la ligne `USE SopalTraceDB;` (à changer si la base du serveur porte un autre nom), exécuter (F5).

Données d'exemple (serveur de test seulement, jamais en production) : `Demo_OF_RBGFM_25091291.sql` (dans le dépôt,
`ScriptsSQL/`) peut être exécuté après les migrations ; il est rejouable (rien n'est dupliqué).
Les scripts sont **rejouables** (sans effet s'ils ont déjà été passés) et compatibles **SQL Server 2016**.

> La table `Reception` (n° de réception Sage, statut Q / A / AD / R) doit être alimentée depuis Sage : tant qu'elle est
> vide, le magasinier ne peut scanner aucun composant acheté (« aucune réception »).

## 3. Mettre à jour les fichiers

1. Arrêter les deux sites dans IIS (`SopalTrace`, `SopalTraceApi`).
2. Copier le contenu de `api\` dans `C:\SopalTrace\api` en **gardant** le fichier `appsettings.Production.json` du serveur.
3. Copier le contenu de `web\` dans `C:\SopalTrace\web` en **gardant** le `web.config` du serveur s'il a été adapté.
4. Redémarrer les deux sites, puis ouvrir `http://<serveur>:8080/api/health` : doit répondre `Healthy`.

## 4. Vérifier la configuration (`appsettings.Production.json`)

| Clé | Pourquoi |
|---|---|
| `Auth:FrontendBaseUrl` | Adresse du site telle que tapée par les utilisateurs (ex. `http://srv-sopal:8080`) : sert aux liens des e-mails (demandes de scan au magasinier, activation de compte). Avec `localhost`, les liens ne marchent que sur le serveur. |
| `EmailSettings:*` | Envoi des e-mails : magasiniers (demandes de scan) et responsable qualité (écart de quantité lancée). |
| `Rapports:GotenbergUrl` | Conversion PDF. Sans elle, « PDF » et « Imprimer » répondent « conversion PDF non configurée » ; l'export Excel fonctionne. |

Les utilisateurs font ensuite **Ctrl+F5** dans leur navigateur.

# Scripts SQL

| Dossier | Contenu | Production | Test |
|---|---|---|---|
| `1_Creation/` | La base et ses tables (`01`) ; `Migrations/` met à jour une base **déjà installée** | ✅ | ✅ |
| `2_Contenu/` | Données dont l'application a besoin pour fonctionner : rôles, opérations, machines, familles, formulaires, ISO 2859 (`02`) | ✅ | ✅ |
| `3_Exemples/` | Données fictives pour tester : articles, OF, employés, comptes, commandes | ❌ jamais | ✅ |

## Base neuve

1. `1_Creation/01_Create_SopalTraceDB.sql`
2. `2_Contenu/02_ReferenceData_SopalTraceDB.sql`
3. Base de test seulement : `3_Exemples/03_SageMirrorData_SopalTraceDB.sql`, puis `04_DemoData_SopalTraceDB.sql`

`01` contient déjà tout le schéma : aucune migration à passer.

## Base déjà installée

Sauvegarder la base, arrêter l'application, puis exécuter dans l'ordre des dates les scripts de `1_Creation/Migrations/`
qui n'ont pas encore été passés. Ils sont rejouables.

## Exemples facultatifs (après 01 à 04, dans n'importe quel ordre)

| Script de `3_Exemples/` | Ce qu'il ajoute |
|---|---|
| `Demo_Utilisateurs.sql` | Employés avec et sans compte Windows (88891 à 88896) |
| `Demo_Comptes_Services.sql` | Comptes des services achats, commercial, qualité réception et DI (88881 à 88884) |
| `Demo_Commandes_Sage.sql` | Commandes fournisseurs et clients, BL, traçabilité de l'OF `OF2607ASS02` |
| `Demo_OF_RBGFM_25091291.sql` | Exemple réel de l'OF `25091291`, avec les étiquettes à scanner |
| `Vider_Formulaires_Et_Modeles.sql` | Outil : **vide** les formulaires et les modèles Excel d'une base de test neuve |

## Ajouter un script

- Nouvelle table ou colonne : modifier `01` **et** ajouter `Migrations/AAAA-MM-JJ_Sujet.sql` (rejouable).
- Nouveau droit : suivre `docs/DROITS.md`.
- Nouvelle donnée de référence : modifier `02`, et l'ajouter aussi par une migration pour les bases déjà installées.
- Donnée fictive : dans `3_Exemples/`, jamais ailleurs.

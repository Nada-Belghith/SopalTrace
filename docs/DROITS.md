# Droits par profil

À l'écran, le rôle d'un utilisateur dans SopalTrace s'appelle **profil** ; le code, la base et ce document gardent « rôle ».
Le « rôle dans Sopal (ERP) » est autre chose : le métier de l'employé, sans effet sur ses droits.

```
Utilisateur → Rôle (UtilisateursApp.RoleId) → RoleDroit → Droit → Module
```

Un **droit** est une fonction de l'application, un **module** les regroupe à l'écran. L'administrateur crée les rôles et
coche leurs droits dans **Profils et droits**. Il ne crée pas de droit : chacun correspond à du code.

À l'installation, l'administrateur a tous les droits ; les autres rôles ont ceux de leur travail. Sur une base déjà installée,
« Journaux » et « Performance » sont donnés au rôle `SUPERADMIN` s'il existe, sinon à `ADMIN`.

## Découpage

Chaque action a son propre droit : **Consulter, Créer, Modifier, Archiver, Supprimer** (selon ce qui existe pour le module).

| Module | Consulter | Créer | Modifier | Archiver | Supprimer | Autres |
|---|:-:|:-:|:-:|:-:|:-:|---|
| Utilisateurs | ✓ | ✓ | ✓ | | ✓ | |
| Profils et droits | ✓ | ✓ | ✓ | | ✓ | |
| Modèles de fabrication | ✓ | ✓ | ✓ | ✓ | | |
| Plans de fabrication par article | ✓ | ✓ | ✓ | ✓ | ✓ | Alertes |
| Documents génériques | ✓ | | | | | |
| Plans d'assemblage, produit fini, contrôle poste | ↑ | ✓ | ✓ | ✓ | ✓ | |
| Vérification machine | ↑ | ✓ | ✓ | ✓ | ✓ | |
| Échantillonnage | ↑ | ✓ | ✓ | ✓ | ✓ | |
| Structure des plans en cours de fabrication | ✓ | | ✓ | | | |
| Listes de référence | | ✓ | | | | |
| Formulaires | ✓ | ✓ | ✓ | | | Demander un modèle |
| Modèles Excel | ✓ | | | | | Publier |
| Journaux | ✓ | | | | | |
| Performance | ✓ | | | | | |

↑ : consultation commune, « Documents génériques ». Le tableau de bord, l'exécution des OF, le magasin, la traçabilité et
les documents externes ont des droits par fonction : ce sont des étapes de travail, pas des fiches à créer ou à modifier.

- **Brouillon** : il se modifie et s'active avec « Créer » ou « Modifier » ; un document actif, avec « Modifier » seulement.
- **Structure** : l'archiver est une modification.

## Créer un rôle

1. **Profils et droits** > « Nouveau profil » : un nom, les droits, « Enregistrer ».
2. **Utilisateurs** : choisir l'employé, puis ce rôle.

- Son code est tiré de son nom (« Chef d'équipe » → `CHEF_D_EQUIPE`) et ne change plus, même si le rôle est renommé.
- Un rôle encore attribué ne se supprime pas. Supprimé, il reste en base (`AppRole.Active = 0`) pour l'historique.
- Les rôles d'origine (`RolesApp.cs`) se renomment mais ne se suppriment pas : le programme s'en sert (voir « Ce qui reste
  lié au rôle »).

## À l'écran

- « Tout » coche ou décoche tous les droits, ou ceux d'un module.
- Cocher une action coche la consultation dont elle dépend ; décocher la consultation retire ses actions.
- Sans le droit de modifier, un document s'ouvre en lecture et les boutons correspondants n'apparaissent pas.

## Comment une requête est vérifiée

1. L'utilisateur est reconnu (session Windows ou formulaire, voir [AUTHENTIFICATION.md](AUTHENTIFICATION.md)).
2. La route porte `[Autoriser(Droits.X)]` ; avec plusieurs droits, un seul suffit. Le contrôleur porte la consultation, la
   méthode l'action : il faut les deux.
3. `VerificationDroits` lit les droits du rôle (`IDroitsParRole`, gardés 30 s en mémoire) et répond 403 s'il manque.
4. Si le droit dépend du document (type, brouillon ou actif), l'action le vérifie avec `DroitsDocument`, d'après le type lu
   en base et non celui de l'adresse.

Les droits ne sont jamais écrits dans le jeton : une modification faite à l'écran s'applique à la requête suivante, sans
reconnexion. Faite directement en base, elle s'applique en 30 secondes au plus. Avec plusieurs serveurs d'API, les autres
serveurs suivent aussi en 30 secondes.

Le front lit ses droits avec `GET /api/droits/miens`, à l'ouverture puis au plus une fois par minute. Ils ne servent qu'à
l'affichage (menu, pages, boutons).

## Règles

- Aucun rôle n'est verrouillé. Les droits des modules « Utilisateurs » et « Profils et droits » (`Droits.GestionDesAcces`)
  suivent deux règles, écrites dans `ProtectionAcces` :
  - il reste toujours un utilisateur actif qui les a **tous** : on ne peut ni les retirer à son profil, ni changer son
    profil, ni le désactiver ;
  - on ne peut pas donner un de ces droits sans l'avoir, ni agir sur un profil qui en a un de plus que le sien, ni sur ses
    utilisateurs.
- **Superadmin et administrateur limité** : créer le profil « Superadmin » avec tous les droits, l'attribuer à un
  utilisateur actif, puis décocher ce qu'on veut à l'administrateur. Sans « Profils et droits : modifier », il ne peut pas
  se redonner des droits.
- `ADMIN` a tous les droits au départ. Un droit ajouté plus tard est à lui donner dans la migration.
- Deux administrateurs sur le même rôle : le second enregistrement est refusé (409), il recharge et recommence.
- Chaque modification laisse une ligne dans `AuditLog` : droits ajoutés et retirés (`TableName = 'RoleDroit'`), rôle créé,
  renommé ou supprimé (`'AppRole'`), avec qui et quand. Elle se lit dans « Journal des modifications »
  (module [Sopal.Audit](../SopalTraceApp/Sopal.Audit/README.md)).

## Ce qui reste lié au rôle

Un rôle créé à l'écran n'a que ses droits ; ce qui suit ne concerne que les rôles d'origine :

- les e-mails envoyés à un rôle (plan manquant, document manquant…) ; une demande d'accès est envoyée à ceux qui ont « Utilisateurs : créer » ;
- le mode de connexion (`ADMIN` garde aussi le formulaire) ;
- les types de documents externes de chaque service (`ExternalDocumentType.UploadRole`) : « Déposer les documents de son
  service » ne propose rien à un rôle qui n'est le service d'aucun type, sauf avec « Étendre à tous les services » ;
- la page d'accueil préférée (`ACCUEIL_PAR_ROLE`) et les entrées retirées du menu d'un rôle pour l'alléger (`horsMenuDe`).

## Fichiers

| Côté | Fichier | Rôle |
|---|---|---|
| API | `Domain/Constants/Droits.cs` | Codes des droits, droits de gestion des accès, consultation dont dépend chaque droit |
| | `Domain/Constants/DroitsDocument.cs` | Droits d'écriture de chaque type de document |
| | `Api/Autorisation/` | Attribut `[Autoriser]` et vérification |
| | `Infrastructure/Services/Security/DroitsParRole.cs` | Lecture et mémoire des droits |
| | `Application/Services/ProtectionAcces.cs` | Dernier gestionnaire des accès, profils hors de portée |
| | `RolesEtDroitsService`, `RolesEtDroitsRepository`, `DroitsController` | Écran de gestion |
| Front | `constants/droits.js` | Mêmes codes |
| | `stores/droitsStore.js` | Droits de l'utilisateur, `peut(...)` |
| | `composables/useActionsDocument.js` | Boutons d'un document selon son type et son statut (pendant de `DroitsDocument`) |
| | `router/index.js` (`meta.droits`, `meta.modification`), `constants/navigation.js` | Pages et menu (rangé par groupe au-delà de 6 entrées) |
| | `views/Admin/RolesEtDroits.vue`, `composables/useDroitsRole.js` | Écran de gestion |

## Ajouter un droit

1. `Droits.cs` : la constante, et sa place dans `Tous`.
2. Base : `2_Contenu/02_ReferenceData` (droit et rôles de départ) **et** une nouvelle migration pour les bases installées, qui
   donne aussi le droit à `ADMIN`.
3. `[Autoriser(Droits.X)]` sur la route ; sa ligne dans `SopalTrace.Api.Tests/Autorisation/acces-par-route.txt`.
4. Front : `constants/droits.js`, puis la page, le menu ou le bouton.

Les tests échouent si les codes diffèrent entre le code, la base et le front, si une route n'a pas de protection, ou si
l'accès d'un rôle change par rapport au fichier de référence. `DroitsTests` compare aussi le résultat des migrations
(depuis `2026-12-12_DroitsParRole.sql`) au script `02` : ajouter la nouvelle à `Ajouts` dans `DroitsDesScripts.cs`.

**Nouveau type de document** : ses droits dans `DroitsDocument.cs` et `useActionsDocument.js`, rien d'autre à changer dans
les listes.

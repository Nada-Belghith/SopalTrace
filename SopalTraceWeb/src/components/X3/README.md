# Écrans de gestion (présentation Sage X3)

Exemple complet : `views/Admin/GestionHabilitations.vue`.

## Migrer une vue

1. Dans `router/index.js`, ajouter `ecran: 'x3'` au `meta` de la route : la vue occupe toute la place sous la barre du haut et
   gère son propre défilement.
2. Charger la liste avec `useListeSelection` (filtres, pages, flèches, saisie non enregistrée).
3. Construire la vue :

```vue
<EcranX3 titre="Gestion des affaires" :sections="sections" :actions="actions"
         :navigation="liste.navigation.value" :enregistrement="selection?.id"
         @naviguer="liste.naviguer" @action="a => a.executer()">
  <template #liste><ListeSelection … /></template>
  <SectionFiche id="general" titre="Général">
    <ChampFiche v-model="saisie.nom" libelle="Nom" obligatoire />
    <ChampFiche libelle="Code" lecture :model-value="selection.code" />
  </SectionFiche>
  <SectionFiche id="lignes" titre="Lignes"><TableauFiche :colonnes="…" :lignes="…" /></SectionFiche>
</EcranX3>
```

Un écran sans liste (tableau de bord, saisie d'un document) omet simplement le slot `liste`.

| Composant | Rôle |
|---|---|
| `EcranX3` | Page : liste, titre et flèches, onglets, contenu, barre d'actions |
| `ListeSelection` | Liste de gauche : filtres par colonne, pages, listes prédéfinies, agrandissement |
| `SectionFiche` | Bloc de la fiche, cible de l'onglet de même `id` ; `#entete` : à droite du titre |
| `ChampFiche` | Champ : saisie, liste de choix (`options`) ou lecture seule (`lecture`) |
| `CaseFiche` | Case à cocher, en colonnes (`large` : toute la largeur ; `partiel` : case « Tout » à moitié cochée) |
| `TableauFiche` | Tableau de lignes dans une section |
| `IndicateurFiche` | Chiffre clé d'un tableau de bord |
| `BarreActions` | Icônes de droite, sauf l'action `principale`, en toutes lettres près du titre ; une action : `{ cle, libelle, icone, desactive, danger, principale, executer }` |
| `BarreApplication`, `MenuNavigation` | Barre du haut et menu du rôle (posés par `MainLayout` sur tous les écrans) |

Le menu (filtré par les droits de chacun) est dans `constants/navigation.js`, les couleurs et arrondis dans `assets/x3.css`.

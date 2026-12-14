# Sopal.Audit

Journal des modifications réutilisable : **qui** a fait **quoi**, **quand**, **d'où**, avec la valeur **avant** et **après**.
Le module ne connaît aucune application. Il demande .NET 10, Entity Framework Core et SQL Server.

## Ce qui est écrit

| Action | Dans le journal |
|---|---|
| Création | Une ligne, avec les valeurs saisies et le nombre de lignes du document (pas une ligne de journal chacune) |
| Modification | Les champs changés seulement, avant et après. Rien si rien n'a changé |
| Suppression | Les valeurs perdues |
| Accès refusé (403) | La route demandée |
| Fichier téléchargé | Son nom |

- Lignes effacées puis recréées par un écran : rapprochées, seule la vraie différence est écrite (`LignesRecreees`).
- Même transaction que les données : pas de modification sans trace, pas de trace d'une modification refusée.
- Toutes les lignes d'une requête portent le même `OperationId` : une action de l'utilisateur se relit d'un bloc.
- Table en ajout seul : un trigger refuse `UPDATE` et `DELETE`.
- Ne sont **pas** écrits : les pages consultées, les champs masqués (mots de passe, jetons), le contenu des fichiers.

## L'installer dans une application

1. Ajouter le projet `Sopal.Audit` et exécuter `Sql/Installer.sql` dans la base.
2. Dans le `DbContext` : `modelBuilder.AddAudit();`
3. Dans `Program.cs` :

```csharp
builder.Services.AddAudit<MonDbContext, MonAnnuaire>(o =>
{
    o.Ignorer<Session>()                                   // table technique
     .Masquer("MotDePasseHash")                            // jamais écrit
     .Techniques("ModifiePar", "ModifieLe")                // tenus par l'application
     .Racine<Commande>(c => c.Numero)                      // ses lignes sont classées sous son nom
     .RattacherPar("CommandeId");
    o.NomsTables["Commande"] = "Commande client";          // facultatif : noms à l'écran
    o.Utilisateur = http => http.User.FindFirst("login")?.Value;
});
builder.Services.AddDbContext<MonDbContext>((sp, o) => o.UseSqlServer(chaine).AddAudit(sp));
…
app.UseAuthentication();
app.UseAudit();                                            // accès refusés et téléchargements
app.UseAuthorization();
```

4. Écrire `MonAnnuaire : IAnnuaireAudit` (noms des utilisateurs et des fonctions).
5. Lire avec `IConsultationAudit` (recherche, détail, export) depuis un contrôleur **protégé**.

Toutes les tables sont suivies par défaut : une table ajoutée plus tard l'est sans rien écrire.

## Écriture directe en SQL

`ExecuteUpdate`, `ExecuteDelete` et les procédures stockées échappent à `SaveChanges`. Les entourer :

```csharp
var lignes = bd.Commandes.Where(c => c.ClientId == id);
await bd.EcrireAvecAuditAsync(lignes, () => lignes.ExecuteUpdateAsync(s => s.SetProperty(c => c.Statut, "CLOS")));
```

## Dans SopalTrace

Réglages : `SopalTrace.Infrastructure/Audit/ConfigurationAudit.cs`. Fonction utilisée = droit de la route
(`Api/Autorisation/FonctionsAudit.cs`). Écrans : `views/Admin/JournalModifications.vue` et `JournalConnexions.vue`, droit
`JOURNAUX.CONSULTER`. Les connexions restent dans `JournalConnexions`, que le module ne gère pas.

## Pas encore fait

- **Conservation** : rien n'est archivé ni purgé, la durée est à décider. Le trigger interdit la suppression : l'archivage
  demandera une procédure dédiée.
- **Performance** : fait à part, dans le module [Sopal.Performance](../Sopal.Performance/README.md).

# Sopal.Performance

Indicateurs de performance réutilisables, ceux que toute application en service doit suivre (« signaux d'or » de Google SRE, méthode RED) :

| Indicateur | Mesure | Seuils par défaut (attention / alerte) |
|---|---|---|
| Trafic | Requêtes par minute, utilisateurs actifs (15 min) | – |
| Erreurs | Part des réponses 5xx | 1 % / 5 % |
| Latence | Médiane, p95, p99 (temps de réponse côté serveur) | p95 : 1 s / 3 s |
| Apdex | Satisfaction (T = 500 ms ; 5xx = mécontent) | 0,85 / 0,70 |
| Saturation | Processeur, mémoire, file d'attente des threads, requêtes en cours | CPU 70 % / 90 % ; file 10 / 100 |
| Disponibilité | Contrôles de santé (`HealthCheckService`), taille de la base | – |

Chaque route est suivie par son **modèle** (`api/documents/{id}`), jamais par l'adresse réelle : pas d'identifiant ni de donnée en base.
Les requêtes sont cumulées en mémoire par minute et par route, avec une répartition des durées en 11 paliers ; percentiles et Apdex se
recalculent sur n'importe quelle période. Une minute de trafic = une ligne par route ; les mesures sont effacées après 90 jours.

## L'installer dans une application

1. Ajouter le projet `Sopal.Performance` et exécuter `Sql/Installer.sql` dans la base.
2. Dans le `DbContext` : `modelBuilder.AddPerformance();`
3. Dans `Program.cs` :

```csharp
builder.Services.AddPerformance<MonDbContext>(o =>
{
    o.Utilisateur = http => http.User.FindFirst("login")?.Value;  // utilisateurs actifs (facultatif)
    o.JoursConservation = 90;
    o.Seuils.P95AlerteMs = 3000;                                    // seuils ajustables
});
…
app.UseForwardedHeaders();
app.UsePerformance();                                               // tout premier : voit aussi les erreurs 500
```

4. Lire avec `IConsultationPerformance.TableauAsync("1h" | "24h" | "7j" | "30j")` depuis un contrôleur **protégé**.

Si l'application utilise aussi Sopal.Audit, ignorer `PerfRequete` et `PerfSysteme` dans l'audit (tables techniques).

## Dans SopalTrace

- Écran **Administration › Performance**, droit `PERFORMANCE.CONSULTER` (donné au profil SUPERADMIN, sinon ADMIN).
- Route `GET api/performance?periode=1h`.

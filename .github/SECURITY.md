# Sécurité de SopalTrace

## Signaler une faille

Ne pas ouvrir d'issue publique. Utiliser **Security → Report a vulnerability** sur ce dépôt (signalement privé) :
seuls les responsables du dépôt voient le message. Indiquer la version concernée, les étapes pour reproduire et l'effet
constaté.

## Versions suivies

Seule la dernière version publiée (page « Releases ») et la branche `main` reçoivent les correctifs.

## Ce qui est vérifié en continu

| Contrôle | Où |
|---|---|
| Dépendances vulnérables (NuGet, npm) | CI à chaque envoi ; alertes et mises à jour Dependabot |
| Failles dans le code (C#, JavaScript, workflows) | CodeQL à chaque envoi sur `main`, à chaque pull request et chaque lundi |
| Secrets publiés par erreur | gitleaks à chaque envoi |

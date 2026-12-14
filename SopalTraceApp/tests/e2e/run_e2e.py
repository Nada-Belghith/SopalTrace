"""
Lance les suites E2E. Pour chaque groupe : base de test recréée (scripts SQL du dépôt + comptes de test),
API démarrée sur cette base, suites exécutées, API arrêtée. Code de sortie 1 si un contrôle échoue
ou si l'API a produit une erreur serveur.

Usage (depuis SopalTraceApp/, après « dotnet build ») :
    python tests/e2e/run_e2e.py                 # tous les groupes
    python tests/e2e/run_e2e.py e2e61 e2e62     # un groupe formé de ces suites

Variables : voir configuration.py, plus
    E2E_CONFIGURATION   Debug (défaut) ou Release : sortie de build de l'API utilisée
    E2E_CONNECTION      chaîne de connexion de l'API (défaut : LocalDB + E2E_DB)
    E2E_TMP             dossier des scripts préparés ; avec SQL Server dans Docker, un dossier monté au même chemin

API déjà installée (recette IIS) : l'API n'est pas lancée par ce script, mais redémarrée après chaque base recréée.
    E2E_API_EXTERNE        commande qui redémarre l'API (ex. recyclage du pool IIS)
    E2E_SCRIPT_APRES_BASE  script SQL passé sur chaque base recréée (ex. accès du compte de l'API)
    E2E_JOURNAL_API        dossier des journaux de l'API (Serilog), lus pour compter les erreurs serveur
"""
import os
import re
import subprocess
import sys
import tempfile
import time
import urllib.request
from pathlib import Path

ICI = Path(__file__).resolve().parent
sys.path.insert(0, str(ICI))
from configuration import BASE, DB, SECRET, SQLCMD, sql  # noqa: E402

RACINE = ICI.parent.parent
SCRIPTS_SQL = RACINE / 'SopalTrace.Infrastructure' / 'ScriptsSQL'
# Production : 01 + 02 seulement. Les tests ajoutent la copie des tables Sage (03) et la démonstration (04).
SCRIPTS = ['1_Creation/01_Create_SopalTraceDB.sql', '2_Contenu/02_ReferenceData_SopalTraceDB.sql',
           '3_Exemples/03_SageMirrorData_SopalTraceDB.sql', '3_Exemples/04_DemoData_SopalTraceDB.sql']
CONFIGURATION = os.environ.get('E2E_CONFIGURATION', 'Debug')
# Erreurs qui cassent l'application : exception non gérée (réponse 500), tâche de fond en échec, arrêt fatal.
# Les erreurs attendues des tests (e-mail sans serveur SMTP, conflits provoqués exprès) ne comptent pas.
# Formats reconnus : fichier Serilog « [ERR] … » et console « [13:35:11 ERR] … ».
ERREUR_GRAVE = re.compile(r'(?:\[|\s)(?:FTL\]|ERR\] (?:Erreur non gérée|Planification|Import des modèles))')
PORT = re.search(r':(\d+)/', BASE).group(1)

# Chaque groupe part d'une base neuve : les suites d'un même groupe partagent les OF de démonstration.
GROUPES = [
    ['e2e41', 'e2e44', 'e2e45', 'e2e55'],
    ['e2e43'], ['e2e42'], ['e2e40'], ['e2e52'], ['e2e54'], ['e2e60'], ['e2e61'], ['e2e62'], ['e2e63'], ['e2e64'], ['e2e65'], ['e2e66'], ['e2e67'], ['e2e68'],
]


def recreer_base():
    sql(f"IF DB_ID('{DB}') IS NOT NULL BEGIN ALTER DATABASE [{DB}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{DB}]; END",
        base='master')
    racine_tmp = os.environ.get('E2E_TMP')
    if racine_tmp:
        os.makedirs(racine_tmp, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=racine_tmp) as dossier:
        # Avec SQL Server dans Docker, sqlcmd lit les scripts sous un autre utilisateur (mssql) : le dossier temporaire
        # (créé en 0700) et ses fichiers doivent lui être lisibles.
        os.chmod(dossier, 0o755)
        for nom in SCRIPTS + ['comptes_e2e.sql']:
            source = (SCRIPTS_SQL / nom) if nom in SCRIPTS else (ICI / nom)
            texte = source.read_text(encoding='utf-8-sig')
            texte = re.sub(r'\bSopalTraceDB\b', DB, texte)
            cible = Path(dossier) / source.name
            cible.write_text(texte, encoding='utf-8')
            os.chmod(cible, 0o644)
            base = 'master' if nom == SCRIPTS[0] else DB
            r = subprocess.run([*SQLCMD, '-d', base, '-b', '-f', '65001', '-i', str(cible)], capture_output=True, text=True)
            if r.returncode != 0:
                raise SystemExit(f'Échec de {nom} :\n{(r.stdout + r.stderr)[-2000:]}')
    apres = os.environ.get('E2E_SCRIPT_APRES_BASE')
    if apres:
        r = subprocess.run([*SQLCMD, '-d', DB, '-b', '-f', '65001', '-i', apres], capture_output=True, text=True)
        if r.returncode != 0:
            raise SystemExit(f'Échec de {apres} :\n{(r.stdout + r.stderr)[-2000:]}')


def demarrer_api(journal):
    # Framework lu dans le projet : le chemin suit les montées de version de .NET.
    projet = (RACINE / 'SopalTrace.Api' / 'SopalTrace.Api.csproj').read_text(encoding='utf-8-sig')
    framework = re.search(r'<TargetFramework>([^<]+)</TargetFramework>', projet).group(1)
    dll = RACINE / 'SopalTrace.Api' / 'bin' / CONFIGURATION / framework / 'SopalTrace.Api.dll'
    if not dll.exists():
        raise SystemExit(f'{dll} introuvable : lancer « dotnet build -c {CONFIGURATION} » avant.')
    env = dict(os.environ,
               ConnectionStrings__SopalTraceConnection=os.environ.get(
                   'E2E_CONNECTION', f'Server=(localdb)\\MSSQLLocalDB;Database={DB};Trusted_Connection=True;TrustServerCertificate=True'),
               Jwt__Secret=SECRET.decode(),
               Auth__RequetesParMinute='40',
               # Modèles Excel de test importés au démarrage (l'application n'en livre aucun).
               Rapports__ImporterModelesLivres='true',
               Rapports__DossierModelesLivres=str(RACINE / 'tests' / 'fixtures' / 'modeles'),
               ASPNETCORE_ENVIRONMENT='Development',
               ASPNETCORE_URLS=f'http://127.0.0.1:{PORT}')
    api = subprocess.Popen(['dotnet', str(dll)], cwd=dll.parent, env=env, stdout=journal, stderr=subprocess.STDOUT)
    for _ in range(60):
        try:
            with urllib.request.urlopen(BASE + '/health', timeout=2) as r:
                if r.status == 200:
                    attendre_modeles_de_test()
                    return api
        except Exception:
            time.sleep(2)
    api.kill()
    raise SystemExit("L'API n'a pas démarré (voir le journal).")


def attendre_modeles_de_test(secondes=120):
    """L'API importe en tâche de fond le modèle dédié de chaque formulaire de départ : les suites ne commencent qu'une
    fois cet import terminé (sinon une suite peut archiver un formulaire avant qu'il reçoive son modèle)."""
    attendus = ("SELECT COUNT(*) FROM ReportTemplateInitialForm i WHERE EXISTS "
                "(SELECT 1 FROM Ref_Formulaire f WHERE f.CodeReference = i.FormCodeReference AND f.Statut <> 'ARCHIVE')")
    faits = ("SELECT COUNT(*) FROM ReportTemplateInitialForm i WHERE EXISTS (SELECT 1 FROM ReportTemplateAssignment a "
             "JOIN Ref_Formulaire f ON f.Id = a.FormId WHERE f.CodeReference = i.FormCodeReference)")
    fin = time.time() + secondes
    while time.time() < fin:
        if sql(faits) == sql(attendus):
            return
        time.sleep(1)
    print("   import des modèles de test incomplet après l'attente (voir le journal de l'API)")


def lancer_suites(groupe):
    echecs = 0
    for suite in groupe:
        r = subprocess.run([sys.executable, str(ICI / f'{suite}.py')], cwd=ICI, capture_output=True, text=True,
                           encoding='utf-8', errors='replace', env=dict(os.environ, PYTHONIOENCODING='utf-8'))
        ko = [l for l in r.stdout.splitlines() if l.startswith('KO')]
        bilans = re.findall(r'(\d+) OK / (\d+) KO', r.stdout)
        print(f"{suite}: {' | '.join(f'{a} OK / {b} KO' for a, b in bilans) or 'aucun bilan'}")
        for l in ko:
            print('   ' + l[:300])
        if r.returncode != 0 or not bilans:
            print('   ' + (r.stderr.strip().splitlines() or ['sortie anormale'])[-1])
            echecs += 1
        echecs += sum(int(b) for _, b in bilans)
    return echecs


def executer_sur_api_externe(groupe, commande):
    """API installée à part (IIS) : redémarrée sur la base neuve, erreurs lues dans ses journaux Serilog."""
    dossier = os.environ.get('E2E_JOURNAL_API')
    r = subprocess.run(commande, shell=True, capture_output=True, text=True)
    if r.returncode != 0:
        raise SystemExit(f"Redémarrage de l'API impossible :\n{r.stdout}{r.stderr}")
    for _ in range(60):
        try:
            with urllib.request.urlopen(BASE + '/health', timeout=5) as reponse:
                if reponse.status == 200:
                    break
        except Exception:
            time.sleep(2)
    else:
        raise SystemExit("L'API ne répond pas après son redémarrage.")
    attendre_modeles_de_test()
    # Journaux mesurés après le redémarrage : l'ancien processus, privé de sa base recréée, n'est pas compté.
    tailles = {p: p.stat().st_size for p in Path(dossier).glob('*.txt')} if dossier else {}
    echecs = lancer_suites(groupe)
    erreurs = 0
    if dossier:
        for p in Path(dossier).glob('*.txt'):
            with open(p, encoding='utf-8', errors='replace') as f:
                f.seek(tailles.get(p, 0))
                lignes = [l for l in f if ERREUR_GRAVE.search(l)]
            erreurs += len(lignes)
            for l in lignes[:5]:
                print('   ' + l.strip()[:300])
    print(f'   erreurs serveur : {erreurs}')
    return echecs + erreurs


def executer(groupe):
    recreer_base()
    externe = os.environ.get('E2E_API_EXTERNE')
    if externe:
        return executer_sur_api_externe(groupe, externe)
    with tempfile.NamedTemporaryFile('w+', suffix='.log', delete=False, encoding='utf-8') as journal:
        api = demarrer_api(journal)
        try:
            echecs = lancer_suites(groupe)
        finally:
            api.terminate()
            try:
                api.wait(timeout=15)
            except subprocess.TimeoutExpired:
                api.kill()
        journal.seek(0)
        lignes = [l for l in journal if ERREUR_GRAVE.search(l)]
        erreurs = len(lignes)
    for l in lignes[:5]:
        print('   ' + l.strip()[:300])
    print(f'   erreurs serveur : {erreurs}')
    # Journal de l'API gardé seulement en cas d'échec (à lire), sinon supprimé : il ne s'accumule pas dans le dossier temporaire.
    if echecs + erreurs:
        print(f"   journal de l'API : {journal.name}")
    else:
        os.remove(journal.name)
    return echecs + erreurs


def main():
    groupes = [sys.argv[1:]] if len(sys.argv) > 1 else GROUPES
    total = sum(executer(g) for g in groupes)
    sql(f"IF DB_ID('{DB}') IS NOT NULL BEGIN ALTER DATABASE [{DB}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{DB}]; END",
        base='master')
    print('\nE2E : ' + ('tout est vert' if total == 0 else f'{total} échec(s)'))
    sys.exit(1 if total else 0)


if __name__ == '__main__':
    main()

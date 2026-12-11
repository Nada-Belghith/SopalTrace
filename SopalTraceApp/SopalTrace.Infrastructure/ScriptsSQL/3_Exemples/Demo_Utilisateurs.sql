-- =================================================================================
-- SopalTraceDB — Table des utilisateurs : EXEMPLES avec et sans compte Windows (jamais en production)
--
-- dbo.Employe (fournie par l'ERP)  : Matricule | Nom | CompteWindows ('SOPAL\prenom.nom' ou NULL) | Email | RoleMetier | Actif
-- dbo.UtilisateursApp (l'accès)     : EmployeId → Employe.Id | RoleId → AppRole.Id | mot de passe et état du compte
-- CompteWindows décide de la méthode de connexion :
--   renseigné → l'espace s'ouvre avec la session Windows ; NULL → formulaire matricule / mot de passe ;
--   un administrateur ayant un compte Windows peut utiliser les deux.
--
-- Exemples : 88891 à 88893 (compte Windows fictif « SOPAL\exemple.* »), 88894 et 88895 (formulaire, mot de passe
-- Passw0rdE2E!), 88896 (employé sans accès : rôle à lui associer depuis Administration → Utilisateurs).
-- À exécuter APRÈS 01 et 02 (base existante : après la migration 2026-12-11_ConnexionWindowsEtEmploye.sql). Rejouable.
--
-- Tant que l'ERP ne remplit pas dbo.Employe, un vrai employé s'ajoute de la même façon ; son rôle se choisit ensuite dans
-- l'écran Administration → Utilisateurs :
--   INSERT INTO dbo.Employe (Matricule, Nom, CompteWindows, Email) VALUES ('12345', 'Jean Dupont', 'SOPAL\jean.dupont', 'jean.dupont@sopal.com');
-- =================================================================================
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
SET NOCOUNT ON;
GO
USE SopalTraceDB;
GO

IF OBJECT_ID('dbo.Employe', 'U') IS NULL
BEGIN
    RAISERROR('Exécuter d''abord la migration 2026-12-11_ConnexionWindowsEtEmploye.sql (table Employe).', 16, 1);
    SET NOEXEC ON;
END
GO

BEGIN TRANSACTION;

DECLARE @exemples TABLE (Matricule VARCHAR(20), Nom VARCHAR(100), Role VARCHAR(50), CompteWindows VARCHAR(256) NULL, Acces BIT);
INSERT INTO @exemples VALUES
('88891', 'Exemple Responsable Qualite',   'RESPONSABLE_QUALITE', 'SOPAL\exemple.qualite',     1),
('88892', 'Exemple Responsable DI',        'RESPONSABLE_DI',      'SOPAL\exemple.di',          1),
('88893', 'Exemple Superviseur Qualite',   'SUPERVISEUR_QUALITE', 'SOPAL\exemple.superviseur', 1),
('88894', 'Exemple Operateur',             'OPERATEUR',           NULL,                  1),
('88895', 'Exemple Magasinier',            'MAGASINIER',          NULL,                  1),
('88896', 'Exemple Employe Sans Acces',    'OPERATEUR',           NULL,                  0);

INSERT INTO dbo.Employe (Matricule, Nom, CompteWindows, Email, RoleMetier)
SELECT e.Matricule, e.Nom, e.CompteWindows, CONCAT('exemple', e.Matricule, '@sopaltrace.local'), e.Role FROM @exemples e
WHERE NOT EXISTS (SELECT 1 FROM dbo.Employe a WHERE a.Matricule = e.Matricule);

-- Sans compte Windows : empreinte BCrypt de Passw0rdE2E!. Avec : aucun mot de passe, la session Windows suffit.
INSERT INTO dbo.UtilisateursApp (EmployeId, MotDePasseHash, RoleId, AccountStatus, ReviewedBy, ReviewedAt, ReviewComment)
SELECT a.Id,
       CASE WHEN a.CompteWindows IS NULL THEN '$2a$11$vZ/Jzy.0tuOJE8MdYiAO5.cZ2uEjKHeqMhDbNttX2ch6E1sr5o9Qq' END,
       r.Id, 'ACTIVE', 'SYSTEM', SYSDATETIME(), 'Exemple (script Demo_Utilisateurs.sql)'
FROM @exemples e JOIN dbo.AppRole r ON r.Code = e.Role JOIN dbo.Employe a ON a.Matricule = e.Matricule
WHERE e.Acces = 1 AND NOT EXISTS (SELECT 1 FROM dbo.UtilisateursApp u WHERE u.EmployeId = a.Id);

COMMIT TRANSACTION;

SELECT * FROM dbo.V_AccesUtilisateurs WHERE Actif = 1 ORDER BY Matricule;
GO

SET NOEXEC OFF;
GO

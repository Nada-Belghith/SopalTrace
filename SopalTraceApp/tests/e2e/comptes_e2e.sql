SET QUOTED_IDENTIFIER ON;
-- Employés supplémentaires de l'annuaire pour les E2E : un second superviseur et un second administrateur
-- (tests de modifications concurrentes entre deux personnes du même rôle).
INSERT INTO dbo.Employe (Matricule, Nom, Actif, RoleMetier, Email) VALUES
('44445', 'Superviseur Test 2', 1, 'SUPERVISEUR_QUALITE', 'superviseur2@s.com'),
('66667', 'Admin Test 2', 1, 'ADMIN', 'admin2@s.com'),
('88885', 'Responsable DI Test', 1, 'RESPONSABLE_DI', 'responsable.di@s.com');

-- Comptes de test déjà activés : identifiant = 00000000-0000-0000-0000-0000000<matricule>, tampon de sécurité connu,
-- mot de passe Passw0rdE2E! (empreinte BCrypt). Le rôle du compte est celui porté par les jetons des suites.
INSERT INTO dbo.UtilisateursApp (Id, EmployeId, MotDePasseHash, RoleId, AccountStatus, SecurityStamp)
SELECT CAST('00000000-0000-0000-0000-0000000' + a.Matricule AS UNIQUEIDENTIFIER), a.Id,
       '$2a$11$vZ/Jzy.0tuOJE8MdYiAO5.cZ2uEjKHeqMhDbNttX2ch6E1sr5o9Qq', r.Id, 'ACTIVE', '11111111-2222-3333-4444-555555555555'
FROM dbo.Employe a JOIN dbo.AppRole r ON r.Code = a.RoleMetier
WHERE a.Matricule IN ('22222', '33333', '44444', '44445', '55555', '66666', '66667', '88881', '88882', '88883', '88884', '88885');

-- Leurs rôles pré-attribués (script 04) sont donc sans objet.
DELETE FROM dbo.PreassignedRole WHERE EmployeId IN (SELECT Id FROM dbo.Employe WHERE Matricule IN ('22222', '33333', '44444', '55555', '66666', '88881', '88882', '88883', '88884'));

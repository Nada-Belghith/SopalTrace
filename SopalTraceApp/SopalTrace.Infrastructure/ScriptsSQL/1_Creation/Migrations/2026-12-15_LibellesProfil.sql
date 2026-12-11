-- =================================================================================
-- Migration 2026-12-15 : à l'écran, un rôle de SopalTrace s'appelle « profil » (deux libellés ; les codes ne changent pas).
-- Après 2026-12-14_GestionDesRoles.sql. L'application peut rester ouverte. Rejouable.
-- =================================================================================
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
SET NOCOUNT ON;
GO
USE SopalTraceDB;
GO

UPDATE dbo.Module SET Libelle = N'Profils et droits' WHERE Code = 'ROLES_DROITS';
UPDATE dbo.Droit SET Libelle = N'Modifier : profil, déverrouillage, sessions' WHERE Code = 'UTILISATEURS.MODIFIER';
GO

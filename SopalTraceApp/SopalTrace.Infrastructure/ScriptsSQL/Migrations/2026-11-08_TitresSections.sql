-- =================================================================================
-- Migration 2026-11-08 : titres des sections de plan.
--   1. TypeSection.Libelle (300 caractères, facultatif) = titre complet de la section dans les plans ;
--      NULL = type non proposé dans les plans (réservé au produit fini).
--   2. Nouvelle colonne TypeSection.LibelleProduitFini = titre dans un plan de produit fini
--      (NULL = type non proposé dans les plans de produit fini).
--   3. ECHANTILLONNAGE_3789 devient ECHANTILLONNAGE : échantillonnage sans norme, le nombre d'échantillons vient
--      de la périodicité.
--   4. Les sections déjà enregistrées reprennent leur titre (+ « (périodicité) »).
-- Rejouable, tout ou rien. Compatible SQL Server 2016 (niveau de compatibilité 130).
-- =================================================================================
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
SET NOCOUNT ON;
GO
USE SopalTraceDB;
GO

IF COL_LENGTH('dbo.TypeSection', 'Libelle') < 300
   OR COLUMNPROPERTY(OBJECT_ID('dbo.TypeSection'), 'Libelle', 'AllowsNull') = 0
    ALTER TABLE dbo.TypeSection ALTER COLUMN Libelle VARCHAR(300) NULL;
IF COL_LENGTH('dbo.TypeSection', 'LibelleProduitFini') IS NULL
    ALTER TABLE dbo.TypeSection ADD LibelleProduitFini VARCHAR(300) NULL;
GO

BEGIN TRANSACTION;

-- 1. Échantillonnage sans norme : ECHANTILLONNAGE_3789 → ECHANTILLONNAGE (les sections le gardent : lien par Id).
UPDATE dbo.TypeSection SET TypeNormalise = 'ECHANTILLONNAGE'
WHERE TypeNormalise = 'ECHANTILLONNAGE_3789'
  AND NOT EXISTS (SELECT 1 FROM dbo.TypeSection WHERE TypeNormalise = 'ECHANTILLONNAGE');

-- 2. Titres des types de section.
UPDATE t SET t.Libelle = n.Libelle, t.LibelleProduitFini = n.LibelleProduitFini
FROM dbo.TypeSection t
JOIN (VALUES
    ('REGLAGE',              'Caractéristiques à contrôler aux réglages', NULL),
    ('REGLAGE_PROD',         'Caractéristiques à contrôler au réglage et en cours de production', NULL),
    ('ECHANTILLONNAGE',      NULL, 'Contrôle Produit Fini par échantillonnage'),
    ('ECHANTILLONNAGE_2859', 'Caractéristiques à contrôler par échantillonnage en cours de production (Selon FE0591 : Effectif de l’échantillon /poste (A/B) (p/h))',
                             'Contrôle Produit Fini par échantillonnage (selon ISO 2859-1 : Tableau 2-A, avec un NQA de 0,65)'),
    ('ECHANTILLONNAGE_3951', NULL, 'Contrôle Produit Fini par échantillonnage (selon ISO 3951-1 : Tableau 2, avec un NQA de 0,65)'),
    ('LOT_OF',               'Caractéristiques à contrôler au niveau du lot (OF) (la première et la dernière pièce et 0,01% du lot)', NULL),
    ('LOT_POSTE',            'Caractéristiques à contrôler au niveau du lot (OF) (la première et la dernière pièce pour chaque poste)', NULL),
    ('TOUS_PIECES',          'Caractéristiques à contrôler (100% des pièces/h)', NULL)
) n (TypeNormalise, Libelle, LibelleProduitFini) ON n.TypeNormalise = t.TypeNormalise;

-- 3. Titre des sections enregistrées = titre du type pour leur document (LibellesSection.TitreType :
--    LibelleProduitFini dans un plan de produit fini, Libelle ailleurs) + « (périodicité) » (LibellesSection.Periodicite).
--    Type sans titre pour ce document : la section garde son titre actuel.
UPDATE s SET s.LibelleSection = LEFT(
    CASE WHEN e.TypeDocumentCode = 'PLAN_PF' THEN t.LibelleProduitFini ELSE t.Libelle END
    + CASE WHEN p.Id IS NULL THEN '' ELSE ' (' +
        CASE p.Unite
          WHEN 'HEURE' THEN
            CASE WHEN p.NbrPieces = 100 THEN '100% des pièces / '
                 ELSE CAST(p.NbrPieces AS VARCHAR(10)) + ' pièce' + CASE WHEN p.NbrPieces > 1 THEN 's' ELSE '' END + ' / ' END
            + CASE WHEN p.NbrHeures IS NULL OR p.NbrHeures = 1 THEN 'heure' ELSE CAST(p.NbrHeures AS VARCHAR(10)) + ' heures' END
          WHEN 'ECHANTILLON' THEN CAST(p.NbrPieces AS VARCHAR(10)) + ' échantillon' + CASE WHEN p.NbrPieces > 1 THEN 's' ELSE '' END
          ELSE 'une série de ' + CAST(p.NbrPieces AS VARCHAR(10)) + ' pièce' + CASE WHEN p.NbrPieces > 1 THEN 's' ELSE '' END
        END + ')' END, 300)
FROM dbo.Document_Section s
JOIN dbo.Document_Entete e ON e.Id = s.EnteteId
JOIN dbo.TypeSection t ON t.Id = s.TypeSectionId
LEFT JOIN dbo.Periodicite p ON p.Id = s.PeriodiciteId
WHERE CASE WHEN e.TypeDocumentCode = 'PLAN_PF' THEN t.LibelleProduitFini ELSE t.Libelle END IS NOT NULL;

COMMIT TRANSACTION;
GO

-- 4. Au moins un des deux titres est renseigné.
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_TypeSection_UnTitre')
    ALTER TABLE dbo.TypeSection ADD CONSTRAINT CK_TypeSection_UnTitre CHECK (Libelle IS NOT NULL OR LibelleProduitFini IS NOT NULL);
GO

SELECT TypeNormalise, Libelle, LibelleProduitFini FROM dbo.TypeSection ORDER BY TypeNormalise;
PRINT 'Titres des sections mis à jour.';
GO

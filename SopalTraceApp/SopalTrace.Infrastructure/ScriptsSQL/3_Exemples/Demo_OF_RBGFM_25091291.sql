-- =================================================================================
-- SopalTraceDB — Exemple RÉEL d'OF d'assemblage RBGFM (démonstration / recette, jamais en production)
--
-- OF 25091291 : robinet de gaz BUTAGAZ Tunisie, article 25AKA01-1-6 (famille RBGFM, robinet manuel).
--   * Nomenclature : plan Sopal 25AKA01-1-6 (corps, volant, piston, joint, limiteur, goupille, graisse, emballage).
--   * Corps et volant : semi-finis usinés chez Sopal. Leur « lot » dans le registre de traçabilité est le n° de leur
--     OF d'usinage : 25091292 (corps 2644201-1-8) et 25091295 (volant 31BV201-1-1), contrôles d'usinage clôturés.
--   * Piston : semi-fini fabriqué chez Sopal, son lot est un n° d'OF (pas de contrôle de réception).
--   * Autres composants (limiteur, joint, goupille, graisse, notice, séparations, carton) : achetés, leur lot est le n°
--     de RÉCEPTION Sage (table Reception), contrôlé au scan : A / AD acceptés, R refusé, Q (pas encore contrôlé) accepté
--     après confirmation du magasinier.
--     Pour essayer les refus : cd:3834000-1-2/lot:25040099/rpt:RC (réception refusée R), cd:4112000-1-1/lot:25070099/rpt:RC (Q).
--   * Le magasinier scanne ce qu'il veut parmi la nomenclature ; l'opérateur demande au magasin ce qui manque.
--   * Le registre propose les lots scannés. Le scan ne relève que les n° de lot, pas les quantités : la quantité d'un lot
--     est répartie sur plusieurs paquets portant le même n°, un seul scan par lot suffit (étiquette : article, lot,
--     rapport de contrôle obligatoire). Étiquettes RÉELLES à scanner (Magasin > Préparation des OF, OF 25091291) :
--         cd:2903S01-1-1/lot:25080017/rpt:65316   cd:2903S01-1-1/lot:25080015/rpt:65255
--         cd:2903S01-1-1/lot:25080014/rpt:65256                                   (piston, 3 lots)
--         cd:3825000-1-2/lot:25070032/rpt:65001   cd:3825000-1-2/lot:25080025/rpt:65470   (limiteur, 2 réceptions)
--         cd:3834000-1-2/lot:25040013/rpt:63525                                   (joint auto-serreur)
--         cd:4112000-1-1/lot:25070012/rpt:64833                                   (goupille)
--     Même réception 25080025 pour deux articles : limiteur (rapport 65470) et joint torique 10.5 x 2 (rapport 65469).
--     Laiton Ø18 M1180RP, réception 25070028 (rapport 65005) : matière de l'usinage, pas de cet OF d'assemblage.
--     Graisse, notice, séparations, carton (réceptions d'exemple, n° fictifs) :
--         cd:C118000/lot:25090101/rpt:RC   cd:E452000/lot:25090102/rpt:RC   cd:E256000/lot:25090103/rpt:RC
--         cd:E257000/lot:25090104/rpt:RC   cd:E1BU000/lot:25090105/rpt:RC
--
-- À exécuter APRÈS les scripts 01 à 04 (et la migration 2026-11-08_ReceptionsEtDemandesMagasin). Rejouable : rien n'est écrasé ni dupliqué. Compatible SQL Server 2016.
-- =================================================================================
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
SET NOCOUNT ON;
GO
USE SopalTraceDB;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.ProduitFini WHERE CodeArticle = '25AKA01-1-6' AND FamilleProduitFiniCode = 'RBGFM')
BEGIN
    RAISERROR('Exécuter d''abord les scripts 01 à 04 (article 25AKA01-1-6 de la famille RBGFM).', 16, 1);
    SET NOEXEC ON;
END
GO

BEGIN TRANSACTION;

-- 1. Articles de la nomenclature absents de la copie Sage.
INSERT INTO dbo.Article (CodeArticle, Designation, NatureArticleCode, TypeArticle)
SELECT v.Code, v.Designation, v.Nature, v.TypeArticle
FROM (VALUES
    ('2644201-1-8', 'Corps robinet de gaz moyenne carotte court carrée 26', 'CORPS', 'SF'),
    ('31BV201-1-1', 'Volant robinet de gaz Butagaz L14', 'VOLANT', 'SF'),
    ('3825000-1-2', 'Limiteur de débit (Type D)', 'LIM_DEBIT', 'COMPOSANT'),
    ('3834000-1-2', 'Joint auto-serreur robinet de gaz Ø13,5 x Ø8 x 7.5', 'JOINT', 'COMPOSANT')
) v (Code, Designation, Nature, TypeArticle)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Article a WHERE a.CodeArticle = v.Code);

UPDATE dbo.Article SET Designation = 'Robinet de gaz BUTAGAZ Tunisie' WHERE CodeArticle = '25AKA01-1-6';

-- 2. Nomenclature de 25AKA01-1-6 (repères 1 à 11 du plan).
INSERT INTO dbo.BOMD_Nomenclature (ArticleParent, CodeComposant, CodeAlternative, QuantiteRequise)
SELECT '25AKA01-1-6', v.Composant, 1, v.Quantite
FROM (VALUES
    ('2644201-1-8', 1),       -- 1  corps
    ('2903S01-1-1', 1),       -- 2  piston de gaz complet
    ('31BV201-1-1', 1),       -- 3  volant
    ('3834000-1-2', 1),       -- 4  joint auto-serreur
    ('3825000-1-2', 1),       -- 5  limiteur de débit
    ('4112000-1-1', 1),       -- 6  goupille carrée
    ('C118000', 0.001),       -- 7  graisse
    ('E452000', 0.02),        -- 8  notice
    ('E256000', 0.18),        -- 9  séparation 204 x 103
    ('E257000', 0.08),        -- 10 séparation 405 x 103
    ('E1BU000', 0.02)         -- 11 carton
) v (Composant, Quantite)
WHERE NOT EXISTS (SELECT 1 FROM dbo.BOMD_Nomenclature b WHERE b.ArticleParent = '25AKA01-1-6' AND b.CodeComposant = v.Composant);

-- 3. OF : l'assemblage et les OF d'usinage du corps et du volant (registre de traçabilité).
INSERT INTO dbo.MFGHEAD_OrdreFabrication (NumeroOF, CodeArticle, QuantitePrevue, QuantiteLancee, QuantiteReelle, StatutOF, DateDebut, DateFin)
SELECT v.NumeroOF, v.Article, v.Qte, v.Qte, v.QteReelle, v.Statut, v.Debut, v.Fin
FROM (VALUES
    ('25091291', '25AKA01-1-6', 19989, 0,   'EN_COURS', CAST(GETDATE() AS DATETIME2(3)), CAST(GETDATE() AS DATETIME2(3))),
    ('25091292', '2644201-1-8', 5000, 5000, 'TERMINE',  CAST('2025-09-08' AS DATETIME2(3)), CAST('2025-09-12' AS DATETIME2(3))),
    ('25091295', '31BV201-1-1', 5000, 5000, 'TERMINE',  CAST('2025-09-09' AS DATETIME2(3)), CAST('2025-09-12' AS DATETIME2(3)))
) v (NumeroOF, Article, Qte, QteReelle, Statut, Debut, Fin)
WHERE NOT EXISTS (SELECT 1 FROM dbo.MFGHEAD_OrdreFabrication o WHERE o.NumeroOF = v.NumeroOF);

-- 4. Besoins de l'OF d'assemblage = nomenclature × quantité, comme Sage les crée au lancement.
INSERT INTO dbo.MFGMAT_BesoinOF (NumeroOF, CodeArticle, QuantiteRequise, QuantiteSortie)
SELECT '25091291', b.CodeComposant, b.QuantiteRequise * 19989, 0
FROM dbo.BOMD_Nomenclature b
WHERE b.ArticleParent = '25AKA01-1-6'
  AND NOT EXISTS (SELECT 1 FROM dbo.MFGMAT_BesoinOF m WHERE m.NumeroOF = '25091291' AND m.CodeArticle = b.CodeComposant);

-- Quantité réelle de l'OF : 19 989 (corrige une base où l'exemple a été chargé avec 5 000).
UPDATE dbo.MFGHEAD_OrdreFabrication SET QuantitePrevue = 19989, QuantiteLancee = 19989
WHERE NumeroOF = '25091291' AND QuantitePrevue <> 19989;
UPDATE m SET m.QuantiteRequise = b.QuantiteRequise * 19989
FROM dbo.MFGMAT_BesoinOF m
JOIN dbo.BOMD_Nomenclature b ON b.ArticleParent = '25AKA01-1-6' AND b.CodeComposant = m.CodeArticle
WHERE m.NumeroOF = '25091291' AND m.QuantiteRequise <> b.QuantiteRequise * 19989;

-- 5. Contrôles d'usinage clôturés du corps et du volant : leurs OF deviennent des lots acceptés par le registre.
INSERT INTO dbo.Exec_ControleOF (Id, NumeroOF, OperationCode, TypeOf, Statut, DateDebut, DateFin)
SELECT NEWID(), v.NumeroOF, 'USINAG', 'FAB', 'CLOTURE', v.Debut, v.Fin
FROM (VALUES
    ('25091292', CAST('2025-09-08' AS DATETIME2(3)), CAST('2025-09-12' AS DATETIME2(3))),
    ('25091295', CAST('2025-09-09' AS DATETIME2(3)), CAST('2025-09-12' AS DATETIME2(3)))
) v (NumeroOF, Debut, Fin)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Exec_ControleOF e WHERE e.NumeroOF = v.NumeroOF AND e.OperationCode = 'USINAG');

-- 6. Réceptions Sage des composants achetés (n° de réception = n° de lot sur l'étiquette).
INSERT INTO dbo.Reception (NumeroReception, CodeArticle, DateReception, Quantite, StatutControle)
SELECT v.Numero, v.Article, v.DateRec, v.Qte, v.Statut
FROM (VALUES
    ('25070032', '3825000-1-2', CAST('2025-07-03' AS DATETIME2(3)), 10000, 'A'),   -- limiteur
    ('25080025', '3825000-1-2', CAST('2025-08-02' AS DATETIME2(3)), 10000, 'AD'),  -- limiteur, accepté par dérogation
    ('25040013', '3834000-1-2', CAST('2025-04-01' AS DATETIME2(3)), 20000, 'A'),   -- joint auto-serreur
    ('25070028', 'M1180RP',     CAST('2025-07-04' AS DATETIME2(3)), NULL,  'A'),   -- laiton Ø18 (usinage)
    ('25070012', '4112000-1-1', CAST('2025-07-01' AS DATETIME2(3)), 20000, 'A'),   -- goupille
    ('25090101', 'C118000',     CAST('2025-09-01' AS DATETIME2(3)), 50,    'A'),   -- graisse
    ('25090102', 'E452000',     CAST('2025-09-01' AS DATETIME2(3)), 1000,  'A'),   -- notice
    ('25090103', 'E256000',     CAST('2025-09-01' AS DATETIME2(3)), 5000,  'A'),   -- séparation 204 x 103
    ('25090104', 'E257000',     CAST('2025-09-01' AS DATETIME2(3)), 2000,  'A'),   -- séparation 405 x 103
    ('25090105', 'E1BU000',     CAST('2025-09-01' AS DATETIME2(3)), 1000,  'A'),   -- carton
    ('25040099', '3834000-1-2', CAST('2025-04-09' AS DATETIME2(3)), 5000,  'R'),   -- exemple : réception refusée
    ('25070099', '4112000-1-1', CAST('2025-07-09' AS DATETIME2(3)), 5000,  'Q')    -- exemple : pas encore contrôlée
) v (Numero, Article, DateRec, Qte, Statut)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Reception r WHERE r.NumeroReception = v.Numero AND r.CodeArticle = v.Article);

COMMIT TRANSACTION;

SELECT m.CodeArticle, a.Designation, a.TypeArticle, m.QuantiteRequise
FROM dbo.MFGMAT_BesoinOF m JOIN dbo.Article a ON a.CodeArticle = m.CodeArticle
WHERE m.NumeroOF = '25091291' ORDER BY a.TypeArticle DESC, m.CodeArticle;
PRINT 'Exemple OF 25091291 (25AKA01-1-6, RBGFM) prêt.';
GO

SET NOEXEC OFF;
GO

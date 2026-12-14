-- =================================================================================
-- SopalTraceDB — Données de RÉFÉRENCE (à exécuter en production)
-- Rôles, types, opérations, machines et leur configuration, familles, natures, sections, périodicités, formulaires, ISO 2859.
-- =================================================================================
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;   -- requis pour écrire dans les tables à index filtrés
GO
USE SopalTraceDB;
GO

-- =================================================================================
-- SCRIPT MASTER V7.0.0 - JEU DE DONNÉES (SEED DATA) V3.0
-- 100% Adapté à la base sans table 'Composant' et avec 'SF' inclus.
-- =================================================================================


-- =================================================================================
-- 0. RÉFÉRENTIELS DE VALEURS
-- =================================================================================

INSERT INTO dbo.AppRole (Code, Label) VALUES
('ADMIN', 'Administrateur'),
('RESPONSABLE_DI', 'Responsable développement industriel'),
('RESPONSABLE_QUALITE', 'Responsable qualité'),
('SUPERVISEUR_QUALITE', 'Superviseur qualité'),
('OPERATEUR', 'Opérateur'),
('MAGASINIER', 'Magasinier'),
-- Services qui déposent les documents externes (chacun ses types de documents).
('SERVICE_ACHATS', 'Service achats'),
('SERVICE_COMMERCIAL', 'Service commercial'),
('SERVICE_QUALITE', 'Service qualité (réception)'),
('SERVICE_DI', 'Service développement industriel');

-- Droits par rôle : droits de départ, que l'administrateur modifie ensuite dans l'écran « Profils et droits ».
INSERT INTO dbo.Module (Code, Libelle) VALUES
('UTILISATEURS', N'Utilisateurs'),
('ROLES_DROITS', N'Profils et droits'),
('TABLEAU_BORD', N'Tableau de bord'),
('MODELES_FABRICATION', N'Modèles de fabrication'),
('PLANS_FABRICATION', N'Plans de fabrication par article'),
('DOCUMENTS', N'Documents génériques'),
('PLANS_CONTROLE', N'Plans d''assemblage, produit fini et contrôle poste'),
('VERIF_MACHINE', N'Vérification machine'),
('ECHANTILLONNAGE', N'Échantillonnage'),
('STRUCTURES', N'Structure des plans en cours de fabrication'),
('REFERENTIELS', N'Listes de référence'),
('FORMULAIRES', N'Formulaires'),
('MODELES_EXCEL', N'Modèles Excel'),
('EXECUTION', N'Exécution des OF'),
('MAGASIN', N'Magasin'),
('TRACABILITE', N'Traçabilité qualité'),
('DOCUMENTS_EXTERNES', N'Documents externes'),
('JOURNAUX', N'Journaux'),
('PERFORMANCE', N'Performance');

INSERT INTO dbo.Droit (ModuleId, Code, Libelle)
SELECT m.Id, d.Code, d.Libelle
FROM (VALUES
    ( 1, 'UTILISATEURS', 'UTILISATEURS.CONSULTER', N'Consulter'),
    ( 2, 'UTILISATEURS', 'UTILISATEURS.CREER', N'Créer : donner un accès, approuver ou refuser une demande'),
    ( 3, 'UTILISATEURS', 'UTILISATEURS.MODIFIER', N'Modifier : profil, déverrouillage, sessions'),
    ( 4, 'UTILISATEURS', 'UTILISATEURS.SUPPRIMER', N'Supprimer l''accès : désactiver ou réactiver un compte'),
    ( 5, 'ROLES_DROITS', 'ROLES_DROITS.CONSULTER', N'Consulter'),
    ( 6, 'ROLES_DROITS', 'ROLES_DROITS.CREER', N'Créer'),
    ( 7, 'ROLES_DROITS', 'ROLES_DROITS.MODIFIER', N'Modifier'),
    ( 8, 'ROLES_DROITS', 'ROLES_DROITS.SUPPRIMER', N'Supprimer'),
    ( 9, 'TABLEAU_BORD', 'TABLEAU_BORD.DOCUMENTS', N'Consulter le tableau de bord des documents'),
    (10, 'MODELES_FABRICATION', 'MODELES_FABRICATION.CONSULTER', N'Consulter'),
    (11, 'MODELES_FABRICATION', 'MODELES_FABRICATION.CREER', N'Créer'),
    (12, 'MODELES_FABRICATION', 'MODELES_FABRICATION.MODIFIER', N'Modifier'),
    (13, 'MODELES_FABRICATION', 'MODELES_FABRICATION.ARCHIVER', N'Archiver ou réactiver'),
    (14, 'PLANS_FABRICATION', 'PLANS_FABRICATION.CONSULTER', N'Consulter'),
    (15, 'PLANS_FABRICATION', 'PLANS_FABRICATION.CREER', N'Créer'),
    (16, 'PLANS_FABRICATION', 'PLANS_FABRICATION.MODIFIER', N'Modifier'),
    (17, 'PLANS_FABRICATION', 'PLANS_FABRICATION.ARCHIVER', N'Archiver ou réactiver'),
    (18, 'PLANS_FABRICATION', 'PLANS_FABRICATION.SUPPRIMER', N'Supprimer un brouillon'),
    (19, 'PLANS_FABRICATION', 'PLANS_FABRICATION.ALERTES', N'Résoudre une alerte de plan manquant'),
    (20, 'DOCUMENTS', 'DOCUMENTS.CONSULTER', N'Consulter (tous les types ci-dessous)'),
    (21, 'PLANS_CONTROLE', 'PLANS_CONTROLE.CREER', N'Créer'),
    (22, 'PLANS_CONTROLE', 'PLANS_CONTROLE.MODIFIER', N'Modifier'),
    (23, 'PLANS_CONTROLE', 'PLANS_CONTROLE.ARCHIVER', N'Archiver ou réactiver'),
    (24, 'PLANS_CONTROLE', 'PLANS_CONTROLE.SUPPRIMER', N'Supprimer un brouillon'),
    (25, 'VERIF_MACHINE', 'VERIF_MACHINE.CREER', N'Créer'),
    (26, 'VERIF_MACHINE', 'VERIF_MACHINE.MODIFIER', N'Modifier'),
    (27, 'VERIF_MACHINE', 'VERIF_MACHINE.ARCHIVER', N'Archiver ou réactiver'),
    (28, 'VERIF_MACHINE', 'VERIF_MACHINE.SUPPRIMER', N'Supprimer un brouillon'),
    (29, 'ECHANTILLONNAGE', 'ECHANTILLONNAGE.CREER', N'Créer'),
    (30, 'ECHANTILLONNAGE', 'ECHANTILLONNAGE.MODIFIER', N'Modifier'),
    (31, 'ECHANTILLONNAGE', 'ECHANTILLONNAGE.ARCHIVER', N'Archiver ou réactiver'),
    (32, 'ECHANTILLONNAGE', 'ECHANTILLONNAGE.SUPPRIMER', N'Supprimer un brouillon'),
    (33, 'STRUCTURES', 'STRUCTURES.CONSULTER', N'Consulter'),
    (34, 'STRUCTURES', 'STRUCTURES.MODIFIER', N'Modifier'),
    (35, 'REFERENTIELS', 'REFERENTIELS.CREER', N'Créer une périodicité ou une pièce de référence'),
    (36, 'FORMULAIRES', 'FORMULAIRES.CONSULTER', N'Consulter'),
    (37, 'FORMULAIRES', 'FORMULAIRES.CREER', N'Créer'),
    (38, 'FORMULAIRES', 'FORMULAIRES.MODIFIER', N'Modifier le code'),
    (39, 'FORMULAIRES', 'FORMULAIRES.DEMANDER_MODELE', N'Demander un modèle Excel'),
    (40, 'MODELES_EXCEL', 'MODELES_EXCEL.CONSULTER', N'Consulter'),
    (41, 'MODELES_EXCEL', 'MODELES_EXCEL.PUBLIER', N'Publier et rattacher un modèle'),
    (42, 'EXECUTION', 'EXECUTION.OPERER', N'Exécuter les OF et remplir les contrôles'),
    (43, 'EXECUTION', 'EXECUTION.FORCER', N'Terminer un poste ou un OF même si des contrôles manquent'),
    (44, 'MAGASIN', 'MAGASIN.PREPARATION', N'Préparer la matière première'),
    (45, 'MAGASIN', 'MAGASIN.EXPEDITION', N'Expédier les produits finis'),
    (46, 'TRACABILITE', 'TRACABILITE.OF', N'Consulter le dossier complet d''un OF'),
    (47, 'TRACABILITE', 'TRACABILITE.DOCUMENTS_REMPLIS', N'Consulter les documents remplis par les opérateurs'),
    (48, 'TRACABILITE', 'TRACABILITE.IMPRIMER', N'Voir, imprimer et télécharger les documents mis en forme'),
    (49, 'DOCUMENTS_EXTERNES', 'DOCUMENTS_EXTERNES.DEPOSER', N'Déposer et consulter les documents de son service'),
    (50, 'DOCUMENTS_EXTERNES', 'DOCUMENTS_EXTERNES.TOUS', N'Étendre à tous les services'),
    (51, 'DOCUMENTS_EXTERNES', 'DOCUMENTS_EXTERNES.RELANCER', N'Relancer un service pour un document manquant'),
    (52, 'JOURNAUX', 'JOURNAUX.CONSULTER', N'Consulter et exporter les modifications et les connexions'),
    (53, 'PERFORMANCE', 'PERFORMANCE.CONSULTER', N'Consulter les indicateurs de performance de l''application')
) AS d (Ordre, Module, Code, Libelle)
JOIN dbo.Module m ON m.Code = d.Module
ORDER BY d.Ordre;

INSERT INTO dbo.RoleDroit (RoleId, DroitId)
SELECT r.Id, d.Id
FROM (VALUES
    ('RESPONSABLE_DI', 'TABLEAU_BORD.DOCUMENTS'),
    ('RESPONSABLE_DI', 'MODELES_FABRICATION.CONSULTER'),
    ('RESPONSABLE_DI', 'MODELES_FABRICATION.CREER'),
    ('RESPONSABLE_DI', 'MODELES_FABRICATION.MODIFIER'),
    ('RESPONSABLE_DI', 'MODELES_FABRICATION.ARCHIVER'),
    ('RESPONSABLE_DI', 'PLANS_FABRICATION.CONSULTER'),
    ('RESPONSABLE_DI', 'PLANS_FABRICATION.CREER'),
    ('RESPONSABLE_DI', 'PLANS_FABRICATION.MODIFIER'),
    ('RESPONSABLE_DI', 'PLANS_FABRICATION.ARCHIVER'),
    ('RESPONSABLE_DI', 'PLANS_FABRICATION.SUPPRIMER'),
    ('RESPONSABLE_DI', 'PLANS_FABRICATION.ALERTES'),
    ('RESPONSABLE_DI', 'DOCUMENTS.CONSULTER'),
    ('RESPONSABLE_DI', 'REFERENTIELS.CREER'),
    ('RESPONSABLE_DI', 'TRACABILITE.IMPRIMER'),

    ('SUPERVISEUR_QUALITE', 'TABLEAU_BORD.DOCUMENTS'),
    ('SUPERVISEUR_QUALITE', 'MODELES_FABRICATION.ARCHIVER'),
    ('SUPERVISEUR_QUALITE', 'PLANS_FABRICATION.ARCHIVER'),
    ('SUPERVISEUR_QUALITE', 'PLANS_FABRICATION.SUPPRIMER'),
    ('SUPERVISEUR_QUALITE', 'DOCUMENTS.CONSULTER'),
    ('SUPERVISEUR_QUALITE', 'PLANS_CONTROLE.CREER'),
    ('SUPERVISEUR_QUALITE', 'PLANS_CONTROLE.MODIFIER'),
    ('SUPERVISEUR_QUALITE', 'PLANS_CONTROLE.ARCHIVER'),
    ('SUPERVISEUR_QUALITE', 'PLANS_CONTROLE.SUPPRIMER'),
    ('SUPERVISEUR_QUALITE', 'VERIF_MACHINE.CREER'),
    ('SUPERVISEUR_QUALITE', 'VERIF_MACHINE.MODIFIER'),
    ('SUPERVISEUR_QUALITE', 'VERIF_MACHINE.ARCHIVER'),
    ('SUPERVISEUR_QUALITE', 'VERIF_MACHINE.SUPPRIMER'),
    ('SUPERVISEUR_QUALITE', 'ECHANTILLONNAGE.CREER'),
    ('SUPERVISEUR_QUALITE', 'ECHANTILLONNAGE.MODIFIER'),
    ('SUPERVISEUR_QUALITE', 'ECHANTILLONNAGE.ARCHIVER'),
    ('SUPERVISEUR_QUALITE', 'ECHANTILLONNAGE.SUPPRIMER'),
    ('SUPERVISEUR_QUALITE', 'STRUCTURES.CONSULTER'),
    ('SUPERVISEUR_QUALITE', 'STRUCTURES.MODIFIER'),
    ('SUPERVISEUR_QUALITE', 'REFERENTIELS.CREER'),
    ('SUPERVISEUR_QUALITE', 'FORMULAIRES.CONSULTER'),
    ('SUPERVISEUR_QUALITE', 'FORMULAIRES.CREER'),
    ('SUPERVISEUR_QUALITE', 'FORMULAIRES.MODIFIER'),
    ('SUPERVISEUR_QUALITE', 'FORMULAIRES.DEMANDER_MODELE'),
    ('SUPERVISEUR_QUALITE', 'TRACABILITE.DOCUMENTS_REMPLIS'),
    ('SUPERVISEUR_QUALITE', 'TRACABILITE.IMPRIMER'),

    ('RESPONSABLE_QUALITE', 'DOCUMENTS.CONSULTER'),
    ('RESPONSABLE_QUALITE', 'REFERENTIELS.CREER'),
    ('RESPONSABLE_QUALITE', 'TRACABILITE.OF'),
    ('RESPONSABLE_QUALITE', 'TRACABILITE.DOCUMENTS_REMPLIS'),
    ('RESPONSABLE_QUALITE', 'TRACABILITE.IMPRIMER'),
    ('RESPONSABLE_QUALITE', 'DOCUMENTS_EXTERNES.TOUS'),
    ('RESPONSABLE_QUALITE', 'DOCUMENTS_EXTERNES.RELANCER'),

    ('OPERATEUR', 'EXECUTION.OPERER'),

    ('MAGASINIER', 'MAGASIN.PREPARATION'),
    ('MAGASINIER', 'MAGASIN.EXPEDITION'),

    ('SERVICE_ACHATS', 'DOCUMENTS_EXTERNES.DEPOSER'),

    ('SERVICE_COMMERCIAL', 'DOCUMENTS_EXTERNES.DEPOSER'),

    ('SERVICE_QUALITE', 'DOCUMENTS_EXTERNES.DEPOSER'),

    ('SERVICE_DI', 'DOCUMENTS_EXTERNES.DEPOSER')
) AS a (RoleCode, DroitCode)
JOIN dbo.AppRole r ON r.Code = a.RoleCode
JOIN dbo.Droit d ON d.Code = a.DroitCode;

-- L'administrateur a tous les droits.
INSERT INTO dbo.RoleDroit (RoleId, DroitId)
SELECT r.Id, d.Id FROM dbo.AppRole r CROSS JOIN dbo.Droit d WHERE r.Code = 'ADMIN';

-- Documents externes : service qui les dépose et numéros qui forment leur nom normalisé.
INSERT INTO dbo.ExternalDocumentType (Code, Label, DisplayOrder, UploadRole, SharedFolder,
    RequiresControlReportNumber, RequiresArticleCode, RequiresDeliveryNoteNumber, RequiresManufacturingOrderNumber,
    RequiresSupplierOrderNumber, RequiresSalesOrderNumber, RequiresCustomerOrderReference) VALUES
('CONTROL_REPORT', N'Rapport de contrôle', 1, 'SERVICE_QUALITE', N'Rapports_Controle', 1, 0, 0, 0, 1, 0, 0),
('CONFORMITY_CERTIFICATE', N'Certificat de conformité', 2, 'SERVICE_QUALITE', N'Certificats_Conformite', 0, 1, 0, 0, 1, 0, 0),
('SUPPLIER_ORDER', N'Bon de commande fournisseur', 3, 'SERVICE_ACHATS', N'BC_Frs', 0, 0, 0, 0, 1, 0, 0),
('DELIVERY_NOTE', N'Bon de livraison', 4, 'SERVICE_COMMERCIAL', N'BL', 0, 0, 1, 0, 0, 1, 1),
('CUSTOMER_ORDER', N'Bon de commande client', 5, 'SERVICE_COMMERCIAL', N'BC_Client', 0, 0, 0, 0, 0, 0, 1),
('FINISHED_PRODUCT_CONTROL_REPORT', N'Rapport de contrôle rapide du produit fini', 6, 'SERVICE_QUALITE', N'Rapports_Produit_Fini', 0, 0, 0, 1, 0, 0, 0),
-- Dessin d'ensemble technique de l'article, livré par le service développement industriel.
('FINISHED_PRODUCT_DEFINITION_PLAN', N'Plan de définition du produit fini', 7, 'SERVICE_DI', N'Plans_Definition_Produit_Fini', 0, 1, 0, 0, 0, 0, 0);

INSERT INTO dbo.Team (Code, Label) VALUES
('E1', 'Équipe 1'),
('E2', 'Équipe 2'),
('E3', 'Équipe 3');

INSERT INTO dbo.ColumnValueType (Code, Label) VALUES
('TEXT', 'Texte'), ('NUMBER', 'Nombre'), ('DATE', 'Date'), ('BOOLEAN', 'Oui / Non'), ('LIST', 'Liste de valeurs');

INSERT INTO dbo.InspectionLevel (Code, Label, DisplayOrder) VALUES
('S-1', 'Spécial S-1', 1), ('S-2', 'Spécial S-2', 2), ('S-3', 'Spécial S-3', 3), ('S-4', 'Spécial S-4', 4),
('I', 'Général I', 5), ('II', 'Général II', 6), ('III', 'Général III', 7);

INSERT INTO dbo.ReferencePieceRole (Code, Label) VALUES
('PRC', 'Pièce de référence conforme'),
('PRNC', 'Pièce de référence non conforme'),
('FEC', 'Fuite étalon conforme'),
('FENC', 'Fuite étalon non conforme');

-- =================================================================================
-- 1. RÉFÉRENTIELS DE BASE
-- =================================================================================

INSERT INTO dbo.Operation (Code, Libelle, AvecMachine, AvecCotesTronconnage) VALUES
('ASS', 'Assemblage', 0, 0),
('TRONC', 'Tronçonnage', 1, 1),
('ESTOMP', 'Estompage', 1, 0),
('USINAG', 'Usinage', 1, 0);

INSERT INTO dbo.TypeRobinet (Code, Libelle) VALUES
('MAN', 'Manuelle'),
('AUTO', 'Automatique'),
('SOUP', 'Automatique avec soupape');

-- 2. FAMILLES D'ARTICLES
INSERT INTO dbo.FamilleProduitFini (Code, Designation, TypeRobinetCode) VALUES
('RBGFA-BAC-01', 'Robinet bouteille de gaz à fermeture automatique type boite à clapet à filetage droit', 'AUTO'),
('RBGFA-BAC-02', 'Robinet bouteille de gaz à fermeture automatique type boite à clapet à filetage conique', 'AUTO'),
('RBGFA', 'Robinet bouteille de gaz à fermeture automatique', 'AUTO'),
('RBGFM', 'Robinet bouteille de gaz à fermeture manuelle', 'MAN'),
('RBGFA_SOUPAPE', 'Robinet bouteille de gaz à fermeture automatique avec soupape', 'SOUP');

-- Familles dont les plans d'assemblage sont propres à chaque poste.
UPDATE dbo.FamilleProduitFini SET PlanParPoste = 1 WHERE Code = 'RBGFA_SOUPAPE';

-- Natures d'articles (l'origine fabriqué / acheté est portée par chaque article : Article.Origin)
INSERT INTO dbo.NatureArticle (Code, Libelle) VALUES
('PF', 'Produit Fini'),
('CORPS', 'Corps'),
('VOLANT', 'Volant'),
('PISTON', 'Piston'),
('ECROU', 'Écrou'),
('GOUPILLE', 'Goupille'),
('JOINT', 'Joint (Torique, Auto-serrure, etc.)'),
('LIM_DEBIT', 'Limiteur de débit'),
('GRAISSE', 'Graisse industrielle'),
('CARTON', 'Carton d''emballage'),
('NOTICE', 'Notice / Séparation'),
('MATIERE', 'Matière Première');

-- 3. LIAISON GAMMES
INSERT INTO dbo.NatureArticle_Operation (NatureArticleCode, OperationCode, OrdreGamme) VALUES
('CORPS', 'USINAG', 3),
('CORPS', 'TRONC', 1),
('CORPS', 'ESTOMP', 2),
('VOLANT', 'TRONC', 1),
('VOLANT', 'ESTOMP', 2),
('VOLANT', 'USINAG', 3),
('PF', 'ASS', 1),
('PISTON', 'ASS', 1);

-- 4. POSTES DE TRAVAIL
INSERT INTO dbo.PosteTravail (CodePoste, Libelle) VALUES
('PAS71', 'Poste 71'),
('PAS72', 'Poste 72'),
('PAS78', 'Poste 78');

-- 5. MACHINES
INSERT INTO dbo.Machine (CodeMachine, Libelle, OperationCode) VALUES
('MAS19', 'Machine 19', 'ASS'),
('MAS20', 'Machine 20', 'ASS'),
('MAS22', 'Machine 22', 'ASS'),
('MAS26', 'Machine 26', 'ASS'),
('BEE22', 'Banc 22', 'ASS'),
('BEE46', 'Banc 46', 'ASS'),
('BEE47', 'Banc 47', 'ASS'),
('SER05', 'Marquage 05', 'ASS');

-- 6. LIAISON : POSTES <-> MACHINES
INSERT INTO dbo.PosteTravail_Machine (CodePoste, CodeMachine) VALUES
('PAS72', 'MAS26'),
('PAS72', 'BEE46'),
('PAS71', 'MAS22'),
('PAS71', 'MAS19'),
('PAS71', 'BEE47'),
('PAS71', 'SER05');

-- 7. DICTIONNAIRE DES RISQUES
INSERT INTO dbo.RisqueDefaut (CodeDefaut, LibelleDefaut) VALUES
('R_30B_F', 'ESSAI DE 30 BAR (ROBINET FERME)'),
('R_01B_F', 'ESSAI DE 0,1 BAR (ROBINET FERME)'),
('R_30B_O', 'ESSAI DE 30 BAR (ROBINET OUVERT)'),
('R_01B_O', 'ESSAI DE 0,1 BAR (ROBINET OUVERT)'),
('R_GOUP', 'ABSENCE / MAUVAIS MONTAGE DE LA GOUPILLE'),
('R_PTDUR', 'PRESENCE DU POINT DURE'),
('R_J_AUTO', 'ABSENCE DU JOINT AUTOSERREUR'),
('R_J_ANTI', 'ABSENCE/ MAUVAIS MONTAGE JOINT ANTI-FUITE');

-- 8. MATRICE 3D - FAMILLES & MOYENS
INSERT INTO dbo.Ref_FamilleCorps (Code, Designation) VALUES
('F_30_35', 'Famille Corps (30, 35)'),
('F_23', 'Famille Corps (23)'),
('FAM_40_43_44', 'Famille Corps (40, 43, 44)'),
('FAM_49', 'Famille Corps (49)'),
('C_25B0A01', 'Corps (25B0A01)'),
('C_25AXA01', 'Corps (25AXA01)'),
('C_25AWA01', 'Corps (25AWA01)'),
('C_25UA01', 'Corps (25UA01)'),
('C_25A8A01', 'Corps (25A8A01)'),
('C_2588A01', 'Corps (2588A01)'),
('C_2576A01', 'Corps (2576A01)'),
('C_2519A01', 'Corps (2519A01)');

INSERT INTO dbo.Ref_MoyenDetection (Code, Designation) VALUES
('PRC', 'PRC'),
('PRNC', 'PRNC'),
('PRC_FEC', 'PRC + FEC'),
('PRC_FENC', 'PRC + FENC'),
('PRC_LS', 'PRC LS'),
('PRC_LI', 'PRC LI');

-- 9. MOYENS DE CONTRÔLE
INSERT INTO dbo.MoyenControle (Code, Libelle) VALUES
('VISUEL', 'Visuel'),
('BANC_ESSAI', 'Banc d''essai'),
('PAC', 'P à C (Pied à coulisse)'),
('JAP', 'J à P (Jauge de profondeur)'),
('COMP', 'Comparateur'),
('CLD', 'Clé dynamométrique'),
('BAGUE_F', 'Bague filetée P-NP'),
('TAMPON_F', 'Tampon fileté P-NP'),
('DEFAUTHEQUE', 'Défauthèque');

-- 10. INSTRUMENTS DE CONTRÔLE
INSERT INTO dbo.Instrument (CodeInstrument, Designation) VALUES
('BAN59', 'BEE LAB : (BAN59)'),
('BEE32', 'BEE LAB : (BEE32)'),
('BAN47', 'BEE LAB : (BAN47)'),
('PAC', 'PAC (Pied à coulisse)'),
('JPC', 'JPC (Jauge de Profondeur)'),
('CAN', 'CAN (Comparateur / Alésomètre)'),
('CLD', 'CLD (Clé Dynamométrique)');

-- 11. TYPES DE SECTION
-- TypeNormalise = identifiant unique + source de vérité pour DetecterTypeSection() et visibleSections.
-- Périodicité facultative pour tous les types : elle se choisit sur la section du document (ex. nombre d'échantillons).
-- NQA : 0,65 pour les échantillonnages selon norme (valeur Sopal, fixe pour le moment).
-- Libelle = titre de la section dans les plans (NULL : type non proposé dans les plans) ;
-- LibelleProduitFini = son titre dans un plan de produit fini (NULL : type non proposé dans le produit fini).
INSERT INTO dbo.TypeSection (TypeNormalise, Libelle, LibelleProduitFini) VALUES
('REGLAGE',              'Caractéristiques à contrôler aux réglages', NULL),
('REGLAGE_PROD',         'Caractéristiques à contrôler au réglage et en cours de production', NULL),
('ECHANTILLONNAGE',      NULL, 'Contrôle Produit Fini par échantillonnage'),
('ECHANTILLONNAGE_2859', 'Caractéristiques à contrôler par échantillonnage en cours de production (Selon FE0591 : Effectif de l’échantillon /poste (A/B) (p/h))',
                         'Contrôle Produit Fini par échantillonnage (selon ISO 2859-1 : Tableau 2-A, avec un NQA de 0,65)'),
('ECHANTILLONNAGE_3951', NULL, 'Contrôle Produit Fini par échantillonnage (selon ISO 3951-1 : Tableau 2, avec un NQA de 0,65)'),
('LOT_OF',               'Caractéristiques à contrôler au niveau du lot (OF) (la première et la dernière pièce et 0,01% du lot)', NULL),
('LOT_POSTE',            'Caractéristiques à contrôler au niveau du lot (OF) (la première et la dernière pièce pour chaque poste)', NULL),
('TOUS_PIECES',          'Caractéristiques à contrôler (100% des pièces/h)', NULL);

-- 12. NQA & PÉRIODICITÉS
INSERT INTO dbo.NQA (ValeurNQA) VALUES (0.01),(0.015),(0.025),(0.04),(0.065),(0.1),(0.15),(0.25),(0.4),(0.65),(1.0),(1.5),(2.5),(4.0),(6.5),(10.0);

INSERT INTO dbo.Periodicite (NbrPieces, Unite, NbrHeures) VALUES
(5, 'SERIE', NULL),
(4, 'HEURE', 1),
(1, 'HEURE', 1),
(1, 'HEURE', 4);

INSERT INTO dbo.PeriodiciteMachine (Code, Libelle, OrdreAffichage, ControlMoment) VALUES
('DEM', 'Au démarrage', 0, 'DEMARRAGE'),
('PAU', 'Après la pause', 0, 'APRES_PAUSE'),
('FIN', 'A la fin du poste', 0, 'FIN_POSTE');


-- 13. TYPES CARACTÉRISTIQUES ET CONTRÔLE
INSERT INTO dbo.TypeCaracteristique (Code, Libelle) VALUES
('VISUEL', 'Contrôle visuel'),
('DIM', 'Diamètre / Dimension'),
('ETANCH', 'Étanchéité'),
('Serrage', 'Couple de serrage');

INSERT INTO dbo.TypeControle (Code, Libelle) VALUES
('VISUEL', 'Visuel'),
('MESURE', 'Mesure'),
('MANUEL', 'Manuel'),
('ATTRIBUT', 'Attribut');

-- =================================================================================
-- 18. SEED DATA - UTILISATEURS (CACHE ERP SAGE X3 ET APPLICATION)
-- =================================================================================

-- Compte technique : auteur des données importées par script. Inactif : aucun accès possible.
INSERT INTO dbo.Employe (Matricule, Nom, Actif, RoleMetier, Email) VALUES
('SYSTEM', 'Compte technique (imports et traitements automatiques)', 0, 'SYSTEME', NULL);

-- =================================================================================
-- 19. LIAISON MACHINES <-> FAMILLES DE CORPS
-- =================================================================================

INSERT INTO dbo.Machine_FamilleCorps (MachineCode, RefFamilleCorpsId)
SELECT 'SER05', Id FROM dbo.Ref_FamilleCorps WHERE Code IN ('F_30_35', 'F_23', 'FAM_40_43_44', 'FAM_49');

INSERT INTO dbo.Machine_FamilleCorps (MachineCode, RefFamilleCorpsId)
SELECT 'MAS22', Id FROM dbo.Ref_FamilleCorps WHERE Code IN ('F_30_35', 'F_23', 'FAM_40_43_44', 'FAM_49');

INSERT INTO dbo.Machine_FamilleCorps (MachineCode, RefFamilleCorpsId)
SELECT 'BEE46', Id FROM dbo.Ref_FamilleCorps WHERE Code IN ('C_25A8A01', 'C_2588A01', 'C_2576A01', 'C_2519A01');

INSERT INTO dbo.Machine_FamilleCorps (MachineCode, RefFamilleCorpsId)
SELECT 'BEE47', Id FROM dbo.Ref_FamilleCorps WHERE Code IN ('F_30_35', 'F_23', 'FAM_40_43_44', 'FAM_49');

INSERT INTO dbo.Machine_FamilleCorps (MachineCode, RefFamilleCorpsId)
SELECT 'BEE22', Id FROM dbo.Ref_FamilleCorps WHERE Code IN ('C_25B0A01', 'C_25AXA01', 'C_25AWA01', 'C_25UA01');

INSERT INTO dbo.Machine_FamilleCorps (MachineCode, RefFamilleCorpsId)
SELECT 'MAS19', Id FROM dbo.Ref_FamilleCorps WHERE Code IN ('C_25B0A01', 'C_25AXA01', 'C_25AWA01', 'C_25UA01');

-- =================================================================================
-- 20. TEST DE VOTRE NOUVELLE LOGIQUE MAGASINIER / QUICK CONTROL
-- =================================================================================



-- =================================================================================
-- 21. OPÉRATIONS DE FABRICATION RÉELLES (Source : Fiche Suiveuse)
-- =================================================================================
-- La fiche suiveuse (image) montre pour VOLANT ROBINET DE GAZ PETROM :
--   Op  5 → Poste prévu : TRN26 (Tournage)
--   Op 10 → Poste prévu : PRS04 (Pressage)
--   Op 15 → Poste prévu : GRN08 (Grenaillage)
--   Op 20 → Poste prévu : TRF14 (Traitement de surface)
--   Op 25 → Poste prévu : LAV08 (Lavage)
-- Le "Poste réel" sera enregistré dans Exec_ControleOF.MachineCode lors du démarrage.


-- Mise à jour de la gamme VOLANT : remplacement par la gamme réelle
DELETE FROM dbo.NatureArticle_Operation WHERE NatureArticleCode = 'VOLANT';

INSERT INTO dbo.NatureArticle_Operation (NatureArticleCode, OperationCode, OrdreGamme) VALUES
('VOLANT', 'TRONC', 5),   -- Op  5 : Tronçonnage  (obligatoire)
('VOLANT', 'ESTOMP', 10),   -- Op 10 : Estampage    (obligatoire)
('VOLANT', 'USINAG', 15);   -- Op 15 : Usinage      (obligatoire)

-- Mise à jour de la gamme CORPS : opérations granulaires
DELETE FROM dbo.NatureArticle_Operation WHERE NatureArticleCode = 'CORPS';

INSERT INTO dbo.NatureArticle_Operation (NatureArticleCode, OperationCode, OrdreGamme) VALUES
('CORPS', 'TRONC', 5),
('CORPS', 'ESTOMP', 10),
('CORPS', 'USINAG', 15);

-- Machines = Postes de travail prévus (un poste par machine INDEPENDANTE)
-- Chaque machine est affectée à une opération → c'est le "Poste prévu" de la gamme
INSERT INTO dbo.Machine (CodeMachine, Libelle, OperationCode, Actif) VALUES
-- Tronçonnage
('TRN26', 'TRN26','TRONC', 1),
-- Estampage
('PRS04', 'PRS04','ESTOMP', 1),
-- Usinage
('TRF14', 'TRF14','USINAG', 1);

-- Présentation du formulaire de vérification de chaque machine (reprend les règles historiques du front).
UPDATE dbo.Machine SET VerifModele = 'BEE', VerifSansConformite = 1, VerifFuiteEtalon = 1 WHERE CodeMachine IN ('BEE22','BEE46','BEE47');

UPDATE dbo.Machine SET VerifFuiteEnPa = 1 WHERE CodeMachine = 'BEE47';

UPDATE dbo.Machine SET VerifModele = 'MAS' WHERE CodeMachine IN ('MAS19','MAS20','MAS22','MAS26');

UPDATE dbo.Machine SET VerifSansConformite = 1 WHERE CodeMachine IN ('MAS19','MAS20');

UPDATE dbo.Machine SET VerifMoyenControleNumerote = 1, VerifSansDeltaP = 1 WHERE CodeMachine = 'MAS19';

UPDATE dbo.Machine SET VerifFuiteEtalon = 1, VerifTablesEtalonSeparees = 1 WHERE CodeMachine = 'MAS22';

UPDATE dbo.Machine SET VerifSansPression = 1, VerifColonnesParTableau = 1 WHERE CodeMachine = 'MAS26';

UPDATE dbo.Machine SET VerifModele = 'SER', VerifSansConformite = 1, VerifSansPression = 1 WHERE CodeMachine = 'SER05';

INSERT INTO dbo.TypeDocument (Code, Libelle) VALUES
    ('MODELE_FAB',   'Modèle de fabrication'),
    ('PLAN_FAB',     'Plan de fabrication'),
    ('VERIF_MACHINE','Plan de vérification machine'),
    ('PLAN_ECHANTILLONNAGE','Plan d''échantillonnage'),
    ('CTRL_POSTE',   'Plan de contrôle de Poste'),
    ('RESULTAT_CF',  'Résultats Contrôle en cours de Fabrication'),
    ('PLAN_ASS',     'Plan Assemblage'),
    ('PLAN_PF',      'Plan Produit Fini');


-- Types d'exécution et type de document qualité appliqué (NULL = pas de document).
INSERT INTO dbo.ExecutionDocumentType (Code, Label, DocumentTypeCode) VALUES
('VERIF_MACHINE', 'Vérification machine', 'VERIF_MACHINE'),
('CLOTURE_VM_POSTE', 'Clôture des vérifications machine du poste', NULL),
('PLAN_ASS', 'Plan d''assemblage', 'PLAN_ASS'),
('RESULTAT_CONTROLE_POSTE', 'Résultat contrôle au poste', 'CTRL_POSTE'),
('CLOTURE_RC_POSTE', 'Clôture du résultat contrôle au poste', NULL),
('RESULTAT_CONTROLE_CF', 'Résultat contrôle en cours de fabrication (ENCF)', 'RESULTAT_CF'),
('ECHANTILLONNAGE', 'Fiche d''échantillonnage', 'PLAN_ECHANTILLONNAGE'),
('REGISTRE_TRACA', 'Registre de traçabilité', NULL);

-- Rôles des formulaires : type de document et critères de leur champ d'application.
-- Nature : DOCUMENT (contenu défini par le superviseur qualité) ou RESPONSE_SHEET (fiche de réponse remplie par les
-- opérateurs, aucun document à gérer).
INSERT INTO dbo.FormRole (Code, Label, DisplayOrder, Nature, ScopeByFamily, ScopeByWorkstation, ScopeByMachine, ScopeByNature, ScopeByValveType) VALUES
    ('EN_COURS_DE_ASSEMBLAGE', N'Plans d''assemblage', 10, 'DOCUMENT', 1, 1, 0, 1, 0),
    ('PRODUIT_FINI', N'Plans produit fini', 20, 'DOCUMENT', 1, 0, 0, 0, 0),
    ('RESULTAT_CONTROLE_POSTE', N'Contrôles au poste', 30, 'DOCUMENT', 1, 1, 0, 0, 0),
    ('RESULTAT_CONTROLE_ASSEMBLAGE', N'Résultats du contrôle en cours d''assemblage', 40, 'RESPONSE_SHEET', 1, 1, 0, 0, 1),
    ('VERIF_MACHINE', N'Vérifications machine', 50, 'DOCUMENT', 0, 0, 1, 0, 0),
    ('ECHANTILLONNAGE', N'Plan d''échantillonnage', 60, 'DOCUMENT', 0, 0, 0, 0, 0),
    ('RESULTAT_CONTROLE_CF', N'Résultats du contrôle en cours de fabrication', 70, 'RESPONSE_SHEET', 1, 1, 0, 0, 1),
    ('EN_COURS_DE_FABRICATION', N'Modèles de fabrication', 80, 'DOCUMENT', 0, 0, 0, 0, 0),
    ('REGISTRE_TRACABILITE', N'Registre de traçabilité', 90, 'RESPONSE_SHEET', 0, 0, 0, 0, 0);

-- Types de modèles de rapport : les champs qu'un fichier Excel peut utiliser pour les documents d'un rôle (FormRole).
-- L'administrateur envoie à chaque formulaire son modèle dédié (page « Modèles Excel ») ; les tests importent les
-- fichiers de tests/fixtures/modeles pour les formulaires de ReportTemplateInitialForm.
INSERT INTO dbo.ReportTemplate (Code, Name, DocumentTypeCode, FormRole) VALUES
    ('PLAN_ASS', N'Plan de contrôle d''assemblage (FE0594)', 'PLAN_ASS', 'EN_COURS_DE_ASSEMBLAGE'),
    -- Même structure que le plan d'assemblage (sections et caractéristiques), un modèle par formulaire de famille.
    ('PLAN_PF', N'Plan de contrôle du produit fini', 'PLAN_PF', 'PRODUIT_FINI');
INSERT INTO dbo.ReportTemplate (Code, Name, ExecutionDocumentTypeCode, FormRole) VALUES
    ('ECHANTILLONNAGE', N'Fiche d''échantillonnage (FE0591)', 'ECHANTILLONNAGE', 'ECHANTILLONNAGE'),
    ('RESULTAT_CONTROLE_POSTE', N'Résultat de contrôle au poste (FE0794)', 'RESULTAT_CONTROLE_POSTE', 'RESULTAT_CONTROLE_POSTE'),
    ('VERIF_MACHINE', N'Rapport de vérification banc d''essai BEE (FE0795)', 'VERIF_MACHINE', 'VERIF_MACHINE'),
    ('VERIF_MACHINE_MAS', N'Rapport de vérification machine d''assemblage MAS19 (FE0820)', 'VERIF_MACHINE', 'VERIF_MACHINE'),
    ('VERIF_MACHINE_MAS22', N'Rapport de vérification machine d''assemblage MAS22 (FE0529)', 'VERIF_MACHINE', 'VERIF_MACHINE'),
    ('VERIF_MACHINE_MAS26', N'Rapport de vérification machine d''assemblage MAS26 (FE0525)', 'VERIF_MACHINE', 'VERIF_MACHINE'),
    ('VERIF_MACHINE_SER05', N'Rapport de vérification machine de marquage SER05 (FE0798)', 'VERIF_MACHINE', 'VERIF_MACHINE'),
    ('PLAN_ASS_RESULTATS', N'Résultats du contrôle en cours d''assemblage — poste 71 (FE0816)', 'PLAN_ASS', 'RESULTAT_CONTROLE_ASSEMBLAGE'),
    ('PLAN_ASS_RESULTATS_PAS72', N'Résultats du contrôle en cours d''assemblage — postes 72 et 78 (FE0817)', 'PLAN_ASS', 'RESULTAT_CONTROLE_ASSEMBLAGE'),
    ('PLAN_ASS_RESULTATS_MANU', N'Résultats du contrôle en cours d''assemblage — robinets manuels (FE0593)', 'PLAN_ASS', 'RESULTAT_CONTROLE_ASSEMBLAGE'),
    ('REGISTRE_TRACA', N'Registre de traçabilité assemblage (FE0129)', 'REGISTRE_TRACA', 'REGISTRE_TRACABILITE');

-- =================================================================================
-- 23. SEED DATA - FORMULAIRES DE REFERENCE
-- =================================================================================
-- Champ d'application (famille et son type de robinet, poste, machine, nature PISTON) : seuls les critères qui existent sont renseignés. Les
-- codes sont des libellés que le superviseur qualité remplace par les codes Sopal ; l'application ne les fabrique pas.
-- Formulaire commun pour Semi-Finis (Corps, Volant, Piston)
INSERT INTO dbo.Ref_Formulaire (Id, CodeReference, Designation, Version, Statut, CreeLe, Role, FamilleProduitFiniCode, PosteCode, MachineCode, NatureArticleCode, TypeRobinetCode)
SELECT v.Id, v.CodeReference, v.Designation, v.Version, v.Statut, v.CreeLe, v.Role, v.FamilleProduitFiniCode, v.PosteCode, v.MachineCode, v.NatureArticleCode, f.TypeRobinetCode
FROM (VALUES
('D3C2A4F4-1B0A-4F9E-B4FF-67E97A135593', 'PRC', 'Formulaire PRC', 0, 'ACTIF', GETDATE(), 'EN_COURS_DE_FABRICATION', NULL, NULL, NULL, NULL),
('A1B2C3D4-1111-4444-5555-666677778888', 'FE-ASS-PISTON', 'Plan Ass Piston', 0, 'BROUILLON', GETDATE(), 'EN_COURS_DE_ASSEMBLAGE', NULL, NULL, NULL, 'PISTON'),
('B2C3D4E5-2222-4444-5555-666677778888', 'FE-ASS-MANU', 'Plan Ass PF Manu', 0, 'BROUILLON', GETDATE(), 'EN_COURS_DE_ASSEMBLAGE', 'RBGFM', NULL, NULL, NULL),
(NEWID(), 'FE-ASS-RBGFA-BAC-01', 'Plan ASS RBGFA-BAC-01', 0, 'BROUILLON', GETDATE(), 'EN_COURS_DE_ASSEMBLAGE', 'RBGFA-BAC-01', NULL, NULL, NULL),
(NEWID(), 'FE-ASS-RBGFA-BAC-02', 'Plan ASS RBGFA-BAC-02', 0, 'BROUILLON', GETDATE(), 'EN_COURS_DE_ASSEMBLAGE', 'RBGFA-BAC-02', NULL, NULL, NULL),
(NEWID(), 'FE-PF-RBGFA_SOUPAPE_PAS71', 'Plan PF RBGFA_SOUPAPE PAS71 ', 0, 'BROUILLON', GETDATE(), 'EN_COURS_DE_ASSEMBLAGE', 'RBGFA_SOUPAPE', 'PAS71', NULL, NULL),
(NEWID(), 'FE-PF-RBGFA_SOUPAPE_PAS72', 'Plan PF RBGFA_SOUPAPE PAS72 ', 0, 'BROUILLON', GETDATE(), 'EN_COURS_DE_ASSEMBLAGE', 'RBGFA_SOUPAPE', 'PAS72', NULL, NULL),
(NEWID(), 'FE-PF-RBGFA_SOUPAPE_PAS78', 'Plan PF RBGFA_SOUPAPE PAS78 ', 0, 'BROUILLON', GETDATE(), 'EN_COURS_DE_ASSEMBLAGE', 'RBGFA_SOUPAPE', 'PAS78', NULL, NULL),
(NEWID(), 'FE-PF-RBGFA_SOUPAPE', 'Plan PF RBGFA_SOUPAPE', 0, 'BROUILLON', GETDATE(), 'PRODUIT_FINI', 'RBGFA_SOUPAPE', NULL, NULL, NULL),
(NEWID(), 'FE-PF-RBGFA', 'Plan PF RBGFA', 0, 'BROUILLON', GETDATE(), 'PRODUIT_FINI', 'RBGFA', NULL, NULL, NULL),
(NEWID(), 'FE-PF-RBGFA-BAC-01', 'Plan PF RBGFA-BAC-01', 0, 'BROUILLON', GETDATE(), 'PRODUIT_FINI', 'RBGFA-BAC-01', NULL, NULL, NULL),
(NEWID(), 'FE-PF-RBGFA-BAC-02', 'Plan PF RBGFA-BAC-02', 0, 'BROUILLON', GETDATE(), 'PRODUIT_FINI', 'RBGFA-BAC-02', NULL, NULL, NULL),
(NEWID(), 'FE-PF-RBGFM', 'Plan PF RBGFM', 0, 'BROUILLON', GETDATE(), 'PRODUIT_FINI', 'RBGFM', NULL, NULL, NULL),
(NEWID(), 'FE-VM-MAS19', 'Formulaire Verif Machine MAS19', 0, 'BROUILLON', GETDATE(), 'VERIF_MACHINE', NULL, NULL, 'MAS19', NULL),
(NEWID(), 'FE-VM-MAS20', 'Formulaire Verif Machine MAS20', 0, 'BROUILLON', GETDATE(), 'VERIF_MACHINE', NULL, NULL, 'MAS20', NULL),
(NEWID(), 'FE-VM-MAS22', 'Formulaire Verif Machine MAS22', 0, 'BROUILLON', GETDATE(), 'VERIF_MACHINE', NULL, NULL, 'MAS22', NULL),
(NEWID(), 'FE-VM-MAS26', 'Formulaire Verif Machine MAS26', 0, 'BROUILLON', GETDATE(), 'VERIF_MACHINE', NULL, NULL, 'MAS26', NULL),
(NEWID(), 'FE-VM-BEE22', 'Formulaire Verif Machine BEE22', 0, 'BROUILLON', GETDATE(), 'VERIF_MACHINE', NULL, NULL, 'BEE22', NULL),
(NEWID(), 'FE-VM-BEE46', 'Formulaire Verif Machine BEE46', 0, 'BROUILLON', GETDATE(), 'VERIF_MACHINE', NULL, NULL, 'BEE46', NULL),
(NEWID(), 'FE-VM-BEE47', 'Formulaire Verif Machine BEE47', 0, 'BROUILLON', GETDATE(), 'VERIF_MACHINE', NULL, NULL, 'BEE47', NULL),
(NEWID(), 'FE-ECHAN-01', 'Formulaire Echantillonnage', 0, 'BROUILLON', GETDATE(), 'ECHANTILLONNAGE', NULL, NULL, NULL, NULL),
(NEWID(), 'FE-VM-SER05', 'Formulaire Verif Machine SER05', 0, 'BROUILLON', GETDATE(), 'VERIF_MACHINE', NULL, NULL, 'SER05', NULL),
(NEWID(), 'FE-RC-PAS71', 'Formulaire Résultat Contrôle PAS71', 0, 'BROUILLON', GETDATE(), 'RESULTAT_CONTROLE_POSTE', NULL, 'PAS71', NULL, NULL),
(NEWID(), 'FE-RC-PAS72', 'Formulaire Résultat Contrôle PAS72', 0, 'BROUILLON', GETDATE(), 'RESULTAT_CONTROLE_POSTE', NULL, 'PAS72', NULL, NULL),
(NEWID(), 'FE-RC-PAS78', 'Formulaire Résultat Contrôle PAS78', 0, 'BROUILLON', GETDATE(), 'RESULTAT_CONTROLE_POSTE', NULL, 'PAS78', NULL, NULL),
(NEWID(), 'FE-RC-PAS71_SOUPAPE', 'Formulaire Résultat Contrôle PAS71 Soupape', 0, 'BROUILLON', GETDATE(), 'RESULTAT_CONTROLE_POSTE', 'RBGFA_SOUPAPE', 'PAS71', NULL, NULL),
(NEWID(), 'FE-RC-PAS72_SOUPAPE', 'Formulaire Résultat Contrôle PAS72 Soupape', 0, 'BROUILLON', GETDATE(), 'RESULTAT_CONTROLE_POSTE', 'RBGFA_SOUPAPE', 'PAS72', NULL, NULL),
(NEWID(), 'FE-RC-PAS78_SOUPAPE', 'Formulaire Résultat Contrôle PAS78 Soupape', 0, 'BROUILLON', GETDATE(), 'RESULTAT_CONTROLE_POSTE', 'RBGFA_SOUPAPE', 'PAS78', NULL, NULL),
(NEWID(), 'FE-RC-PAS79', 'Formulaire Résultat Contrôle PAS79', 0, 'BROUILLON', GETDATE(), 'RESULTAT_CONTROLE_POSTE', NULL, NULL, NULL, NULL),
(NEWID(), 'FE-RC-ENCF', 'Résultats du contrôle en cours de fabrication (Usi/Esp/Trn)', 0, 'BROUILLON', GETDATE(), 'RESULTAT_CONTROLE_CF', NULL, NULL, NULL, NULL),
(NEWID(), 'FE0129', 'Registre de traçabilité assemblage', 0, 'BROUILLON', GETDATE(), 'REGISTRE_TRACABILITE', NULL, NULL, NULL, NULL)
) v (Id, CodeReference, Designation, Version, Statut, CreeLe, Role, FamilleProduitFiniCode, PosteCode, MachineCode, NatureArticleCode)
LEFT JOIN dbo.FamilleProduitFini f ON f.Code = v.FamilleProduitFiniCode;

-- Résultats du contrôle en cours d'assemblage : un formulaire par champ d'application (type de robinet, ou poste et
-- famille pour la soupape). La fiche de résultats d'un poste reçoit, à sa création, le formulaire le plus précis.
INSERT INTO dbo.Ref_Formulaire (Id, CodeReference, Designation, Version, Statut, CreeLe, Role, PosteCode, FamilleProduitFiniCode, TypeRobinetCode)
SELECT v.Id, v.CodeReference, v.Designation, v.Version, v.Statut, v.CreeLe, v.Role, v.PosteCode, v.FamilleProduitFiniCode, COALESCE(f.TypeRobinetCode, v.TypeRobinetCode)
FROM (VALUES
(NEWID(), 'FE-RC-ENCF-ASS-AUTO', 'Résultats du CF Assemblage robinets automatiques', 0, 'BROUILLON', GETDATE(), 'RESULTAT_CONTROLE_ASSEMBLAGE', NULL, NULL, 'AUTO'),
(NEWID(), 'FE-RC-ENCF-ASS-MANU', 'Résultats du CF Assemblage robinets manuels', 0, 'BROUILLON', GETDATE(), 'RESULTAT_CONTROLE_ASSEMBLAGE', NULL, NULL, 'MAN'),
(NEWID(), 'FE-RC-ENCF-ASS-PAS71_SOUPAPE', 'Résultats du CF Assemblage articles avec soupape PAS71', 0, 'BROUILLON', GETDATE(), 'RESULTAT_CONTROLE_ASSEMBLAGE', 'PAS71', 'RBGFA_SOUPAPE', NULL),
(NEWID(), 'FE-RC-ENCF-ASS-PAS72_SOUPAPE', 'Résultats du CF Assemblage articles avec soupape PAS72', 0, 'BROUILLON', GETDATE(), 'RESULTAT_CONTROLE_ASSEMBLAGE', 'PAS72', 'RBGFA_SOUPAPE', NULL),
(NEWID(), 'FE-RC-ENCF-ASS-PAS78_SOUPAPE', 'Résultats du CF Assemblage articles avec soupape PAS78', 0, 'BROUILLON', GETDATE(), 'RESULTAT_CONTROLE_ASSEMBLAGE', 'PAS78', 'RBGFA_SOUPAPE', NULL)
) v (Id, CodeReference, Designation, Version, Statut, CreeLe, Role, PosteCode, FamilleProduitFiniCode, TypeRobinetCode)
LEFT JOIN dbo.FamilleProduitFini f ON f.Code = v.FamilleProduitFiniCode;

-- Rattachements de départ des modèles livrés : chaque formulaire reçoit, à l'import du modèle, sa version livrée.
INSERT INTO dbo.ReportTemplateInitialForm (FormCodeReference, ReportTemplateCode) VALUES
    ('FE0129', 'REGISTRE_TRACA'),
    ('FE-ASS-MANU', 'PLAN_ASS'),
    ('FE-ASS-PISTON', 'PLAN_ASS'),
    ('FE-ASS-RBGFA-BAC-01', 'PLAN_ASS'),
    ('FE-ASS-RBGFA-BAC-02', 'PLAN_ASS'),
    ('FE-PF-RBGFA_SOUPAPE_PAS71', 'PLAN_ASS'),
    ('FE-PF-RBGFA_SOUPAPE_PAS72', 'PLAN_ASS'),
    ('FE-PF-RBGFA_SOUPAPE_PAS78', 'PLAN_ASS'),
    ('FE-RC-ENCF-ASS-AUTO', 'PLAN_ASS_RESULTATS'),
    ('FE-RC-ENCF-ASS-PAS71_SOUPAPE', 'PLAN_ASS_RESULTATS'),
    ('FE-RC-ENCF-ASS-MANU', 'PLAN_ASS_RESULTATS_MANU'),
    ('FE-RC-ENCF-ASS-PAS72_SOUPAPE', 'PLAN_ASS_RESULTATS_PAS72'),
    ('FE-RC-ENCF-ASS-PAS78_SOUPAPE', 'PLAN_ASS_RESULTATS_PAS72'),
    ('FE-VM-BEE22', 'VERIF_MACHINE'),
    ('FE-VM-BEE46', 'VERIF_MACHINE'),
    ('FE-VM-BEE47', 'VERIF_MACHINE'),
    ('FE-VM-MAS19', 'VERIF_MACHINE_MAS'),
    ('FE-VM-MAS22', 'VERIF_MACHINE_MAS22'),
    ('FE-VM-MAS26', 'VERIF_MACHINE_MAS26'),
    ('FE-VM-SER05', 'VERIF_MACHINE_SER05'),
    ('FE-RC-PAS71', 'RESULTAT_CONTROLE_POSTE'),
    ('FE-RC-PAS71_SOUPAPE', 'RESULTAT_CONTROLE_POSTE'),
    ('FE-RC-PAS72', 'RESULTAT_CONTROLE_POSTE'),
    ('FE-RC-PAS72_SOUPAPE', 'RESULTAT_CONTROLE_POSTE'),
    ('FE-RC-PAS78', 'RESULTAT_CONTROLE_POSTE'),
    ('FE-RC-PAS78_SOUPAPE', 'RESULTAT_CONTROLE_POSTE'),
    ('FE-RC-PAS79', 'RESULTAT_CONTROLE_POSTE'),
    ('FE-ECHAN-01', 'ECHANTILLONNAGE');

-- Équipes et horaires des formulaires de contrôle au poste (modifiables dans le document par le superviseur).
INSERT INTO dbo.Ref_Formulaire_Equipe (FormulaireId, TeamCode, NomEquipe, HeureDebut, HeureFin, OrdreAffiche)
SELECT f.Id, e.TeamCode, e.NomEquipe, e.HeureDebut, e.HeureFin, e.OrdreAffiche
FROM dbo.Ref_Formulaire f
CROSS JOIN (VALUES ('E1', 'Équipe 1', 6, 14, 1), ('E2', 'Équipe 2', 14, 22, 2), ('E3', 'Équipe 3', 22, 6, 3))
    e (TeamCode, NomEquipe, HeureDebut, HeureFin, OrdreAffiche)
WHERE f.Role = 'RESULTAT_CONTROLE_POSTE'
  AND NOT EXISTS (SELECT 1 FROM dbo.Ref_Formulaire_Equipe x WHERE x.FormulaireId = f.Id);

PRINT '=================================================================';
PRINT '  LA BASE SOPALTRACE V7.1 (MODULE EXÉCUTION OPÉRATEUR) EST OK !  ';
PRINT '=================================================================';

-- 14. SEED ISO 2859 DATA
DELETE FROM dbo.Ref_ISO2859_LettresCode;

DELETE FROM dbo.Ref_ISO2859_Echantillonnage;

INSERT INTO dbo.Ref_ISO2859_LettresCode (QteMin, QteMax, NiveauControle, CodeLettre) VALUES
(2, 8, 'S-1', 'B'),
(2, 8, 'S-2', 'B'),
(2, 8, 'S-3', 'B'),
(2, 8, 'S-4', 'B'),
(2, 8, 'I', 'B'),
(2, 8, 'II', 'B'),
(2, 8, 'III', 'B'),
(9, 15, 'S-1', 'B'),
(9, 15, 'S-2', 'B'),
(9, 15, 'S-3', 'B'),
(9, 15, 'S-4', 'B'),
(9, 15, 'I', 'B'),
(9, 15, 'II', 'B'),
(9, 15, 'III', 'C'),
(16, 25, 'S-1', 'B'),
(16, 25, 'S-2', 'B'),
(16, 25, 'S-3', 'B'),
(16, 25, 'S-4', 'B'),
(16, 25, 'I', 'B'),
(16, 25, 'II', 'C'),
(16, 25, 'III', 'D'),
(26, 50, 'S-1', 'B'),
(26, 50, 'S-2', 'B'),
(26, 50, 'S-3', 'B'),
(26, 50, 'S-4', 'C'),
(26, 50, 'I', 'C'),
(26, 50, 'II', 'D'),
(26, 50, 'III', 'E'),
(51, 90, 'S-1', 'B'),
(51, 90, 'S-2', 'B'),
(51, 90, 'S-3', 'C'),
(51, 90, 'S-4', 'C'),
(51, 90, 'I', 'C'),
(51, 90, 'II', 'E'),
(51, 90, 'III', 'F'),
(91, 150, 'S-1', 'B'),
(91, 150, 'S-2', 'B'),
(91, 150, 'S-3', 'C'),
(91, 150, 'S-4', 'D'),
(91, 150, 'I', 'D'),
(91, 150, 'II', 'F'),
(91, 150, 'III', 'G'),
(151, 280, 'S-1', 'B'),
(151, 280, 'S-2', 'C'),
(151, 280, 'S-3', 'D'),
(151, 280, 'S-4', 'E'),
(151, 280, 'I', 'E'),
(151, 280, 'II', 'G'),
(151, 280, 'III', 'H'),
(281, 500, 'S-1', 'B'),
(281, 500, 'S-2', 'C'),
(281, 500, 'S-3', 'D'),
(281, 500, 'S-4', 'E'),
(281, 500, 'I', 'F'),
(281, 500, 'II', 'H'),
(281, 500, 'III', 'J'),
(501, 1200, 'S-1', 'C'),
(501, 1200, 'S-2', 'C'),
(501, 1200, 'S-3', 'E'),
(501, 1200, 'S-4', 'F'),
(501, 1200, 'I', 'G'),
(501, 1200, 'II', 'J'),
(501, 1200, 'III', 'K'),
(1201, 3200, 'S-1', 'C'),
(1201, 3200, 'S-2', 'D'),
(1201, 3200, 'S-3', 'E'),
(1201, 3200, 'S-4', 'G'),
(1201, 3200, 'I', 'H'),
(1201, 3200, 'II', 'K'),
(1201, 3200, 'III', 'L'),
(3201, 10000, 'S-1', 'C'),
(3201, 10000, 'S-2', 'D'),
(3201, 10000, 'S-3', 'F'),
(3201, 10000, 'S-4', 'G'),
(3201, 10000, 'I', 'J'),
(3201, 10000, 'II', 'L'),
(3201, 10000, 'III', 'M'),
(10001, 35000, 'S-1', 'C'),
(10001, 35000, 'S-2', 'D'),
(10001, 35000, 'S-3', 'F'),
(10001, 35000, 'S-4', 'H'),
(10001, 35000, 'I', 'K'),
(10001, 35000, 'II', 'M'),
(10001, 35000, 'III', 'N'),
(35001, 150000, 'S-1', 'D'),
(35001, 150000, 'S-2', 'E'),
(35001, 150000, 'S-3', 'G'),
(35001, 150000, 'S-4', 'J'),
(35001, 150000, 'I', 'L'),
(35001, 150000, 'II', 'N'),
(35001, 150000, 'III', 'P'),
(150001, 500000, 'S-1', 'D'),
(150001, 500000, 'S-2', 'E'),
(150001, 500000, 'S-3', 'G'),
(150001, 500000, 'S-4', 'J'),
(150001, 500000, 'I', 'M'),
(150001, 500000, 'II', 'P'),
(150001, 500000, 'III', 'Q'),
(500001, 500000000, 'S-1', 'D'),
(500001, 500000000, 'S-2', 'E'),
(500001, 500000000, 'S-3', 'H'),
(500001, 500000000, 'S-4', 'K'),
(500001, 500000000, 'I', 'N'),
(500001, 500000000, 'II', 'Q'),
(500001, 500000000, 'III', 'R');

-- Ref_ISO2859_Echantillonnage : Table 2-A ISO 2859-1 — une ligne par lettre de code
INSERT INTO dbo.Ref_ISO2859_Echantillonnage (CodeLettre, Quantite) VALUES
('A', 2),
('B', 3),
('C', 5),
('D', 8),
('E', 13),
('F', 20),
('G', 32),
('H', 50),
('J', 80),
('K', 125),
('L', 200),
('M', 315),
('N', 500),
('P', 800),
('Q', 1250),
('R', 2000);
GO

-- Journal d'audit (Sopal.Audit) : à exécuter une fois dans la base de l'application. SQL Server.
CREATE TABLE dbo.AuditLog (
    Id          BIGINT IDENTITY(1,1) PRIMARY KEY,
    OperationId UNIQUEIDENTIFIER NULL,
    Operation   VARCHAR(150)  NULL,
    TableName   VARCHAR(128)  NOT NULL,
    EntityId    VARCHAR(100)  NOT NULL,
    EntityLabel NVARCHAR(300) NULL,
    RootTable   VARCHAR(128)  NULL,
    RootId      VARCHAR(100)  NULL,
    RootLabel   NVARCHAR(300) NULL,
    Action      VARCHAR(10)   NOT NULL CONSTRAINT CK_AuditLog_Action CHECK (Action IN ('INSERT', 'UPDATE', 'DELETE', 'REFUS', 'EXPORT')),
    Changes     NVARCHAR(MAX) NOT NULL CONSTRAINT CK_AuditLog_Changes CHECK (ISJSON(Changes) = 1),
    UserId      VARCHAR(100)  NULL,
    IpAddress   VARCHAR(45)   NULL,
    OccurredAt  DATETIME2(3)  NOT NULL DEFAULT SYSDATETIME()
);
GO
CREATE INDEX IX_AuditLog_Entity ON dbo.AuditLog (TableName, EntityId, OccurredAt);
CREATE INDEX IX_AuditLog_Operation ON dbo.AuditLog (OperationId, Id);
CREATE INDEX IX_AuditLog_Root ON dbo.AuditLog (RootTable, RootId, Id);
CREATE INDEX IX_AuditLog_User ON dbo.AuditLog (UserId, Id);
CREATE INDEX IX_AuditLog_Date ON dbo.AuditLog (OccurredAt);
GO
-- Le journal d'audit est en ajout seul.
CREATE TRIGGER TR_AuditLog_AppendOnly ON dbo.AuditLog
INSTEAD OF UPDATE, DELETE
AS
BEGIN
    THROW 50002, 'Le journal d''audit ne peut être ni modifié ni supprimé.', 1;
END;
GO

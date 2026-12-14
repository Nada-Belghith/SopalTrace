-- Mesures de performance (Sopal.Performance) : à exécuter une fois dans la base de l'application. SQL Server. Rejouable.
IF OBJECT_ID('dbo.PerfRequete') IS NULL
BEGIN
    CREATE TABLE dbo.PerfRequete (
        Id            BIGINT IDENTITY(1,1) PRIMARY KEY,
        Minute        DATETIME2(0) NOT NULL,
        Methode       VARCHAR(10)  NOT NULL,
        Route         VARCHAR(300) NOT NULL,
        Nombre        INT    NOT NULL,
        Erreurs5xx    INT    NOT NULL,
        Erreurs4xx    INT    NOT NULL,
        DureeTotaleMs BIGINT NOT NULL,
        DureeMaxMs    INT    NOT NULL,
        H00 INT NOT NULL, H01 INT NOT NULL, H02 INT NOT NULL, H03 INT NOT NULL, H04 INT NOT NULL, H05 INT NOT NULL,
        H06 INT NOT NULL, H07 INT NOT NULL, H08 INT NOT NULL, H09 INT NOT NULL, H10 INT NOT NULL
    );
    CREATE INDEX IX_PerfRequete_Minute ON dbo.PerfRequete (Minute);
END;
IF OBJECT_ID('dbo.PerfSysteme') IS NULL
BEGIN
    CREATE TABLE dbo.PerfSysteme (
        Id              BIGINT IDENTITY(1,1) PRIMARY KEY,
        Minute          DATETIME2(0) NOT NULL,
        Serveur         VARCHAR(100) NOT NULL,
        CpuPourcent     FLOAT NOT NULL,
        MemoireMo       INT   NOT NULL,
        TasGcMo         INT   NOT NULL,
        Threads         INT   NOT NULL,
        FileAttente     INT   NOT NULL,
        RequetesEnCours INT   NOT NULL
    );
    CREATE INDEX IX_PerfSysteme_Minute ON dbo.PerfSysteme (Minute);
END;
GO

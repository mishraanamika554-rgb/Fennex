USE FennexDb;
GO
IF OBJECT_ID('dbo.CustomerRigInformation_Log', 'U') IS NOT NULL
    DROP TABLE dbo.CustomerRigInformation_Log;
GO

CREATE TABLE dbo.CustomerRigInformation_Log
(
    Id                    INT            NOT NULL,   -- identity aur primary key nahi (sir ke design jaisa)
    SharePointItemId      INT            NULL,
    CompanyName           NVARCHAR(255)  NOT NULL,
    Address               NVARCHAR(1000) NULL,
    NumberOfRigs          INT            NULL,
    NumberOfJackUps       INT            NULL,
    NumberOfModus         INT            NULL,
    SiteUrl               NVARCHAR(2048) NULL,
    CreatedIst            DATETIME2(3)   NULL,
    CreatedByName         NVARCHAR(255)  NULL,
    CreatedByEmail        NVARCHAR(320)  NULL,
    SharePointModifiedIst DATETIME2(3)   NULL,
    ModifiedByName        NVARCHAR(255)  NULL,
    ModifiedByEmail       NVARCHAR(320)  NULL,
    Flag                  CHAR(1)        NOT NULL,   -- U = update hone se pehle ka version, D = deleted
    ChangedByName         NVARCHAR(255)  NULL,       -- kisne badla (delete par NULL)
    ChangedByEmail        NVARCHAR(320)  NULL,
    LoggedAtIst           DATETIME2(3)   NOT NULL
        CONSTRAINT DF_CustomerRigInformation_Log_LoggedAt DEFAULT (DATEADD(MINUTE, 330, SYSUTCDATETIME()))
);
GO
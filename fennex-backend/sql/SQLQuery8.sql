USE FennexDb;
GO



IF EXISTS (SELECT 1 FROM sys.default_constraints WHERE name = 'DF_CustomerRigInformation_LastSynced')
    ALTER TABLE dbo.CustomerRigInformation DROP CONSTRAINT DF_CustomerRigInformation_LastSynced;
GO

ALTER TABLE dbo.CustomerRigInformation
    ADD CONSTRAINT DF_CustomerRigInformation_LastSynced
    DEFAULT (DATEADD(MINUTE, 330, SYSUTCDATETIME())) FOR LastSyncedIst;
GO
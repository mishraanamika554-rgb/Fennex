USE FennexDb;
GO

-- 1. Identity cache band: ab restart par ID mein gap nahi padega
ALTER DATABASE SCOPED CONFIGURATION SET IDENTITY_CACHE = OFF;
GO

-- 2. Ek baar renumber: 1, 2, 3 ... (purane order mein)
SET XACT_ABORT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    SELECT Id AS OldId,
           CAST(ROW_NUMBER() OVER (ORDER BY Id) AS INT) AS NewId
    INTO #IdMap
    FROM dbo.CustomerRigInformation;

    SELECT m.NewId,
           t.SharePointItemId, t.CompanyName, t.Address,
           t.NumberOfRigs, t.NumberOfJackUps, t.NumberOfModus, t.SiteUrl,
           t.CreatedIst, t.CreatedByName, t.CreatedByEmail,
           t.SharePointModifiedIst, t.ModifiedByName, t.ModifiedByEmail,
           t.LastSyncedIst, t.Flag, t.SyncCount
    INTO #Rows
    FROM dbo.CustomerRigInformation AS t
    JOIN #IdMap AS m ON m.OldId = t.Id;

    -- log mein wo rows jinki main row ab nahi hai: negative Id (taaki nayi Ids se na takraye)
    UPDATE l
       SET l.Id = -l.Id
    FROM dbo.CustomerRigInformation_Log AS l
    WHERE l.Id > 0
      AND NOT EXISTS (SELECT 1 FROM #IdMap AS m WHERE m.OldId = l.Id);

    -- baaki log rows ko nayi Id
    UPDATE l
       SET l.Id = m.NewId
    FROM dbo.CustomerRigInformation_Log AS l
    JOIN #IdMap AS m ON m.OldId = l.Id;

    DELETE FROM dbo.CustomerRigInformation;

    SET IDENTITY_INSERT dbo.CustomerRigInformation ON;

    INSERT INTO dbo.CustomerRigInformation
        (Id, SharePointItemId, CompanyName, Address, NumberOfRigs, NumberOfJackUps, NumberOfModus, SiteUrl,
         CreatedIst, CreatedByName, CreatedByEmail, SharePointModifiedIst, ModifiedByName, ModifiedByEmail,
         LastSyncedIst, Flag, SyncCount)
    SELECT NewId, SharePointItemId, CompanyName, Address, NumberOfRigs, NumberOfJackUps, NumberOfModus, SiteUrl,
           CreatedIst, CreatedByName, CreatedByEmail, SharePointModifiedIst, ModifiedByName, ModifiedByEmail,
           LastSyncedIst, Flag, SyncCount
    FROM #Rows
    ORDER BY NewId;

    SET IDENTITY_INSERT dbo.CustomerRigInformation OFF;

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH
GO

-- 3. Agla ID = sabse bada ID + 1
DECLARE @max INT = (SELECT ISNULL(MAX(Id), 0) FROM dbo.CustomerRigInformation);
DBCC CHECKIDENT ('dbo.CustomerRigInformation', RESEED, @max);
GO

SELECT Id, SharePointItemId, CompanyName, Flag FROM dbo.CustomerRigInformation ORDER BY Id;
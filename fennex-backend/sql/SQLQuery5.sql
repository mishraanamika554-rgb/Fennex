USE FennexDb;
GO

CREATE OR ALTER VIEW dbo.vw_CustomerRigReport
AS
SELECT
    Id,
    SharePointItemId,
    CompanyName,
    Address,
    ISNULL(NumberOfRigs, 0)     AS NumberOfRigs,
    ISNULL(NumberOfJackUps, 0)  AS NumberOfJackUps,
    ISNULL(NumberOfModus, 0)    AS NumberOfModus,
    SiteUrl,
    ModifiedByName,
    ModifiedByEmail,
    SharePointModifiedIst,
    LastSyncedIst
FROM dbo.CustomerRigInformation
WHERE Flag <> 'D';
GO

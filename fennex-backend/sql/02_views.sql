/* View consumed by Power BI (keeps the report decoupled from table changes) */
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
    SharePointModifiedUtc,
    LastSyncedUtc
FROM dbo.CustomerRigInformation;
GO

/* ============================================================
   Fennex - Azure SQL schema
   Mirrors SharePoint list: Fennex_Customer_Rig_Information
   ============================================================ */

IF OBJECT_ID('dbo.CustomerRigInformation', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.CustomerRigInformation
    (
        Id                    INT IDENTITY(1,1) NOT NULL
                              CONSTRAINT PK_CustomerRigInformation PRIMARY KEY,
        SharePointItemId      INT            NULL,      -- SP list item ID (NULL = row created via the API only)
        CompanyName           NVARCHAR(255)  NOT NULL,  -- SP: Title
        Address               NVARCHAR(1000) NULL,      -- SP: Address
        NumberOfRigs          INT            NULL,      -- SP: NumberOfRigs
        NumberOfJackUps       INT            NULL,      -- SP: NumberOfJackUps
        NumberOfModus         INT            NULL,      -- SP: NumberOfModus
        SiteUrl               NVARCHAR(2048) NULL,      -- SP: SiteUrl (hyperlink -> Url part)
        SharePointModifiedUtc DATETIME2(3)   NULL,
        LastSyncedUtc         DATETIME2(3)   NOT NULL
                              CONSTRAINT DF_CustomerRigInformation_LastSynced DEFAULT SYSUTCDATETIME()
    );

    -- One SQL row per SharePoint item (API-only rows have NULL and are exempt)
    CREATE UNIQUE INDEX UX_CustomerRigInformation_SPItemId
        ON dbo.CustomerRigInformation (SharePointItemId)
        WHERE SharePointItemId IS NOT NULL;

    CREATE INDEX IX_CustomerRigInformation_CompanyName
        ON dbo.CustomerRigInformation (CompanyName);
END
GO

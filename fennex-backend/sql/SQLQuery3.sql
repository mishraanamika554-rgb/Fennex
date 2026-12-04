USE FennexDb;
GO

/* ---------- 1. Main table: purani UTC values IST mein, column ke naam badlo ---------- */
IF COL_LENGTH('dbo.CustomerRigInformation', 'LastSyncedUtc') IS NOT NULL
BEGIN
    EXEC('UPDATE dbo.CustomerRigInformation
             SET LastSyncedUtc         = DATEADD(MINUTE, 330, LastSyncedUtc),
                 SharePointModifiedUtc = DATEADD(MINUTE, 330, SharePointModifiedUtc),
                 CreatedUtc            = DATEADD(MINUTE, 330, CreatedUtc)');

    EXEC sp_rename 'dbo.CustomerRigInformation.LastSyncedUtc',         'LastSyncedIst',         'COLUMN';
    EXEC sp_rename 'dbo.CustomerRigInformation.SharePointModifiedUtc', 'SharePointModifiedIst', 'COLUMN';
    EXEC sp_rename 'dbo.CustomerRigInformation.CreatedUtc',            'CreatedIst',            'COLUMN';
END
GO
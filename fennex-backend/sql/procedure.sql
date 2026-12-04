USE FennexDb;
GO

CREATE OR ALTER PROCEDURE dbo.usp_CustomerRigInformation_Manage
    @Action           VARCHAR(10),               -- 'SAVE' ya 'DELETE'
    @Id               INT            = NULL,     -- row Id (RigApi PUT / DELETE)
    @SharePointItemId INT            = NULL,     -- HotSync: SharePoint item ID
    @CompanyName      NVARCHAR(255)  = NULL,
    @Address          NVARCHAR(1000) = NULL,
    @NumberOfRigs     INT            = NULL,
    @NumberOfJackUps  INT            = NULL,
    @NumberOfModus    INT            = NULL,
    @SiteUrl          NVARCHAR(2048) = NULL,
    @CreatedIst       DATETIME2(3)   = NULL,
    @CreatedByName    NVARCHAR(255)  = NULL,
    @CreatedByEmail   NVARCHAR(320)  = NULL,
    @ModifiedIst      DATETIME2(3)   = NULL,
    @ModifiedByName   NVARCHAR(255)  = NULL,
    @ModifiedByEmail  NVARCHAR(320)  = NULL,
    @SyncCount        BIGINT         = NULL,
    @ChangedByName    NVARCHAR(255)  = NULL,     -- log: kisne badla
    @ChangedByEmail   NVARCHAR(320)  = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @Action IS NULL OR @Action NOT IN ('SAVE', 'DELETE')
        THROW 50001, 'Invalid @Action. Use SAVE or DELETE.', 1;

    IF @Action = 'SAVE' AND (@CompanyName IS NULL OR LTRIM(RTRIM(@CompanyName)) = N'')
        THROW 50002, 'CompanyName is required.', 1;

    DECLARE @now     DATETIME2(3) = DATEADD(MINUTE, 330, SYSUTCDATETIME());   -- IST
    DECLARE @ByApi   BIT          = CASE WHEN @Id IS NOT NULL THEN 1 ELSE 0 END;
    DECLARE @OwnTran BIT          = CASE WHEN @@TRANCOUNT = 0 THEN 1 ELSE 0 END;
    DECLARE @OutId   INT          = NULL;
    DECLARE @Outcome VARCHAR(10)  = 'NOTFOUND';
    DECLARE @OldFlag CHAR(1)      = NULL;
    DECLARE @Changed BIT          = 0;

    BEGIN TRY
        IF @OwnTran = 1
        BEGIN
            BEGIN TRANSACTION;
        END

        -- HotSync: SharePoint item ID se row dhundo
        IF @Id IS NULL AND @SharePointItemId IS NOT NULL
        BEGIN
            SELECT @Id = Id FROM dbo.CustomerRigInformation WHERE SharePointItemId = @SharePointItemId;
        END

        IF @Action = 'DELETE'
        BEGIN
            -- soft delete: purana version log mein (purane flag ke saath), phir main mein Flag = D
            IF @Id IS NOT NULL
            BEGIN
                INSERT INTO dbo.CustomerRigInformation_Log
                    (Id, SharePointItemId, CompanyName, Address, NumberOfRigs, NumberOfJackUps, NumberOfModus, SiteUrl,
                     CreatedIst, CreatedByName, CreatedByEmail, SharePointModifiedIst, ModifiedByName, ModifiedByEmail,
                     Flag, ChangedByName, ChangedByEmail, LoggedAtIst)
                SELECT t.Id, t.SharePointItemId, t.CompanyName, t.Address, t.NumberOfRigs, t.NumberOfJackUps, t.NumberOfModus, t.SiteUrl,
                       t.CreatedIst, t.CreatedByName, t.CreatedByEmail, t.SharePointModifiedIst, t.ModifiedByName, t.ModifiedByEmail,
                       t.Flag, @ChangedByName, @ChangedByEmail, @now
                FROM dbo.CustomerRigInformation AS t
                WHERE t.Id = @Id AND t.Flag <> 'D';

                IF @@ROWCOUNT > 0
                BEGIN
                    UPDATE dbo.CustomerRigInformation
                       SET Flag = 'D', LastSyncedIst = @now
                     WHERE Id = @Id;

                    SET @OutId   = @Id;
                    SET @Outcome = 'DELETED';
                END
            END
        END
        ELSE
        BEGIN
            IF @Id IS NULL
            BEGIN
                -- naya row -> Flag C, log mein kuch nahi
                INSERT INTO dbo.CustomerRigInformation
                    (SharePointItemId, CompanyName, Address, NumberOfRigs, NumberOfJackUps, NumberOfModus, SiteUrl,
                     CreatedIst, CreatedByName, CreatedByEmail, SharePointModifiedIst, ModifiedByName, ModifiedByEmail,
                     Flag, SyncCount, LastSyncedIst)
                VALUES
                    (@SharePointItemId, @CompanyName, @Address, @NumberOfRigs, @NumberOfJackUps, @NumberOfModus, @SiteUrl,
                     COALESCE(@CreatedIst, @now), @CreatedByName, @CreatedByEmail, @ModifiedIst, @ModifiedByName, @ModifiedByEmail,
                     'C', @SyncCount, @now);

                SET @OutId   = SCOPE_IDENTITY();
                SET @Outcome = 'INSERTED';
            END
            ELSE
            BEGIN
                SELECT @OldFlag = Flag FROM dbo.CustomerRigInformation WHERE Id = @Id;

                IF @OldFlag IS NULL OR (@ByApi = 1 AND @OldFlag = 'D')
                BEGIN
                    SET @Outcome = 'NOTFOUND';
                END
                ELSE
                BEGIN
                    SET @OutId = @Id;

                    -- kya data sach mein badla hai? (binary compare, taaki Noble -> NOBLE bhi pakda jaye)
                    IF @OldFlag = 'D'
                    BEGIN
                        SET @Changed = 1;     -- SharePoint mein item wapas aaya
                    END
                    ELSE IF EXISTS
                    (
                        SELECT x.CompanyName COLLATE Latin1_General_BIN2,
                               x.Address     COLLATE Latin1_General_BIN2,
                               x.NumberOfRigs, x.NumberOfJackUps, x.NumberOfModus,
                               x.SiteUrl     COLLATE Latin1_General_BIN2,
                               x.SharePointModifiedIst
                        FROM dbo.CustomerRigInformation AS x
                        WHERE x.Id = @Id
                        EXCEPT
                        SELECT @CompanyName COLLATE Latin1_General_BIN2,
                               @Address     COLLATE Latin1_General_BIN2,
                               @NumberOfRigs, @NumberOfJackUps, @NumberOfModus,
                               @SiteUrl     COLLATE Latin1_General_BIN2,
                               COALESCE(@ModifiedIst, (SELECT y.SharePointModifiedIst FROM dbo.CustomerRigInformation AS y WHERE y.Id = @Id))
                    )
                    BEGIN
                        SET @Changed = 1;
                    END

                    IF @Changed = 1
                    BEGIN
                        -- purana version log mein, purane flag (C ya U) ke saath. D kabhi log mein nahi.
                        IF @OldFlag <> 'D'
                        BEGIN
                            INSERT INTO dbo.CustomerRigInformation_Log
                                (Id, SharePointItemId, CompanyName, Address, NumberOfRigs, NumberOfJackUps, NumberOfModus, SiteUrl,
                                 CreatedIst, CreatedByName, CreatedByEmail, SharePointModifiedIst, ModifiedByName, ModifiedByEmail,
                                 Flag, ChangedByName, ChangedByEmail, LoggedAtIst)
                            SELECT t.Id, t.SharePointItemId, t.CompanyName, t.Address, t.NumberOfRigs, t.NumberOfJackUps, t.NumberOfModus, t.SiteUrl,
                                   t.CreatedIst, t.CreatedByName, t.CreatedByEmail, t.SharePointModifiedIst, t.ModifiedByName, t.ModifiedByEmail,
                                   t.Flag, @ChangedByName, @ChangedByEmail, @now
                            FROM dbo.CustomerRigInformation AS t
                            WHERE t.Id = @Id;
                        END

                        UPDATE dbo.CustomerRigInformation
                           SET CompanyName           = @CompanyName,
                               Address               = @Address,
                               NumberOfRigs          = @NumberOfRigs,
                               NumberOfJackUps       = @NumberOfJackUps,
                               NumberOfModus         = @NumberOfModus,
                               SiteUrl               = @SiteUrl,
                               CreatedIst            = COALESCE(@CreatedIst, CreatedIst),
                               CreatedByName         = COALESCE(@CreatedByName, CreatedByName),
                               CreatedByEmail        = COALESCE(@CreatedByEmail, CreatedByEmail),
                               SharePointModifiedIst = COALESCE(@ModifiedIst, SharePointModifiedIst),
                               ModifiedByName        = COALESCE(@ModifiedByName, ModifiedByName),
                               ModifiedByEmail       = COALESCE(@ModifiedByEmail, ModifiedByEmail),
                               SyncCount             = COALESCE(@SyncCount, SyncCount),
                               Flag                  = 'U',
                               LastSyncedIst         = @now
                         WHERE Id = @Id;

                        SET @Outcome = 'UPDATED';
                    END
                    ELSE
                    BEGIN
                        -- data nahi badla: log nahi, flag nahi. Sirf "sync mein dikha" mark.
                        UPDATE dbo.CustomerRigInformation
                           SET CreatedIst      = COALESCE(@CreatedIst, CreatedIst),
                               CreatedByName   = COALESCE(@CreatedByName, CreatedByName),
                               CreatedByEmail  = COALESCE(@CreatedByEmail, CreatedByEmail),
                               ModifiedByName  = COALESCE(@ModifiedByName, ModifiedByName),
                               ModifiedByEmail = COALESCE(@ModifiedByEmail, ModifiedByEmail),
                               SyncCount       = COALESCE(@SyncCount, SyncCount),
                               LastSyncedIst   = CASE WHEN @SyncCount IS NULL THEN LastSyncedIst ELSE @now END
                         WHERE Id = @Id;

                        SET @Outcome = 'UNCHANGED';
                    END
                END
            END
        END

        IF @OwnTran = 1
        BEGIN
            COMMIT TRANSACTION;
        END
    END TRY
    BEGIN CATCH
        IF @OwnTran = 1 AND @@TRANCOUNT > 0
        BEGIN
            ROLLBACK TRANSACTION;
        END;

        THROW;
    END CATCH

    SELECT @OutId AS Id, @Outcome AS Outcome;
END
GO
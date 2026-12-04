using System.Data;
using HotSync.Models;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace HotSync.Services;

/// <summary>
/// SharePoint -> SQL sync. Har item stored procedure dbo.usp_CustomerRigInformation_Manage ko jata hai.
/// Insert / update / log (C, U) / soft delete (D) ka saara logic procedure ke andar hai.
/// Saare time IST (UTC + 5:30).
/// </summary>
public sealed class SqlSyncService
{
    private const string ProcedureName = "dbo.usp_CustomerRigInformation_Manage";

    private readonly string _connectionString;
    private readonly ILogger<SqlSyncService> _log;

    public SqlSyncService(IConfiguration config, ILogger<SqlSyncService> log)
    {
        _connectionString = config.GetConnectionString("SqlDb")
            ?? throw new InvalidOperationException("ConnectionStrings:SqlDb is not configured.");
        _log = log;
    }

    public async Task<SyncResult> SyncAsync(IReadOnlyList<RigItem> items, CancellationToken ct)
    {
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync(ct);

        // Safety net: SharePoint se 0 items aaye to sab ko 'D' mark mat karo.
        if (items.Count == 0)
        {
            await using var countCmd = new SqlCommand(
                "SELECT COUNT(*) FROM dbo.CustomerRigInformation WHERE SharePointItemId IS NOT NULL AND Flag <> 'D'", conn);
            var existing = (int)(await countCmd.ExecuteScalarAsync(ct))!;
            if (existing > 0)
            {
                _log.LogWarning("SharePoint returned 0 items but SQL holds {Existing} active rows. Skipping sync.", existing);
                return new SyncResult(0, 0, 0, 0);
            }
        }

        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(ct);

        // 1. sync counter +1
        long sync;
        await using (var counterCmd = new SqlCommand(@"
            IF NOT EXISTS (SELECT 1 FROM dbo.SyncCounter) INSERT INTO dbo.SyncCounter ([Counter]) VALUES (0);
            UPDATE dbo.SyncCounter SET [Counter] = [Counter] + 1;
            SELECT [Counter] FROM dbo.SyncCounter;", conn, tx))
        {
            sync = Convert.ToInt64(await counterCmd.ExecuteScalarAsync(ct));
        }

        int inserted = 0, updated = 0, deleted = 0;

        // 2. har SharePoint item procedure ko bhejo (insert ya update, log procedure karti hai)
        foreach (var item in items)
        {
            var outcome = await CallProcedureAsync(conn, tx, "SAVE", null, item, sync, ct);
            if (outcome == "INSERTED") inserted++;
            else if (outcome == "UPDATED") updated++;
        }

        // 3. jo rows is sync mein nahi aayi = SharePoint se delete hui
        var missingIds = new List<int>();
        await using (var findCmd = new SqlCommand(@"
            SELECT Id FROM dbo.CustomerRigInformation
            WHERE SharePointItemId IS NOT NULL
              AND Flag <> 'D'
              AND (SyncCount IS NULL OR SyncCount < @sync);", conn, tx))
        {
            findCmd.Parameters.Add("@sync", SqlDbType.BigInt).Value = sync;

            await using var reader = await findCmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                missingIds.Add(reader.GetInt32(0));
            }
        }

        foreach (var id in missingIds)
        {
            var outcome = await CallProcedureAsync(conn, tx, "DELETE", id, null, sync, ct);
            if (outcome == "DELETED") deleted++;
        }

        await tx.CommitAsync(ct);
        return new SyncResult(inserted, updated, deleted, items.Count);
    }

    private static async Task<string> CallProcedureAsync(
        SqlConnection conn, SqlTransaction tx, string action, int? id, RigItem? item, long sync, CancellationToken ct)
    {
        await using var cmd = new SqlCommand(ProcedureName, conn, tx)
        {
            CommandType = CommandType.StoredProcedure,
            CommandTimeout = 60
        };

        cmd.Parameters.Add("@Action", SqlDbType.VarChar, 10).Value = action;
        cmd.Parameters.Add("@Id", SqlDbType.Int).Value = (object?)id ?? DBNull.Value;
        cmd.Parameters.Add("@SyncCount", SqlDbType.BigInt).Value = sync;

        if (item is not null)
        {
            var companyName = string.IsNullOrWhiteSpace(item.CompanyName) ? "(untitled)" : item.CompanyName;

            cmd.Parameters.Add("@SharePointItemId", SqlDbType.Int).Value = item.SharePointItemId;
            cmd.Parameters.Add("@CompanyName", SqlDbType.NVarChar, 255).Value = TextOrNull(companyName, 255);
            cmd.Parameters.Add("@Address", SqlDbType.NVarChar, 1000).Value = TextOrNull(item.Address, 1000);
            cmd.Parameters.Add("@NumberOfRigs", SqlDbType.Int).Value = (object?)item.NumberOfRigs ?? DBNull.Value;
            cmd.Parameters.Add("@NumberOfJackUps", SqlDbType.Int).Value = (object?)item.NumberOfJackUps ?? DBNull.Value;
            cmd.Parameters.Add("@NumberOfModus", SqlDbType.Int).Value = (object?)item.NumberOfModus ?? DBNull.Value;
            cmd.Parameters.Add("@SiteUrl", SqlDbType.NVarChar, 2048).Value = TextOrNull(item.SiteUrl, 2048);
            cmd.Parameters.Add("@CreatedIst", SqlDbType.DateTime2).Value = ToIst(item.CreatedUtc);
            cmd.Parameters.Add("@CreatedByName", SqlDbType.NVarChar, 255).Value = TextOrNull(item.CreatedByName, 255);
            cmd.Parameters.Add("@CreatedByEmail", SqlDbType.NVarChar, 320).Value = TextOrNull(item.CreatedByEmail, 320);
            cmd.Parameters.Add("@ModifiedIst", SqlDbType.DateTime2).Value = ToIst(item.ModifiedUtc);
            cmd.Parameters.Add("@ModifiedByName", SqlDbType.NVarChar, 255).Value = TextOrNull(item.ModifiedByName, 255);
            cmd.Parameters.Add("@ModifiedByEmail", SqlDbType.NVarChar, 320).Value = TextOrNull(item.ModifiedByEmail, 320);

            // log mein "kisne badla" = SharePoint par is item ko last kisne modify kiya
            cmd.Parameters.Add("@ChangedByName", SqlDbType.NVarChar, 255).Value = TextOrNull(item.ModifiedByName, 255);
            cmd.Parameters.Add("@ChangedByEmail", SqlDbType.NVarChar, 320).Value = TextOrNull(item.ModifiedByEmail, 320);
        }

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? reader.GetString(1) : "NOTFOUND";
    }

    private static object TextOrNull(string? value, int max)
    {
        if (value is null)
        {
            return DBNull.Value;
        }

        return value.Length <= max ? value : value.Substring(0, max);
    }

    private static object ToIst(DateTime? utc)
    {
        if (!utc.HasValue)
        {
            return DBNull.Value;
        }

        return DateTime.SpecifyKind(utc.Value.AddMinutes(330), DateTimeKind.Unspecified);
    }
}
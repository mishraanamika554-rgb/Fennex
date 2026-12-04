using System.Data;
using Microsoft.Data.SqlClient;
using RigApi.Models;

namespace RigApi.Data;

public interface ICustomerRigRepository
{
    Task<IReadOnlyList<CustomerRig>> GetAllAsync(CancellationToken ct);
    Task<CustomerRig?> GetByIdAsync(int id, CancellationToken ct);
    Task<IReadOnlyList<CustomerRig>> GetByIdsAsync(IReadOnlyCollection<int> ids, CancellationToken ct);
    Task<int> CreateAsync(CustomerRigRequest request, CancellationToken ct);
    Task<bool> UpdateAsync(int id, CustomerRigRequest request, CancellationToken ct);
    Task<bool> DeleteAsync(int id, CancellationToken ct);
}


public sealed class CustomerRigRepository : ICustomerRigRepository
{
    private const string ProcedureName = "dbo.usp_CustomerRigInformation_Manage";

    private const string Columns =
        "Id, SharePointItemId, CompanyName, Address, NumberOfRigs, NumberOfJackUps, NumberOfModus, SiteUrl, " +
        "CreatedIst, CreatedByName, CreatedByEmail, SharePointModifiedIst, ModifiedByName, ModifiedByEmail, " +
        "LastSyncedIst, Flag";

    private readonly record struct ProcResult(int? Id, string Outcome);

    private readonly IDbConnectionFactory _factory;

    public CustomerRigRepository(IDbConnectionFactory factory) => _factory = factory;

    // ---------------- GET ----------------

    public async Task<IReadOnlyList<CustomerRig>> GetAllAsync(CancellationToken ct)
    {
        const string sql =
            "SELECT " + Columns + " FROM dbo.CustomerRigInformation WHERE Flag <> 'D' ORDER BY Id ASC;";

        await using var conn = await _factory.CreateOpenConnectionAsync(ct);
        await using var cmd = new SqlCommand(sql, conn);
        await using var reader = await cmd.ExecuteReaderAsync(ct);

        var items = new List<CustomerRig>();
        while (await reader.ReadAsync(ct))
        {
            items.Add(Map(reader));
        }

        return items;
    }

    public async Task<CustomerRig?> GetByIdAsync(int id, CancellationToken ct)
    {
        const string sql =
            "SELECT " + Columns + " FROM dbo.CustomerRigInformation WHERE Id = @Id AND Flag <> 'D';";

        await using var conn = await _factory.CreateOpenConnectionAsync(ct);
        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.Add("@Id", SqlDbType.Int).Value = id;

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? Map(reader) : null;
    }

    public async Task<IReadOnlyList<CustomerRig>> GetByIdsAsync(IReadOnlyCollection<int> ids, CancellationToken ct)
    {
        var idList = ids.ToList();
        if (idList.Count == 0)
        {
            return new List<CustomerRig>();
        }

        await using var conn = await _factory.CreateOpenConnectionAsync(ct);
        await using var cmd = new SqlCommand { Connection = conn };

        var names = new List<string>();
        for (var i = 0; i < idList.Count; i++)
        {
            var name = "@p" + i;
            names.Add(name);
            cmd.Parameters.Add(name, SqlDbType.Int).Value = idList[i];
        }

        cmd.CommandText =
            "SELECT " + Columns + " FROM dbo.CustomerRigInformation " +
            "WHERE Flag <> 'D' AND Id IN (" + string.Join(",", names) + ") " +
            "ORDER BY Id ASC;";

        await using var reader = await cmd.ExecuteReaderAsync(ct);

        var items = new List<CustomerRig>();
        while (await reader.ReadAsync(ct))
        {
            items.Add(Map(reader));
        }

        return items;
    }

    // ---------------- POST / PUT / DELETE (stored procedure) ----------------

    public async Task<int> CreateAsync(CustomerRigRequest request, CancellationToken ct)
    {
        var result = await CallProcedureAsync("SAVE", null, request, ct);

        if (result.Id is not int newId)
        {
            throw new InvalidOperationException("The stored procedure did not return the new customer id.");
        }

        return newId;
    }

    public async Task<bool> UpdateAsync(int id, CustomerRigRequest request, CancellationToken ct)
    {
        var result = await CallProcedureAsync("SAVE", id, request, ct);
        return result.Outcome != "NOTFOUND";
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken ct)
    {
        var result = await CallProcedureAsync("DELETE", id, null, ct);
        return result.Outcome == "DELETED";
    }

    private async Task<ProcResult> CallProcedureAsync(string action, int? id, CustomerRigRequest? request, CancellationToken ct)
    {
        await using var conn = await _factory.CreateOpenConnectionAsync(ct);
        await using var cmd = new SqlCommand(ProcedureName, conn)
        {
            CommandType = CommandType.StoredProcedure,
            CommandTimeout = 60
        };

        cmd.Parameters.Add("@Action", SqlDbType.VarChar, 10).Value = action;
        cmd.Parameters.Add("@Id", SqlDbType.Int).Value = (object?)id ?? DBNull.Value;
        cmd.Parameters.Add("@ChangedByName", SqlDbType.NVarChar, 255).Value = "RigApi";

        if (request is not null)
        {
            cmd.Parameters.Add("@CompanyName", SqlDbType.NVarChar, 255).Value = request.CompanyName.Trim();
            cmd.Parameters.Add("@Address", SqlDbType.NVarChar, 1000).Value = NullIfBlank(request.Address);
            cmd.Parameters.Add("@NumberOfRigs", SqlDbType.Int).Value = (object?)request.NumberOfRigs ?? DBNull.Value;
            cmd.Parameters.Add("@NumberOfJackUps", SqlDbType.Int).Value = (object?)request.NumberOfJackUps ?? DBNull.Value;
            cmd.Parameters.Add("@NumberOfModus", SqlDbType.Int).Value = (object?)request.NumberOfModus ?? DBNull.Value;
            cmd.Parameters.Add("@SiteUrl", SqlDbType.NVarChar, 2048).Value = NullIfBlank(request.SiteUrl);
        }

        await using var reader = await cmd.ExecuteReaderAsync(ct);

        if (await reader.ReadAsync(ct))
        {
            int? outId = reader.IsDBNull(0) ? null : reader.GetInt32(0);
            return new ProcResult(outId, reader.GetString(1));
        }

        return new ProcResult(null, "NOTFOUND");
    }

    // ---------------- helpers ----------------

    private static object NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? DBNull.Value : value.Trim();

    private static CustomerRig Map(SqlDataReader r) => new()
    {
        Id = r.GetInt32(r.GetOrdinal("Id")),
        SharePointItemId = GetNullableInt(r, "SharePointItemId"),
        CompanyName = r.GetString(r.GetOrdinal("CompanyName")),
        Address = GetNullableString(r, "Address"),
        NumberOfRigs = GetNullableInt(r, "NumberOfRigs"),
        NumberOfJackUps = GetNullableInt(r, "NumberOfJackUps"),
        NumberOfModus = GetNullableInt(r, "NumberOfModus"),
        SiteUrl = GetNullableString(r, "SiteUrl"),
        CreatedIst = GetNullableDate(r, "CreatedIst"),
        CreatedByName = GetNullableString(r, "CreatedByName"),
        CreatedByEmail = GetNullableString(r, "CreatedByEmail"),
        SharePointModifiedIst = GetNullableDate(r, "SharePointModifiedIst"),
        ModifiedByName = GetNullableString(r, "ModifiedByName"),
        ModifiedByEmail = GetNullableString(r, "ModifiedByEmail"),
        LastSyncedIst = r.GetDateTime(r.GetOrdinal("LastSyncedIst")),
        Flag = r.GetString(r.GetOrdinal("Flag")).Trim()
    };

    private static int? GetNullableInt(SqlDataReader r, string col)
    {
        var o = r.GetOrdinal(col);
        return r.IsDBNull(o) ? null : r.GetInt32(o);
    }

    private static string? GetNullableString(SqlDataReader r, string col)
    {
        var o = r.GetOrdinal(col);
        return r.IsDBNull(o) ? null : r.GetString(o);
    }

    private static DateTime? GetNullableDate(SqlDataReader r, string col)
    {
        var o = r.GetOrdinal(col);
        return r.IsDBNull(o) ? null : r.GetDateTime(o);
    }
}
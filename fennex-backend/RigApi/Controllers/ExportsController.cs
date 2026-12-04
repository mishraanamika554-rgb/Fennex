using Microsoft.AspNetCore.Mvc;
using RigApi.Data;
using RigApi.Models;
using RigApi.Services;

namespace RigApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ExportsController : ControllerBase
{
    private const string WordContentType =
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

    private const string ExcelContentType =
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private readonly ICustomerRigRepository _repo;

    public ExportsController(ICustomerRigRepository repo)
    {
        _repo = repo;
    }

    [HttpGet("word")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ExportWord([FromQuery] string? ids, [FromQuery] string? fields, CancellationToken ct)
    {
        var prepared = await PrepareAsync(ids, fields, ct);
        if (prepared.Error is not null)
        {
            return prepared.Error;
        }

        var bytes = WordExporter.Build(prepared.Rows, prepared.Fields);
        return File(bytes, WordContentType, MakeFileName("docx"));
    }

    
    [HttpGet("excel")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ExportExcel([FromQuery] string? ids, [FromQuery] string? fields, CancellationToken ct)
    {
        var prepared = await PrepareAsync(ids, fields, ct);
        if (prepared.Error is not null)
        {
            return prepared.Error;
        }

        var bytes = ExcelExporter.Build(prepared.Rows, prepared.Fields);
        return File(bytes, ExcelContentType, MakeFileName("xlsx"));
    }

    // ---------------- helpers ----------------

    private sealed class Prepared
    {
        public IActionResult? Error { get; init; }
        public IReadOnlyList<CustomerRig> Rows { get; init; } = new List<CustomerRig>();
        public IReadOnlyList<ExportField> Fields { get; init; } = new List<ExportField>();
    }

    private async Task<Prepared> PrepareAsync(string? ids, string? fields, CancellationToken ct)
    {
        if (!ExportFields.TryParseIds(ids, out var idList, out var idError))
        {
            return new Prepared { Error = BadRequestFor("ids", idError) };
        }

        if (!ExportFields.TryParseFields(fields, out var fieldList, out var fieldError))
        {
            return new Prepared { Error = BadRequestFor("fields", fieldError) };
        }

        
        IReadOnlyList<CustomerRig> rows = idList.Count == 0
            ? await _repo.GetAllAsync(ct)
            : await _repo.GetByIdsAsync(idList, ct);

        if (rows.Count == 0)
        {
            var notFound = Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: idList.Count == 0 ? "Nothing to export." : "No customers found.",
                detail: idList.Count == 0
                    ? "There are no active customers in the database."
                    : "None of the requested ids exist (or they were deleted).");

            return new Prepared { Error = notFound };
        }

        if (idList.Count > 0)
        {
            var missing = idList.Where(id => rows.All(r => r.Id != id)).ToList();
            if (missing.Count > 0)
            {
                Response.Headers["X-Export-Missing-Ids"] = string.Join(",", missing);
            }
        }

        return new Prepared { Rows = rows, Fields = fieldList };
    }

    private IActionResult BadRequestFor(string field, string message)
    {
        var details = new ValidationProblemDetails(new Dictionary<string, string[]>
        {
            [field] = new[] { message }
        })
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Invalid export request."
        };

        return BadRequest(details);
    }

    private static string MakeFileName(string extension)
    {
        var istNow = DateTime.UtcNow.AddMinutes(330);
        return $"CustomerRigs_{istNow:yyyyMMdd_HHmmss}.{extension}";
    }
}
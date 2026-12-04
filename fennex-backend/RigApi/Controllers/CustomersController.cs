using Microsoft.AspNetCore.Mvc;
using RigApi.Data;
using RigApi.Models;

namespace RigApi.Controllers;

[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class CustomersController : ControllerBase
{
    private readonly ICustomerRigRepository _repo;

    public CustomersController(ICustomerRigRepository repo)
    {
        _repo = repo;
    }

    /// <summary>1. GET: saare customers (deleted nahi).</summary>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<CustomerRig>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CustomerRig>>> GetAll(CancellationToken ct)
    {
        var items = await _repo.GetAllAsync(ct);
        return Ok(items);
    }

    /// <summary>2. GET: ek customer, id se.</summary>
    [HttpGet("{id:int}", Name = "GetCustomerById")]
    [ProducesResponseType(typeof(CustomerRig), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CustomerRig>> GetById(int id, CancellationToken ct)
    {
        if (id <= 0)
        {
            return InvalidId();
        }

        var item = await _repo.GetByIdAsync(id, ct);
        if (item is null)
        {
            return CustomerNotFound(id);
        }

        return Ok(item);
    }

    /// <summary>3. POST: naya customer.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(CustomerRig), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CustomerRig>> Create([FromBody] CustomerRigRequest request, CancellationToken ct)
    {
        var id = await _repo.CreateAsync(request, ct);
        var created = await _repo.GetByIdAsync(id, ct);
        return CreatedAtRoute("GetCustomerById", new { id }, created);
    }

    /// <summary>4. PUT: customer update, id se.</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(CustomerRig), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CustomerRig>> Update(int id, [FromBody] CustomerRigRequest request, CancellationToken ct)
    {
        if (id <= 0)
        {
            return InvalidId();
        }

        var found = await _repo.UpdateAsync(id, request, ct);
        if (!found)
        {
            return CustomerNotFound(id);
        }

        var updated = await _repo.GetByIdAsync(id, ct);
        return Ok(updated);
    }

    /// <summary>5. DELETE: customer delete (soft delete, Flag = D), id se.</summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        if (id <= 0)
        {
            return InvalidId();
        }

        var deleted = await _repo.DeleteAsync(id, ct);
        if (!deleted)
        {
            return CustomerNotFound(id);
        }

        return NoContent();
    }

    private ObjectResult InvalidId() =>
        Problem(
            statusCode: StatusCodes.Status400BadRequest,
            title: "Invalid id.",
            detail: "Customer id must be a positive whole number.");

    private ObjectResult CustomerNotFound(int id) =>
        Problem(
            statusCode: StatusCodes.Status404NotFound,
            title: "Customer not found.",
            detail: $"No active customer was found with id {id}.");
}
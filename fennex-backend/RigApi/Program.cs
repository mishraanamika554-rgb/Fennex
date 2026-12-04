using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Data.SqlClient;
using RigApi.Data;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
    {
        // Number column mein "2" (quotes wali string) ya "abc" accept nahi hoga.
        options.JsonSerializerOptions.NumberHandling = JsonNumberHandling.Strict;
    })
    .ConfigureApiBehaviorOptions(options =>
    {
        // Galat input par saaf, field-wise 400 error.
        options.InvalidModelStateResponseFactory = context =>
        {
            var errors = new Dictionary<string, string[]>();

            foreach (var entry in context.ModelState)
            {
                var entryErrors = entry.Value?.Errors;
                if (entryErrors == null || entryErrors.Count == 0)
                {
                    continue;
                }

                var field = ApiErrors.CleanField(entry.Key);
                var messages = entryErrors
                    .Select(e => ApiErrors.Friendly(entry.Key, e))
                    .Distinct()
                    .ToArray();

                errors[field] = errors.TryGetValue(field, out var existing)
                    ? existing.Concat(messages).Distinct().ToArray()
                    : messages;
            }

            var problem = new ValidationProblemDetails(errors)
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Invalid input. Please correct the fields listed below.",
                Instance = context.HttpContext.Request.Path.Value
            };

            return new BadRequestObjectResult(problem);
        };
    });

builder.Services.AddProblemDetails();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddSingleton<IDbConnectionFactory, SqlDbConnectionFactory>();
builder.Services.AddScoped<ICustomerRigRepository, CustomerRigRepository>();

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
{
    if (allowedOrigins.Length > 0)
    {
        p.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod();
    }
}));

var app = builder.Build();

// Unexpected errors (database band, timeout waghera) ke liye clean JSON response.
app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        var ex = context.Features.Get<IExceptionHandlerFeature>()?.Error;

        var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("RigApi.Errors");
        if (ex != null)
        {
            logger.LogError(ex, "Unhandled error on {Method} {Path}", context.Request.Method, context.Request.Path.Value);
        }

        var status = StatusCodes.Status500InternalServerError;
        var title = "Something went wrong on the server.";
        var detail = "Please try again. If it keeps happening, contact the administrator.";

        if (ex is SqlException sqlEx)
        {
            switch (sqlEx.Number)
            {
                case 2601:
                case 2627:
                    status = StatusCodes.Status409Conflict;
                    title = "Duplicate value.";
                    detail = "A record with the same unique value already exists.";
                    break;

                case 2628:
                case 8152:
                    status = StatusCodes.Status400BadRequest;
                    title = "Value too long.";
                    detail = "One of the text values is longer than the database column allows.";
                    break;

                case 50002:
                    status = StatusCodes.Status400BadRequest;
                    title = "Invalid input.";
                    detail = "companyName is required and cannot be blank.";
                    break;

                case -2:
                    status = StatusCodes.Status504GatewayTimeout;
                    title = "Database timeout.";
                    detail = "The database took too long to respond. Please try again.";
                    break;

                case 40:
                case 53:
                case 233:
                case 4060:
                case 10060:
                case 18456:
                    status = StatusCodes.Status503ServiceUnavailable;
                    title = "Database is not reachable.";
                    detail = "The API could not connect to the database. Check that the database is running and the connection string is correct.";
                    break;

                default:
                    title = "Database error.";
                    detail = "The database could not complete the request.";
                    break;
            }
        }

        context.Response.StatusCode = status;

        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = detail,
            Instance = context.Request.Path.Value
        };
        problem.Extensions["traceId"] = context.TraceIdentifier;

        
        if (app.Environment.IsDevelopment() && ex != null)
        {
            problem.Extensions["devMessage"] = ex.Message;
        }

        await context.Response.WriteAsJsonAsync(problem);
    });
});

app.UseSwagger();
app.UseSwaggerUI();

app.UseHttpsRedirection();
app.UseCors();
app.UseAuthorization();
app.MapControllers();

// Root address kholne par Swagger khule. Swagger ki list mein ye dikhta nahi.
app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();

app.Run();


internal static class ApiErrors
{
    public static string CleanField(string key)
    {
        if (string.IsNullOrWhiteSpace(key) || key == "$")
        {
            return "request";
        }

        var name = key.StartsWith("$.") ? key.Substring(2) : key;
        if (name.Length == 0)
        {
            return "request";
        }

        return char.ToLowerInvariant(name[0]) + name.Substring(1);
    }

    public static string Friendly(string key, ModelError error)
    {
        var field = CleanField(key);

        var text = !string.IsNullOrWhiteSpace(error.ErrorMessage)
            ? error.ErrorMessage
            : (error.Exception?.InnerException?.Message ?? error.Exception?.Message ?? "");

        if (field == "request")
        {
            return "Request body is missing or is not valid JSON. Send a JSON object, for example: { \"companyName\": \"ABC\", \"numberOfRigs\": 5 }";
        }

        // JSON ka type galat hai (jaise number column mein "2" ya "abc")
        if (text.Contains("could not be converted", StringComparison.OrdinalIgnoreCase))
        {
            if (text.Contains("Int32", StringComparison.OrdinalIgnoreCase))
            {
                return field + " cannot be a string or a decimal. Only a whole number is allowed (example: 5).";
            }

            if (text.Contains("String", StringComparison.OrdinalIgnoreCase))
            {
                return field + " must be text inside double quotes.";
            }

            return field + " has the wrong data type.";
        }

        return string.IsNullOrWhiteSpace(text) ? field + " is not valid." : text;
    }
}
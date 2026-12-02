using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.WebUtilities;

namespace PersonalFinance.Api.Filters;

public sealed class ProblemDetailsResultFilter : IAsyncResultFilter
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task OnResultExecutionAsync(
        ResultExecutingContext context, ResultExecutionDelegate next)
    {
        if (context.Result is ObjectResult
            {
                StatusCode: >= 400 and var statusCode,
                Value: { } value
            } result
            && value is not ProblemDetails
            && TryCreateProblemDetails(value, statusCode, context.HttpContext.Request.Path, out var problem))
        {
            context.Result = new ObjectResult(problem)
            {
                StatusCode = statusCode,
                ContentTypes = { "application/problem+json" }
            };
        }

        await next();
    }

    private static bool TryCreateProblemDetails(
        object value, int? statusCode, PathString path, out ProblemDetails problem)
    {
        var element = JsonSerializer.SerializeToElement(value, JsonOptions);
        if (element.ValueKind != JsonValueKind.Object)
        {
            problem = null!;
            return false;
        }

        var status = statusCode ?? StatusCodes.Status500InternalServerError;
        if (element.TryGetProperty("errors", out var errors)
            && errors.ValueKind == JsonValueKind.Object)
        {
            var validationErrors = errors.Deserialize<Dictionary<string, string[]>>(JsonOptions)
                ?? new Dictionary<string, string[]>();
            problem = new ValidationProblemDetails(validationErrors)
            {
                Status = status,
                Title = "One or more validation errors occurred.",
                Instance = path
            };
            return true;
        }

        if (element.TryGetProperty("error", out var error)
            && error.ValueKind == JsonValueKind.String)
        {
            problem = new ProblemDetails
            {
                Status = status,
                Title = ReasonPhrases.GetReasonPhrase(status),
                Detail = error.GetString(),
                Instance = path
            };
            return true;
        }

        problem = null!;
        return false;
    }
}

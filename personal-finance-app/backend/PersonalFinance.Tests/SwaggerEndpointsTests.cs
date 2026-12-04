using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace PersonalFinance.Tests;

// Testes HTTP com servidor ASP.NET Core em memória; não exigem API nem Docker a correr.
public sealed class SwaggerEndpointsTests
{
    private sealed class SwaggerTestFactory : WebApplicationFactory<Program>
{
    protected override IHost CreateHost(IHostBuilder builder)
    {
        builder.ConfigureHostConfiguration(configuration =>
        {
            configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] =
                        "Host=127.0.0.1;Port=5432;Database=tests_dummy;Username=test;Password=test"
                });
        });

        return base.CreateHost(builder);
    }
}

private static WebApplicationFactory<Program> CreateFactory(
    string environment = "Development",
    string? connectionString = null) =>
    new SwaggerTestFactory().WithWebHostBuilder(builder =>
    {
        builder.UseEnvironment(environment);
        if (connectionString is not null)
            builder.UseSetting("ConnectionStrings:DefaultConnection", connectionString);
    });

    [Fact]
    public async Task SwaggerUi_InDevelopment_Returns200()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/swagger/index.html");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("swagger", html.ToLowerInvariant());
    }

    [Fact]
    public async Task SwaggerJson_DocumentsAllFiveAccountsOperations()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/swagger/v1/swagger.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var paths = document.RootElement.GetProperty("paths");
        var collection = paths.GetProperty("/api/accounts");
        var item = paths.GetProperty("/api/accounts/{id}");

        Assert.True(collection.TryGetProperty("get", out _));
        Assert.True(collection.TryGetProperty("post", out _));
        Assert.True(item.TryGetProperty("get", out _));
        Assert.True(item.TryGetProperty("put", out _));
        Assert.True(item.TryGetProperty("delete", out _));
    }

    [Fact]
    public async Task SwaggerJson_DocumentsAllFiveTransactionsOperations()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/swagger/v1/swagger.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var paths = document.RootElement.GetProperty("paths");
        var collection = paths.GetProperty("/api/transactions");
        var item = paths.GetProperty("/api/transactions/{id}");

        Assert.True(collection.TryGetProperty("get", out _));
        Assert.True(collection.TryGetProperty("post", out _));
        Assert.True(item.TryGetProperty("get", out _));
        Assert.True(item.TryGetProperty("put", out _));
        Assert.True(item.TryGetProperty("delete", out _));
    }

    [Fact]
    public async Task GetTransactions_WithoutAuthentication_Returns401()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        using var response = await client.GetAsync("/api/transactions");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetAccounts_WithoutAuthentication_Returns401()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        using var response = await client.GetAsync("/api/accounts");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task MissingAuthentication_ReturnsProblemDetails()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        using var response = await client.GetAsync("/api/accounts");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(401, problem.RootElement.GetProperty("status").GetInt32());
        Assert.Equal("/api/accounts", problem.RootElement.GetProperty("instance").GetString());
    }

    [Fact]
    public async Task ManualAndModelValidationErrors_UseProblemDetails()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        using var manualResponse = await client.GetAsync(
            "/dev/users/00000000-0000-0000-0000-000000000001/dashboard?year=9999&month=1");
        Assert.Equal(HttpStatusCode.BadRequest, manualResponse.StatusCode);
        Assert.Equal("application/problem+json", manualResponse.Content.Headers.ContentType?.MediaType);
        using var manualProblem = JsonDocument.Parse(await manualResponse.Content.ReadAsStringAsync());
        Assert.Equal(400, manualProblem.RootElement.GetProperty("status").GetInt32());
        Assert.Equal(
            "Invalid year or month.",
            manualProblem.RootElement.GetProperty("detail").GetString());

        using var validationResponse = await client.PostAsJsonAsync("/auth/register", new { });
        Assert.Equal(HttpStatusCode.BadRequest, validationResponse.StatusCode);
        Assert.Equal("application/problem+json", validationResponse.Content.Headers.ContentType?.MediaType);
        using var validationProblem = JsonDocument.Parse(
            await validationResponse.Content.ReadAsStringAsync());
        Assert.True(validationProblem.RootElement.TryGetProperty("errors", out var errors));
        Assert.NotEmpty(errors.EnumerateObject());
    }

    [Fact]
    public async Task UnhandledExceptions_ReturnProblemDetailsWithoutInternalDetails()
    {
        using var factory = CreateFactory(connectionString:
            "Host=127.0.0.1;Port=1;Database=unavailable;Username=test;Password=test;Timeout=1");
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(
            "/dev/users/00000000-0000-0000-0000-000000000001/dashboard?year=2026&month=12");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(500, problem.RootElement.GetProperty("status").GetInt32());
        Assert.DoesNotContain("127.0.0.1", problem.RootElement.GetRawText());
    }

    [Fact]
    public async Task SwaggerUi_InProduction_Returns404()
    {
        using var factory = CreateFactory("Production");
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/swagger/index.html");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}

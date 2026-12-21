using CleanArchitecture.Infrastructure.Data;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.AddServiceDefaults();

builder.AddKeyVaultIfConfigured();
builder.AddApplicationServices();
builder.AddInfrastructureServices();
builder.AddWebServices();

var app = builder.Build();

// First in the pipeline so that exceptions thrown by any later middleware or endpoint
// are converted to ProblemDetails responses.
app.UseExceptionHandler(options => { });

if (app.Environment.IsDevelopment())
{
    // Applies pending migrations and seeds development data. Never deletes the database.
    await app.InitialiseDatabaseAsync();

    // API documentation is only exposed in Development.
    app.MapOpenApi();
    app.MapScalarApiReference();
    app.Map("/", () => Results.Redirect("/scalar"));
}
else
{
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseFileServer();

// Uploaded product images (local storage), e.g. /media/stores/12/products/40/….jpg
app.UseMediaFiles();

// CORS must run before authentication/authorization. Allowed origins come from
// configuration (Cors:AllowedOrigins) — see appsettings.Development.json.
app.UseCors(CorsPolicies.Frontend);
app.UseRateLimiter();
app.UseAuthentication();
// Resolves the current shop (subdomain and/or the user's store_id claim checked against membership).
app.UseMiddleware<TenantResolutionMiddleware>();
// Request counters per shop for the platform monitoring (D47, in memory).
app.UseMiddleware<RequestCountingMiddleware>();
app.UseAuthorization();

app.MapDefaultEndpoints();
app.MapEndpoints(typeof(Program).Assembly);

app.Run();

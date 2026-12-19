using CleanArchitecture.Shared;

var builder = DistributedApplication.CreateBuilder(args);

// NOTE: the AppHost is not used during the current development stage (Docker postponed).
// It needs a container runtime (Docker/Podman) to start PostgreSQL. Run the API directly instead:
//   dotnet run --project src/Web
// The template loaded a non-existent "appsettings.Postgres.json" (optional: false) here,
// which made the AppHost crash at startup; that line was removed.

builder.AddAzureContainerAppEnvironment("aca-env");

var databaseServer = builder
    .AddAzurePostgresFlexibleServer(Services.DatabaseServer)
    .WithPasswordAuthentication()
    .RunAsContainer(container =>
        container.WithLifetime(ContainerLifetime.Persistent))
    .AddDatabase(Services.Database);

var web = builder.AddProject<Projects.Web>(Services.WebApi)
    .WithReference(databaseServer)
    .WaitFor(databaseServer)
    .WithExternalHttpEndpoints()
    .WithAspNetCoreEnvironment()
    .WithUrlForEndpoint("http", url =>
    {
        url.DisplayText = "Scalar API Reference";
        url.Url = "/scalar";
    });

builder.Build().Run();

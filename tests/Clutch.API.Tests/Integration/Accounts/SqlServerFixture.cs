using Clutch.API.Infrastructure.Categorisation;
using Clutch.API.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Testcontainers.MsSql;

namespace Clutch.API.Tests.Integration.Accounts;

public sealed class SqlServerFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _container = new MsSqlBuilder(
        "mcr.microsoft.com/mssql/server:2022-latest")
        .Build();

    public TestApiFactory Factory { get; private set; } = null!;

    public string ConnectionString => _container.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        Factory = new TestApiFactory(ConnectionString);

        await using var scope = Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        Factory?.Dispose();
        await _container.DisposeAsync();
    }

    /// <param name="runWorker">
    /// The categorisation worker is off by default, so a test decides when the engine runs.
    /// </param>
    public sealed class TestApiFactory(string connectionString, bool runWorker = false)
        : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:Clutch", connectionString);
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:Clutch"] = connectionString,
                    // Every test request shares one address, so the sign-in and registration
                    // limits are raised here; AuthRateLimitTests sets its own.
                    ["Security:RateLimits:SignInPermitLimit"] = "100000",
                    ["Security:RateLimits:RegistrationPermitLimit"] = "100000",
                }));
            if (!runWorker)
            {
                builder.ConfigureTestServices(services => services.Remove(services.Single(service =>
                    service.ServiceType == typeof(IHostedService)
                    && service.ImplementationType == typeof(CategorisationWorker))));
            }
        }
    }
}

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class SqlServerCollection : ICollectionFixture<SqlServerFixture>
{
    public const string Name = "SQL Server";
}

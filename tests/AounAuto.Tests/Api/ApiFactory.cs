using AounAuto.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace AounAuto.Tests.Api;

/// <summary>L'API branchée sur la base PostgreSQL jetable des tests.</summary>
public sealed class ApiFactory(BaseDeTestFixture baseDeTest) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.UseSetting("ConnectionStrings:AounAuto", baseDeTest.ConnectionString);
}

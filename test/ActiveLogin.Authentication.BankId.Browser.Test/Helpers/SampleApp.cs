using ActiveLogin.Authentication.BankId.Api;

using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ActiveLogin.Authentication.BankId.Browser.Test.Helpers;

/// <summary>
/// The MVC sample on a free local port. Each test has its own, so that tests can run at the same time.
/// </summary>
internal sealed class SampleApp : WebApplicationFactory<Program>
{
    private readonly ScriptedBankId _bankId;

    public SampleApp(ScriptedBankId bankId)
    {
        _bankId = bankId;

        UseKestrel(0);
        StartServer();

        var addresses = Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!;
        var port = new Uri(addresses.Addresses.First()).Port;

        // The sample's cookies are marked as secure. Browsers accept those without HTTPS from localhost only.
        Url = $"http://localhost:{port}";
    }

    public string Url { get; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ActiveLogin:BankId:UseSimulatedEnvironment", "true");

        // Never send telemetry from tests, even if the machine has a connection string.
        builder.UseSetting("ApplicationInsights:ConnectionString", "");
        builder.UseSetting("APPLICATIONINSIGHTS_CONNECTION_STRING", "");

        builder.ConfigureLogging(logging => logging.ClearProviders());
        builder.ConfigureTestServices(services =>
            services.Replace(ServiceDescriptor.Singleton<IBankIdAppApiClient>(_bankId)));
    }
}

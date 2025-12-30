using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;


namespace EnergyGate.Apps.HostBuilderExtensions;

public static class AddConfigurationHostBuilderExtensions
{
    public static IHostBuilder AddConfiguration(this IHostBuilder host)
    {

        host.ConfigureAppConfiguration(c =>
        {
            c.AddJsonFile("appsettings.json", optional: true, reloadOnChange: true);
            c.AddEnvironmentVariables();
        });

        return host;
    }
}


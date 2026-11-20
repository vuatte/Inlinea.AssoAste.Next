using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

// CacheHelper è statico (come nel legacy): i test non girano in parallelo per non sovrascriverne la configurazione.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Inlinea.AssoAste.Web.Tests;

/// <summary>Sito in memoria (ambiente Testing): i test sostituiscono i servizi esterni con <see cref="Servizi"/>.</summary>
public class SitoFactory : WebApplicationFactory<Program>
{
    public Action<IServiceCollection>? Servizi { get; set; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureTestServices(s => Servizi?.Invoke(s));
    }

    /// <summary>Client che non segue i redirect (per verificare 301/302) e mantiene i cookie (antiforgery).</summary>
    public HttpClient Client() => CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = new Uri("https://localhost") });
}

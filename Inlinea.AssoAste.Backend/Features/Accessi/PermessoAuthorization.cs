using Microsoft.AspNetCore.Authorization;

namespace Inlinea.AssoAste.Backend.Features.Accessi;

public record PermessoRequirement(string Permesso) : IAuthorizationRequirement;

public class PermessoHandler(IAccessoService accessi) : AuthorizationHandler<PermessoRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PermessoRequirement req)
    {
        // Senza Name (es. service token con solo "sub") nessun accesso: i permessi sono solo per utenti AD.
        var nome = context.User.Identity?.Name;
        if (string.IsNullOrEmpty(nome)) return;
        var accesso = await accessi.RisolviAsync(nome, (context.Resource as HttpContext)?.RequestAborted ?? CancellationToken.None);
        var ct = (context.Resource as HttpContext)?.RequestAborted ?? CancellationToken.None;
        if (accesso is not null && accesso.Permessi.Contains(req.Permesso) && await Impersonazione.AttoreValidoAsync(context.User, accessi, ct)) context.Succeed(req);
    }
}

public static class PermessoAuthorization
{
    /// <summary>Una policy per permesso (nome = codice), handler e servizio di accesso.</summary>
    public static IServiceCollection AddPermessi(this IServiceCollection s)
    {
        s.AddMemoryCache();
        s.AddSingleton(TimeProvider.System);
        if (OperatingSystem.IsWindows()) s.AddSingleton<INomeResolver, AdNomeResolver>(); // nome e cognome da Active Directory
        s.AddScoped<IAccessoService, AccessoService>();
        s.AddScoped<IAuthorizationHandler, PermessoHandler>();
        s.AddAuthorization(o =>
        {
            foreach (var p in Permessi.Tutti)
                o.AddPolicy(p, b => b.AddRequirements(new PermessoRequirement(p)));
            o.AddPolicy(Security.ServiceTokenFilter.PolicySoloServizio, b => b.RequireClaim(Security.ServiceTokenFilter.AllowedControllersClaim));
        });
        return s;
    }
}

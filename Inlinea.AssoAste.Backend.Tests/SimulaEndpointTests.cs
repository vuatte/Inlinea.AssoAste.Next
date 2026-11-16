using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Accessi;
using Inlinea.AssoAste.Backend.Features.RicercheSalvate;
using Inlinea.AssoAste.Backend.Features.RicercheSalvate.OpenCluster;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Inlinea.AssoAste.Backend.Tests;

public class SimulaEndpointTests
{
    const string Segreto = "pwd-segreta-di-test";

    class FakeClient(Func<SearchRequest, SearchResponse> f) : IOpenClusterClient
    {
        public SearchRequest? Ultima;
        public Task<SearchResponse> CercaAsync(SearchRequest r, CancellationToken ct) { Ultima = r; return Task.FromResult(f(r)); }
    }

    static AssoAsteDbContext Db(string? json, int id = 1)
    {
        var db = new AssoAsteDbContext(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        if (id > 0) db.RicercheLegacy.Add(new RicercaSalvataLegacy { IdRicercaSalvata = id, IdAnagrafica = 5, JsonParameters = json });
        db.SaveChanges();
        return db;
    }

    class OrologioFisso : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 11, 12, 10, 0, 0, TimeSpan.Zero);
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
    static readonly TimeProvider Clock = new OrologioFisso();
    static AnnuncioDto A(int? id, decimal? prezzo) => new(id, null, null, null, null, null, null, null, null, null, null, prezzo, null, null, null, null, null, null, null, null, null, null, null, null, null);
    static readonly SearchResponse Risposta = new(2, 1, 25, [A(7, 1000m), A(null, null)]);

    static async Task<(int Status, object? Valore)> Esegui(AssoAsteDbContext db, IOpenClusterClient c, int id = 1)
    {
        var r = await SimulaEndpoint.SimulaAsync(id, "mario", db, c, Clock, default);
        return (((IStatusCodeHttpResult)r).StatusCode!.Value, (r as IValueHttpResult)?.Value);
    }

    [Fact]
    public async Task RicercaInesistente_404()
    {
        var (s, _) = await Esegui(Db(null, 0), new FakeClient(_ => Risposta));
        Assert.Equal(404, s);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{non json")]
    [InlineData("{\"tabId\":0}")] // genere mancante
    public async Task ParametriMalformati_422(string? json)
    {
        var c = new FakeClient(_ => Risposta);
        var (s, v) = await Esegui(Db(json), c);
        Assert.Equal(422, s);
        Assert.Contains("non simulabile", v!.ToString());
        Assert.Null(c.Ultima);
    }

    [Fact]
    public async Task OpenClusterDown_502_SenzaPassword()
    {
        var (s, v) = await Esegui(Db("{\"tabId\":1}"), new FakeClient(_ => throw new OpenClusterException("Login rifiutato " + Segreto)));
        Assert.Equal(502, s);
        Assert.DoesNotContain(Segreto, v!.ToString());
    }

    [Fact]
    public async Task Ok_RitornaRighe()
    {
        var c = new FakeClient(_ => Risposta);
        var (s, v) = await Esegui(Db("{\"tabId\":1}"), c);
        Assert.Equal(200, s);
        var t = v!.GetType();
        Assert.Equal(2, t.GetProperty("total")!.GetValue(v));
        Assert.Equal(2, ((IReadOnlyList<AnnuncioDto>)t.GetProperty("rows")!.GetValue(v)!).Count);
        Assert.Equal("2026-11-12", c.Ultima!.Filters.DataAstaDa); // data dal TimeProvider
    }

    [Fact]
    public void Endpoint_RichiedeRicercheSimula()
    {
        var b = Microsoft.AspNetCore.Builder.WebApplication.CreateBuilder();
        // Servizi registrati solo perche' l'inferenza dei parametri li riconosca come servizi (non come body).
        b.Services.AddDbContext<AssoAsteDbContext>(o => o.UseInMemoryDatabase("meta"));
        b.Services.AddSingleton<IOpenClusterClient>(new FakeClient(_ => Risposta));
        b.Services.AddSingleton(Clock);
        var app = b.Build();
        SimulaEndpoint.MapSimula(app);
        var ep = ((IEndpointRouteBuilder)app).DataSources.SelectMany(d => d.Endpoints).OfType<RouteEndpoint>()
            .Single(e => e.RoutePattern.RawText == "/api/ricerche-salvate/{idRicerca:int}/simula");
        var policy = ep.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(a => a.Policy).ToList();
        Assert.Equal([Permessi.RicercheSimula], policy);
    }
}

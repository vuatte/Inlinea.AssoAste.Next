using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.RicercheSalvate;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Inlinea.AssoAste.Backend.Tests;

public class LegacyMappingTests
{
    static AssoAsteDbContext Db() =>
        new(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    [Theory]
    [InlineData(typeof(AnagraficaLegacy), "Anagrafica")]
    [InlineData(typeof(RicercaSalvataLegacy), "AnagraficaRicercaSalvata")]
    public void EntitaLegacy_NonEntranoNelleMigration(Type tipo, string tabella)
    {
        using var db = Db();
        var et = db.GetService<IDesignTimeModel>().Model.FindEntityType(tipo)!;
        Assert.True(et.IsTableExcludedFromMigrations());
        Assert.Equal("dbo", et.GetSchema());
        Assert.Equal(tabella, et.GetTableName());
    }

    [Fact]
    public void ContattoAnagraficaGlobalId_Esiste() =>
        Assert.NotNull(typeof(Contatto).GetProperty(nameof(Contatto.AnagraficaGlobalId)));
}

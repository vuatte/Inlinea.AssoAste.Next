using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.AccountSito;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Inlinea.AssoAste.Backend.Tests.AccountSito;

public class MappingUtentiTests
{
    static IModel Modello()
    {
        using var db = new AssoAsteDbContext(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        return db.GetService<IDesignTimeModel>().Model;
    }

    [Theory]
    [InlineData(typeof(AnagraficaPwdLegacy), "Anagrafica_pwd")]
    [InlineData(typeof(UserPrivacyLegacy), "UserPrivacy")]
    [InlineData(typeof(TipoConsensoLegacy), "TipoConsenso")]
    public void TabelleLegacy_EscluseDalleMigration_ConNomiReali(Type tipo, string tabella)
    {
        var et = Modello().FindEntityType(tipo)!;
        Assert.Equal("dbo", et.GetSchema());
        Assert.Equal(tabella, et.GetTableName());
        Assert.True(et.IsTableExcludedFromMigrations());
    }

    [Fact]
    public void TabelleNuove_InSchemaCrm()
    {
        var m = Modello();
        foreach (var tipo in new[] { typeof(CredenzialeSito), typeof(TokenAccesso) })
        {
            var et = m.FindEntityType(tipo)!;
            Assert.Equal("crm", et.GetSchema());
            Assert.False(et.IsTableExcludedFromMigrations());
        }
        Assert.Contains(m.FindEntityType(typeof(TokenAccesso))!.GetIndexes(), i => i.IsUnique && i.Properties.Single().Name == nameof(TokenAccesso.HashToken));
        Assert.Contains(m.FindEntityType(typeof(TokenAccesso))!.GetIndexes(), i => i.Properties.Select(p => p.Name).SequenceEqual(new[] { nameof(TokenAccesso.AnagraficaId), nameof(TokenAccesso.Scopo) }));
        Assert.Equal("idAnagrafica", m.FindEntityType(typeof(UserPrivacyLegacy))!.FindProperty(nameof(UserPrivacyLegacy.IdAnagrafica))!.GetColumnName());
    }
}

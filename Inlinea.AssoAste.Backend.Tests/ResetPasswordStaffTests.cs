using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.AccountSito;
using Inlinea.AssoAste.Backend.Features.RicercheSalvate;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Tests;

/// <summary>Reset password chiesto dallo staff dal back-office: riusa l'invio del sito (coda delle email di accesso).</summary>
public class ResetPasswordStaffTests
{
    static (AssoAsteDbContext, AccountSitoService, CodaEmailAccesso) Crea()
    {
        var db = new AssoAsteDbContext(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var coda = new CodaEmailAccesso();
        var clock = TimeProvider.System;
        return (db, new AccountSitoService(db, new PasswordSito(db, clock), new TokenAccessoService(db, clock), coda, clock), coda);
    }

    [Fact]
    public async Task Reset_UtenteInesistente_404()
    {
        var (db, s, coda) = Crea();
        Assert.IsType<NotFound<MessaggioErrore>>(await UtentiRicerche.ResetPasswordAsync(42, db, s, default));
        Assert.False(coda.Lettore.TryRead(out _));
    }

    [Fact]
    public async Task Reset_SenzaEmail_400()
    {
        var (db, s, coda) = Crea();
        db.AnagraficheLegacy.Add(new AnagraficaLegacy { Id = 1, Cognome = "Rossi" });
        await db.SaveChangesAsync();
        var r = Assert.IsType<BadRequest<MessaggioErrore>>(await UtentiRicerche.ResetPasswordAsync(1, db, s, default));
        Assert.Equal("L'utente non ha un indirizzo email.", r.Value!.Message);
        Assert.False(coda.Lettore.TryRead(out _));
    }

    [Fact]
    public async Task Reset_Ok_204_EAccodaUnaRichiesta()
    {
        var (db, s, coda) = Crea();
        db.AnagraficheLegacy.Add(new AnagraficaLegacy { Id = 1, Cognome = "Rossi", Email = "Mario.Rossi@Example.com", Attivo = false });
        await db.SaveChangesAsync();
        Assert.IsType<NoContent>(await UtentiRicerche.ResetPasswordAsync(1, db, s, default));
        Assert.True(coda.Lettore.TryRead(out var richiesta));
        Assert.Equal(("mario.rossi@example.com", ScopoToken.Reset), (richiesta!.Email, richiesta.Scopo));
    }

    [Fact]
    public async Task Reset_EmailCondivisaConAltroUtente_409_NessunaCoda()
    {
        var (db, s, coda) = Crea();
        db.AnagraficheLegacy.AddRange(
            new AnagraficaLegacy { Id = 100, Cognome = "Rossi", Email = "mario@example.com", Attivo = true },
            new AnagraficaLegacy { Id = 200, Cognome = "Rossi", Email = "mario@example.com", Attivo = false });
        await db.SaveChangesAsync();
        var r = Assert.IsType<Conflict<MessaggioErrore>>(await UtentiRicerche.ResetPasswordAsync(200, db, s, default));
        Assert.Contains("100", r.Value!.Message);
        Assert.False(coda.Lettore.TryRead(out _));
    }

    [Fact]
    public async Task Reset_EmailConSpaziNelDato_409_NessunaCoda()
    {
        var (db, s, coda) = Crea();
        db.AnagraficheLegacy.Add(new AnagraficaLegacy { Id = 1, Cognome = "Rossi", Email = " mario@example.com" });
        await db.SaveChangesAsync();
        Assert.IsType<Conflict<MessaggioErrore>>(await UtentiRicerche.ResetPasswordAsync(1, db, s, default));
        Assert.False(coda.Lettore.TryRead(out _));
    }

    [Fact]
    public async Task Reset_EmailSoloSpazi_400()
    {
        var (db, s, coda) = Crea();
        db.AnagraficheLegacy.Add(new AnagraficaLegacy { Id = 1, Cognome = "Rossi", Email = "   ", Username = "mario@example.com" });
        await db.SaveChangesAsync();
        Assert.IsType<BadRequest<MessaggioErrore>>(await UtentiRicerche.ResetPasswordAsync(1, db, s, default));
        Assert.False(coda.Lettore.TryRead(out _));
    }

    [Fact]
    public void Indirizzo_EmailVuotaOSpazi_UsaUsername() =>
        Assert.Equal("mario@example.com", AccountSitoService.Indirizzo(new AnagraficaLegacy { Email = "  ", Username = "mario@example.com" }));
}

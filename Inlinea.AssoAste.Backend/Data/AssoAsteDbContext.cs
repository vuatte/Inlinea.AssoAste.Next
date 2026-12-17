using Inlinea.AssoAste.Backend.Features.Accessi;
using Inlinea.AssoAste.Backend.Features.AccountSito;
using Inlinea.AssoAste.Backend.Features.RicercheSalvate;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Inlinea.AssoAste.Backend.Data;

public class AssoAsteDbContext(DbContextOptions<AssoAsteDbContext> options) : DbContext(options)
{
    public const string Schema = "crm";

    public DbSet<Contatto> Contatti => Set<Contatto>();
    public DbSet<Prodotto> Prodotti => Set<Prodotto>();
    public DbSet<ProdottoComponente> ProdottiComponenti => Set<ProdottoComponente>();
    public DbSet<DestinatarioStaff> DestinatariStaff => Set<DestinatarioStaff>();
    public DbSet<ProdottoDestinatarioStaff> ProdottiDestinatariStaff => Set<ProdottoDestinatarioStaff>();
    public DbSet<StatoIncident> Stati => Set<StatoIncident>();
    public DbSet<TransizioneStato> Transizioni => Set<TransizioneStato>();
    public DbSet<Incident> Incidenti => Set<Incident>();
    public DbSet<IncidentRiga> IncidentRighe => Set<IncidentRiga>();
    public DbSet<IncidentAssegnatario> IncidentAssegnatari => Set<IncidentAssegnatario>();
    public DbSet<Preistruttoria> Preistruttorie => Set<Preistruttoria>();
    public DbSet<Offerente> Offerenti => Set<Offerente>();
    public DbSet<Attivita> Attivita => Set<Attivita>();
    public DbSet<AttivitaAllegato> AttivitaAllegati => Set<AttivitaAllegato>();
    public DbSet<ModelloEmail> ModelliEmail => Set<ModelloEmail>();
    public DbSet<ModelloEmailAllegato> ModelliEmailAllegati => Set<ModelloEmailAllegato>();
    public DbSet<ModelloDocumento> ModelliDocumento => Set<ModelloDocumento>();
    public DbSet<Impostazione> Impostazioni => Set<Impostazione>();

    public DbSet<Ruolo> Ruoli => Set<Ruolo>();
    public DbSet<RuoloPermesso> RuoliPermessi => Set<RuoloPermesso>();
    public DbSet<UtenteApp> UtentiApp => Set<UtenteApp>();
    public DbSet<UtenteRuolo> UtentiRuoli => Set<UtenteRuolo>();

    // Tabelle legacy dbo (vedi LegacyEntities.cs): sola lettura con AsNoTracking, salvo le scritture di AccountSitoService.
    public DbSet<AnagraficaLegacy> AnagraficheLegacy => Set<AnagraficaLegacy>();
    public DbSet<AnagraficaPwdLegacy> PasswordLegacy => Set<AnagraficaPwdLegacy>();
    public DbSet<UserPrivacyLegacy> ConsensiUtente => Set<UserPrivacyLegacy>();
    public DbSet<TipoConsensoLegacy> TipiConsenso => Set<TipoConsensoLegacy>();
    public DbSet<TribunaleLegacy> TribunaliLegacy => Set<TribunaleLegacy>();
    public DbSet<CredenzialeSito> CredenzialiSito => Set<CredenzialeSito>();
    public DbSet<TokenAccesso> TokenAccesso => Set<TokenAccesso>();
    public DbSet<RicercaSalvataLegacy> RicercheLegacy => Set<RicercaSalvataLegacy>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasDefaultSchema(Schema);
        b.HasSequence<long>("NumeroIncident").StartsAt(1);

        // Unique filtrato: LegacyCrmId e' valorizzato solo per i dati importati.
        foreach (var t in new[] { typeof(Contatto), typeof(Prodotto), typeof(ProdottoComponente), typeof(Incident), typeof(IncidentRiga), typeof(Preistruttoria), typeof(Offerente), typeof(Attivita) })
            b.Entity(t).HasIndex("LegacyCrmId").IsUnique().HasFilter("[LegacyCrmId] IS NOT NULL");

        b.Entity<Contatto>(e =>
        {
            e.HasIndex(x => x.AnagraficaGlobalId);
            e.HasIndex(x => x.Email);
        });

        b.Entity<Prodotto>(e =>
        {
            e.Property(x => x.Nome).HasMaxLength(200);
            e.Property(x => x.Prezzo).HasPrecision(18, 2);
            e.Property(x => x.AliquotaIva).HasPrecision(5, 2);
        });

        b.Entity<ProdottoComponente>(e =>
        {
            e.HasIndex(x => new { x.BundleId, x.ComponenteId }).IsUnique();
            e.HasOne<Prodotto>().WithMany().HasForeignKey(x => x.BundleId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Prodotto>().WithMany().HasForeignKey(x => x.ComponenteId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<DestinatarioStaff>(e =>
        {
            e.Property(x => x.Nome).HasMaxLength(200);
            e.Property(x => x.Email).HasMaxLength(256);
            e.HasIndex(x => x.Email).IsUnique();
        });

        b.Entity<ProdottoDestinatarioStaff>(e =>
        {
            e.HasKey(x => new { x.ProdottoId, x.DestinatarioStaffId });
            e.HasOne<Prodotto>().WithMany().HasForeignKey(x => x.ProdottoId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<DestinatarioStaff>().WithMany().HasForeignKey(x => x.DestinatarioStaffId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<StatoIncident>(e =>
        {
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Codice).HasMaxLength(50);
            e.HasIndex(x => x.Codice).IsUnique();
            e.HasData(
                new StatoIncident { Id = 1, Codice = "Creata", Nome = "Creata" },
                new StatoIncident { Id = 2, Codice = "InAttesaAttivazione", Nome = "In attesa di attivazione" },
                new StatoIncident { Id = 3, Codice = "InAcquisizioneDati", Nome = "In acquisizione dati" },
                new StatoIncident { Id = 4, Codice = "InLavorazione", Nome = "Pratica in lavorazione" },
                new StatoIncident { Id = 5, Codice = "LavorazioneIniziata", Nome = "Lavorazione iniziata" },
                new StatoIncident { Id = 6, Codice = "Completata", Nome = "Completata", Finale = true },
                new StatoIncident { Id = 7, Codice = "Annullata", Nome = "Annullata", Finale = true });
        });

        b.Entity<TransizioneStato>(e =>
        {
            e.Property(x => x.Evento).HasMaxLength(50);
            e.HasIndex(x => new { x.DaStatoId, x.Evento }).IsUnique();
            e.HasOne<StatoIncident>().WithMany().HasForeignKey(x => x.DaStatoId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<StatoIncident>().WithMany().HasForeignKey(x => x.AStatoId).OnDelete(DeleteBehavior.Restrict);
            e.HasData(
                new TransizioneStato { Id = 1, DaStatoId = 1, AStatoId = 2, Evento = "PraticaCreata", Automatica = true },
                new TransizioneStato { Id = 2, DaStatoId = 2, AStatoId = 3, Evento = "AttivazioneCompletata", Automatica = true },
                new TransizioneStato { Id = 3, DaStatoId = 3, AStatoId = 4, Evento = "PreistruttoriaCompletata", Automatica = true },
                new TransizioneStato { Id = 4, DaStatoId = 4, AStatoId = 5, Evento = "LavorazioneIniziata" },
                new TransizioneStato { Id = 5, DaStatoId = 5, AStatoId = 6, Evento = "Completata" },
                new TransizioneStato { Id = 6, DaStatoId = 1, AStatoId = 7, Evento = "Annullata" },
                new TransizioneStato { Id = 7, DaStatoId = 2, AStatoId = 7, Evento = "Annullata" },
                new TransizioneStato { Id = 8, DaStatoId = 3, AStatoId = 7, Evento = "Annullata" },
                new TransizioneStato { Id = 9, DaStatoId = 4, AStatoId = 7, Evento = "Annullata" },
                new TransizioneStato { Id = 10, DaStatoId = 5, AStatoId = 7, Evento = "Annullata" });
        });

        b.Entity<Incident>(e =>
        {
            e.Property(x => x.Numero).HasDefaultValueSql("NEXT VALUE FOR [crm].[NumeroIncident]");
            e.HasIndex(x => x.Numero).IsUnique();
            e.HasIndex(x => x.ContattoId);
            e.HasIndex(x => x.StatoId);
            e.HasIndex(x => x.DocuSignEnvelopeId);
            e.Property(x => x.Titolo).HasMaxLength(500);
            e.Property(x => x.DocuSignEnvelopeId).HasMaxLength(100);
            e.Property(x => x.CodicePagamento).HasMaxLength(64);
            e.HasIndex(x => x.CodicePagamento).IsUnique().HasFilter("[CodicePagamento] IS NOT NULL");
            e.Property(x => x.StripeSessionId).HasMaxLength(255);
            e.HasOne(x => x.Contatto).WithMany().HasForeignKey(x => x.ContattoId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Stato).WithMany().HasForeignKey(x => x.StatoId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Assegnatari).WithOne().HasForeignKey(x => x.IncidentId);
            e.HasMany(x => x.Righe).WithOne().HasForeignKey(x => x.IncidentId);
            e.HasMany(x => x.Offerenti).WithOne().HasForeignKey(x => x.IncidentId);
            e.HasMany(x => x.Attivita).WithOne().HasForeignKey(x => x.IncidentId);
            e.HasOne(x => x.Preistruttoria).WithOne().HasForeignKey<Preistruttoria>(x => x.IncidentId);
            e.OwnsOne(x => x.Fatturazione);
            e.Property(x => x.Sconto).HasPrecision(18, 2);
        });

        b.Entity<IncidentAssegnatario>(e =>
        {
            e.HasKey(x => new { x.IncidentId, x.Account });
            e.Property(x => x.Account).HasMaxLength(256);
            e.HasIndex(x => x.Account);
        });

        b.Entity<IncidentRiga>(e =>
        {
            e.Property(x => x.Nome).HasMaxLength(200);
            e.Property(x => x.Prezzo).HasPrecision(18, 2);
            e.Property(x => x.Sconto).HasPrecision(18, 2);
            e.Property(x => x.AliquotaIva).HasPrecision(5, 2);
            e.HasOne<Prodotto>().WithMany().HasForeignKey(x => x.ProdottoId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Preistruttoria>(e =>
        {
            foreach (var p in new[] { nameof(Preistruttoria.AmmontareCreditoImposta), nameof(Preistruttoria.PercentualeAcquistoOfferente), nameof(Preistruttoria.PrezzoAggiudicazione), nameof(Preistruttoria.BaseImponibile), nameof(Preistruttoria.ImportoCauzione), nameof(Preistruttoria.PrezzoOfferto) })
                e.Property(p).HasPrecision(18, 2);
            e.HasIndex(x => x.IncidentId).IsUnique();
        });

        b.Entity<Offerente>(e =>
        {
            e.Property(x => x.AmmontareCreditoImposta).HasPrecision(18, 2);
            e.Property(x => x.BaseImponibile).HasPrecision(18, 2);
            e.HasIndex(x => x.IncidentId);
        });

        b.Entity<Attivita>(e =>
        {
            e.ToTable("Attivita");
            e.Property(x => x.Oggetto).HasMaxLength(500);
            e.Property(x => x.MessageId).HasMaxLength(300);
            e.Property(x => x.ThreadId).HasMaxLength(300);
            e.HasIndex(x => new { x.IncidentId, x.Data });
            e.HasIndex(x => x.MessageId);
            e.HasMany(x => x.Allegati).WithOne().HasForeignKey(x => x.AttivitaId);
        });

        b.Entity<AttivitaAllegato>(e =>
        {
            e.Property(x => x.NomeFile).HasMaxLength(260);
            e.Property(x => x.Percorso).HasMaxLength(500);
        });

        b.Entity<ModelloEmail>(e =>
        {
            e.ToTable("ModelloEmail");
            e.HasKey(x => x.Codice);
            e.Property(x => x.Codice).HasMaxLength(64);
            e.Property(x => x.MittenteIndirizzo).HasMaxLength(300);
            e.Property(x => x.MittenteNome).HasMaxLength(300);
            e.Property(x => x.RispondiA).HasMaxLength(300);
            e.Property(x => x.A).HasMaxLength(1000);
            e.Property(x => x.Cc).HasMaxLength(1000);
            e.Property(x => x.Ccn).HasMaxLength(1000);
            e.Property(x => x.Oggetto).HasMaxLength(500);
            e.Property(x => x.ModificatoDa).HasMaxLength(256);
            e.HasMany(x => x.Allegati).WithOne().HasForeignKey(x => x.ModelloCodice).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<ModelloEmailAllegato>(e =>
        {
            e.ToTable("ModelloEmailAllegato");
            e.Property(x => x.ModelloCodice).HasMaxLength(64);
            e.Property(x => x.NomeFile).HasMaxLength(260);
            e.Property(x => x.Mime).HasMaxLength(200);
            e.Property(x => x.Percorso).HasMaxLength(500);
            e.Property(x => x.CaricatoDa).HasMaxLength(256);
        });

        b.Entity<ModelloDocumento>(e =>
        {
            e.ToTable("ModelloDocumento");
            e.HasKey(x => x.Codice);
            e.Property(x => x.Codice).HasMaxLength(64);
            e.Property(x => x.ModificatoDa).HasMaxLength(256);
        });

        b.Entity<Impostazione>(e =>
        {
            e.ToTable("Impostazione");
            e.HasKey(x => x.Chiave);
            e.Property(x => x.Chiave).HasMaxLength(100);
            e.Property(x => x.Valore).HasMaxLength(500);
            e.Property(x => x.ModificatoDa).HasMaxLength(256);
        });

        // Schema separato `accessi`: utenti, ruoli e permessi del back-office.
        const string accessi = "accessi";
        b.Entity<Ruolo>(e =>
        {
            e.ToTable("Ruolo", accessi);
            e.Property(x => x.Nome).HasMaxLength(100);
            e.Property(x => x.Descrizione).HasMaxLength(500);
            e.HasIndex(x => x.Nome).IsUnique();
            e.HasMany(x => x.Permessi).WithOne().HasForeignKey(x => x.RuoloId).OnDelete(DeleteBehavior.Cascade);
            e.HasData(
                new Ruolo { Id = Ruolo.AdminId, Nome = "Admin", Descrizione = "Accesso completo, compresa la gestione accessi", Sistema = true },
                new Ruolo { Id = Ruolo.UserId, Nome = "User", Descrizione = "Accesso operativo, senza gestione accessi", Sistema = true });
        });

        b.Entity<RuoloPermesso>(e =>
        {
            e.ToTable("RuoloPermesso", accessi);
            e.HasKey(x => new { x.RuoloId, x.Permesso });
            e.Property(x => x.Permesso).HasMaxLength(100);
            e.HasData(
                Permessi.Tutti.Select(p => new RuoloPermesso { RuoloId = Ruolo.AdminId, Permesso = p })
                    .Concat(Permessi.PerUtente.Select(p => new RuoloPermesso { RuoloId = Ruolo.UserId, Permesso = p })));
        });

        b.Entity<UtenteApp>(e =>
        {
            e.ToTable("UtenteApp", accessi);
            e.Property(x => x.Account).HasMaxLength(256);
            e.Property(x => x.NomeVisualizzato).HasMaxLength(200);
            e.HasIndex(x => x.Account).IsUnique();
            e.HasMany(x => x.Ruoli).WithOne().HasForeignKey(x => x.UtenteId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<UtenteRuolo>(e =>
        {
            e.ToTable("UtenteRuolo", accessi);
            e.HasKey(x => new { x.UtenteId, x.RuoloId });
            e.HasOne<Ruolo>().WithMany().HasForeignKey(x => x.RuoloId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<AnagraficaLegacy>(e =>
        {
            e.ToTable("Anagrafica", "dbo", t => t.ExcludeFromMigrations());
            e.HasKey(x => x.Id);
            e.Property(x => x.Nome).HasMaxLength(100).IsUnicode(false);
            e.Property(x => x.Cognome).HasMaxLength(100).IsUnicode(false);
            e.Property(x => x.CodiceFiscale).HasMaxLength(16).IsUnicode(false);
            e.Property(x => x.Email).HasMaxLength(100).IsUnicode(false);
            e.Property(x => x.Username).HasMaxLength(50).IsUnicode(false);
        });

        b.Entity<TribunaleLegacy>(e =>
        {
            e.ToTable("Tribunali", "dbo", t => t.ExcludeFromMigrations());
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("ID");
            e.Property(x => x.TribunaleId).HasColumnName("TribunaleID");
        });

        b.Entity<AnagraficaPwdLegacy>(e =>
        {
            e.ToTable("Anagrafica_pwd", "dbo", t => t.ExcludeFromMigrations());
            e.HasKey(x => x.IdAnagrafica);
            e.Property(x => x.IdAnagrafica).HasColumnName("idAnagrafica").ValueGeneratedNever();
            e.Property(x => x.Password).HasColumnName("password").HasMaxLength(64);
            e.Property(x => x.DataUltimoCambioPassword).HasColumnName("dataUltimoCambioPassword");
        });

        // id di UserPrivacy e TipoConsenso: si assumono IDENTITY (spInsertUserPrivacy restituisce l'id generato), quindi ValueGeneratedOnAdd.
        b.Entity<UserPrivacyLegacy>(e =>
        {
            e.ToTable("UserPrivacy", "dbo", t => t.ExcludeFromMigrations());
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.IdAnagrafica).HasColumnName("idAnagrafica");
            e.Property(x => x.IdConsenso).HasColumnName("idConsenso");
            e.Property(x => x.Attivo).HasColumnName("attivo");
            e.Property(x => x.DataInizio).HasColumnName("dataInizio");
            e.Property(x => x.DataFine).HasColumnName("dataFine");
        });

        b.Entity<TipoConsensoLegacy>(e =>
        {
            e.ToTable("TipoConsenso", "dbo", t => t.ExcludeFromMigrations());
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.Descrizione).HasColumnName("descrizione").HasMaxLength(1000).IsUnicode(false);
            e.Property(x => x.IdVersione).HasColumnName("idVersione");
            e.Property(x => x.Obbligatorio).HasColumnName("obbligatorio");
            e.Property(x => x.Newsletter).HasColumnName("newsletter");
        });

        b.Entity<CredenzialeSito>(e =>
        {
            e.ToTable("CredenzialeSito");
            e.HasKey(x => x.AnagraficaId);
            e.Property(x => x.AnagraficaId).ValueGeneratedNever();
            e.Property(x => x.Hash).HasMaxLength(200);
        });

        b.Entity<TokenAccesso>(e =>
        {
            e.ToTable("TokenAccesso");
            e.Property(x => x.Scopo).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.HashToken).HasMaxLength(32); // SHA-256
            e.Property(x => x.UsatoIl).IsConcurrencyToken(); // monouso anche sotto concorrenza
            e.HasIndex(x => x.HashToken).IsUnique();
            e.HasIndex(x => new { x.AnagraficaId, x.Scopo });
        });

        b.Entity<RicercaSalvataLegacy>(e =>
        {
            e.ToTable("AnagraficaRicercaSalvata", "dbo", t => t.ExcludeFromMigrations());
            e.HasKey(x => x.IdRicercaSalvata);
            e.Property(x => x.IdRicercaSalvata).HasColumnName("idRicerca");
            e.Property(x => x.IdAnagrafica).HasColumnName("idAnagrafica");
            e.Property(x => x.Descrizione).HasColumnName("descrizione");
            e.Property(x => x.DataInserimento).HasColumnName("dataInserimento");
            e.Property(x => x.DataUltimaVisualizzazione).HasColumnName("dataUltimaVisualizzazione");
            e.Property(x => x.JsonParameters).HasColumnName("jsonParameters");
            e.Property(x => x.NotificheMail).HasColumnName("notificheMail");
        });

        DateInUtc(b);
    }

    /// <summary>
    /// Le nostre tabelle salvano UTC, ma SQL Server restituisce datetime2 senza Kind: senza questo il JSON esce senza "Z" e il browser
    /// lo legge come ora locale (1-2 ore di scarto). Le tabelle legacy (escluse dalle migration) le scrive il vecchio sito: restano come sono.
    /// </summary>
    static void DateInUtc(ModelBuilder b)
    {
        var utc = new ValueConverter<DateTime, DateTime>(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
        var utcNullable = new ValueConverter<DateTime?, DateTime?>(v => v, v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);
        foreach (var entita in b.Model.GetEntityTypes().Where(t => !t.IsTableExcludedFromMigrations()))
            foreach (var p in entita.GetProperties())
                if (p.ClrType == typeof(DateTime)) p.SetValueConverter(utc);
                else if (p.ClrType == typeof(DateTime?)) p.SetValueConverter(utcNullable);
    }
}

using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Inlinea.AssoAste.Backend.Data.Migrations
{
    /// <inheritdoc />
    public partial class Iniziale : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "crm");

            migrationBuilder.CreateSequence(
                name: "NumeroIncident",
                schema: "crm");

            migrationBuilder.CreateTable(
                name: "Contatti",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LegacyCrmId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Nome = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Cognome = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RagioneSociale = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PartitaIva = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CodiceFiscale = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CodiceSdi = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Email = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    Pec = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Cellulare = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Telefono = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Indirizzo = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Comune = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Cap = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Provincia = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    TipoCliente = table.Column<int>(type: "int", nullable: true),
                    AnagraficaGlobalId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Attivo = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Contatti", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Prodotti",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LegacyCrmId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Nome = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    TipoPacchetto = table.Column<int>(type: "int", nullable: true),
                    Prezzo = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    AliquotaIva = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    Attivo = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Prodotti", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Stati",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    Codice = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Nome = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Finale = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Stati", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Incidenti",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LegacyCrmId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Numero = table.Column<long>(type: "bigint", nullable: false, defaultValueSql: "NEXT VALUE FOR [crm].[NumeroIncident]"),
                    ContattoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Titolo = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Descrizione = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    TribunaleId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TipoProceduraId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    NumeroProcedura = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AnnoProcedura = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Lotto = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IdAsta = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Ruolo = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    TipoPacchetto = table.Column<int>(type: "int", nullable: true),
                    TipologiaOfferente = table.Column<int>(type: "int", nullable: true),
                    TerminePresentazioneOfferte = table.Column<DateTime>(type: "datetime2", nullable: true),
                    StatoId = table.Column<int>(type: "int", nullable: false),
                    Contratto = table.Column<int>(type: "int", nullable: true),
                    Pagamento = table.Column<int>(type: "int", nullable: true),
                    DocuSignEnvelopeId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    NotificaPostFirma = table.Column<int>(type: "int", nullable: true),
                    NotificaConsulente = table.Column<int>(type: "int", nullable: true),
                    FirmaNamirial = table.Column<int>(type: "int", nullable: true),
                    StatoFirmaNamirial = table.Column<int>(type: "int", nullable: true),
                    CreatoIl = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AggiornatoIl = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Incidenti", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Incidenti_Contatti_ContattoId",
                        column: x => x.ContattoId,
                        principalSchema: "crm",
                        principalTable: "Contatti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Incidenti_Stati_StatoId",
                        column: x => x.StatoId,
                        principalSchema: "crm",
                        principalTable: "Stati",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Transizioni",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DaStatoId = table.Column<int>(type: "int", nullable: false),
                    AStatoId = table.Column<int>(type: "int", nullable: false),
                    Evento = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Automatica = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Transizioni", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Transizioni_Stati_AStatoId",
                        column: x => x.AStatoId,
                        principalSchema: "crm",
                        principalTable: "Stati",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Transizioni_Stati_DaStatoId",
                        column: x => x.DaStatoId,
                        principalSchema: "crm",
                        principalTable: "Stati",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Attivita",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LegacyCrmId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IncidentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Tipo = table.Column<int>(type: "int", nullable: false),
                    Direzione = table.Column<int>(type: "int", nullable: true),
                    Autore = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Data = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Oggetto = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Corpo = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Origine = table.Column<int>(type: "int", nullable: false),
                    MessageId = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    ThreadId = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Attivita", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Attivita_Incidenti_IncidentId",
                        column: x => x.IncidentId,
                        principalSchema: "crm",
                        principalTable: "Incidenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "IncidentRighe",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LegacyCrmId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IncidentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProdottoId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Nome = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Prezzo = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    AliquotaIva = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    Sconto = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Quantita = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IncidentRighe", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IncidentRighe_Incidenti_IncidentId",
                        column: x => x.IncidentId,
                        principalSchema: "crm",
                        principalTable: "Incidenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_IncidentRighe_Prodotti_ProdottoId",
                        column: x => x.ProdottoId,
                        principalSchema: "crm",
                        principalTable: "Prodotti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Offerenti",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LegacyCrmId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IncidentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Codice = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Tipo = table.Column<int>(type: "int", nullable: true),
                    Titolo = table.Column<int>(type: "int", nullable: true),
                    Diritto = table.Column<int>(type: "int", nullable: true),
                    Quota = table.Column<int>(type: "int", nullable: true),
                    Nome = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Cognome = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DataNascita = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CittaNascita = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ProvinciaNascita = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RegioneNascita = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NazioneNascita = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CodiceFiscale = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PaeseCittadinanza = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RagioneSociale = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PartitaIva = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IndirizzoResidenza = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CivicoResidenza = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ComuneResidenza = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ProvinciaResidenza = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RegioneResidenza = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CapResidenza = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NazioneResidenza = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IndirizzoDomicilio = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CivicoDomicilio = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ComuneDomicilio = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ProvinciaDomicilio = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RegioneDomicilio = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CapDomicilio = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NazioneDomicilio = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Email = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Pec = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    TelefonoFisso = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Cellulare = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AmmontareCreditoImposta = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    BaseImponibile = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    PrezzoValore = table.Column<int>(type: "int", nullable: true),
                    RichiestaAgevolazioniFiscali = table.Column<int>(type: "int", nullable: true),
                    VenditaSoggettaIva = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Offerenti", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Offerenti_Incidenti_IncidentId",
                        column: x => x.IncidentId,
                        principalSchema: "crm",
                        principalTable: "Incidenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Preistruttorie",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LegacyCrmId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IncidentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Completata = table.Column<bool>(type: "bit", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NProvvedimentoDelGiudice = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DataProvvedimentoDelGiudice = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NPermessoDiSoggiorno = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PagamentoMarcaDaBollo = table.Column<bool>(type: "bit", nullable: false),
                    VersamentoDellaCauzione = table.Column<bool>(type: "bit", nullable: false),
                    NDocumentoIdentitaConiuge = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NCodiceFiscaleConiuge = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NDocumentoIdentitaFirmatario = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NCodiceFiscaleFirmatario = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NDocumentoIdentitaOfferente = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NCodiceFiscaleOfferente = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NDocumentoPoteriOfferente = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    TipologiaDocumentoPoteriOfferente = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NRepertorioProcuraSpeciale = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DataRilascioProcuraSpeciale = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NomeNotaioProcuraSpeciale = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NProcuraSpecialeNotarileAlSottoscrittore = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NRegistrazioneProcuraSpeciale = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NRepertorioAti = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DataRilascioAti = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NomeNotaioAti = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NRegistrazioneAti = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Pec = table.Column<int>(type: "int", nullable: true),
                    FirmaDigitale = table.Column<int>(type: "int", nullable: true),
                    SpidCie = table.Column<int>(type: "int", nullable: true),
                    RichiestaAgevolazioniFiscali = table.Column<int>(type: "int", nullable: true),
                    AmmontareCreditoImposta = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    PercentualeAcquistoOfferente = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    PrezzoAggiudicazione = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    VenditaSoggettaIva = table.Column<int>(type: "int", nullable: true),
                    AgevolazioniPrimaCasa = table.Column<int>(type: "int", nullable: true),
                    PrezzoValore = table.Column<int>(type: "int", nullable: true),
                    BaseImponibile = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    DataBonifico = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IbanBeneficiario = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IbanRestituzioneCauzione = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IbanVersamentoCauzione = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ImportoCauzione = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    NumeroCro = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PrezzoOfferto = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    RiferimentiVersamento = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    TerminePagamentoSaldo = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TipoCartaCredito = table.Column<int>(type: "int", nullable: true),
                    TipoDepositoCauzione = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Preistruttorie", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Preistruttorie_Incidenti_IncidentId",
                        column: x => x.IncidentId,
                        principalSchema: "crm",
                        principalTable: "Incidenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AttivitaAllegati",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AttivitaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NomeFile = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    Mime = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Percorso = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Dimensione = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttivitaAllegati", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AttivitaAllegati_Attivita_AttivitaId",
                        column: x => x.AttivitaId,
                        principalSchema: "crm",
                        principalTable: "Attivita",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                schema: "crm",
                table: "Stati",
                columns: new[] { "Id", "Codice", "Finale", "Nome" },
                values: new object[,]
                {
                    { 1, "Creata", false, "Creata" },
                    { 2, "InAttesaAttivazione", false, "In attesa di attivazione" },
                    { 3, "InAcquisizioneDati", false, "In acquisizione dati" },
                    { 4, "InLavorazione", false, "Pratica in lavorazione" },
                    { 5, "LavorazioneIniziata", false, "Lavorazione iniziata" },
                    { 6, "Completata", true, "Completata" },
                    { 7, "Annullata", true, "Annullata" }
                });

            migrationBuilder.InsertData(
                schema: "crm",
                table: "Transizioni",
                columns: new[] { "Id", "AStatoId", "Automatica", "DaStatoId", "Evento" },
                values: new object[,]
                {
                    { 1, 2, true, 1, "PraticaCreata" },
                    { 2, 3, true, 2, "AttivazioneCompletata" },
                    { 3, 4, true, 3, "PreistruttoriaCompletata" },
                    { 4, 5, false, 4, "LavorazioneIniziata" },
                    { 5, 6, false, 5, "Completata" },
                    { 6, 7, false, 1, "Annullata" },
                    { 7, 7, false, 2, "Annullata" },
                    { 8, 7, false, 3, "Annullata" },
                    { 9, 7, false, 4, "Annullata" },
                    { 10, 7, false, 5, "Annullata" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Attivita_IncidentId_Data",
                schema: "crm",
                table: "Attivita",
                columns: new[] { "IncidentId", "Data" });

            migrationBuilder.CreateIndex(
                name: "IX_Attivita_LegacyCrmId",
                schema: "crm",
                table: "Attivita",
                column: "LegacyCrmId",
                unique: true,
                filter: "[LegacyCrmId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Attivita_MessageId",
                schema: "crm",
                table: "Attivita",
                column: "MessageId");

            migrationBuilder.CreateIndex(
                name: "IX_AttivitaAllegati_AttivitaId",
                schema: "crm",
                table: "AttivitaAllegati",
                column: "AttivitaId");

            migrationBuilder.CreateIndex(
                name: "IX_Contatti_AnagraficaGlobalId",
                schema: "crm",
                table: "Contatti",
                column: "AnagraficaGlobalId");

            migrationBuilder.CreateIndex(
                name: "IX_Contatti_Email",
                schema: "crm",
                table: "Contatti",
                column: "Email");

            migrationBuilder.CreateIndex(
                name: "IX_Contatti_LegacyCrmId",
                schema: "crm",
                table: "Contatti",
                column: "LegacyCrmId",
                unique: true,
                filter: "[LegacyCrmId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Incidenti_ContattoId",
                schema: "crm",
                table: "Incidenti",
                column: "ContattoId");

            migrationBuilder.CreateIndex(
                name: "IX_Incidenti_DocuSignEnvelopeId",
                schema: "crm",
                table: "Incidenti",
                column: "DocuSignEnvelopeId");

            migrationBuilder.CreateIndex(
                name: "IX_Incidenti_LegacyCrmId",
                schema: "crm",
                table: "Incidenti",
                column: "LegacyCrmId",
                unique: true,
                filter: "[LegacyCrmId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Incidenti_Numero",
                schema: "crm",
                table: "Incidenti",
                column: "Numero",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Incidenti_StatoId",
                schema: "crm",
                table: "Incidenti",
                column: "StatoId");

            migrationBuilder.CreateIndex(
                name: "IX_IncidentRighe_IncidentId",
                schema: "crm",
                table: "IncidentRighe",
                column: "IncidentId");

            migrationBuilder.CreateIndex(
                name: "IX_IncidentRighe_LegacyCrmId",
                schema: "crm",
                table: "IncidentRighe",
                column: "LegacyCrmId",
                unique: true,
                filter: "[LegacyCrmId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_IncidentRighe_ProdottoId",
                schema: "crm",
                table: "IncidentRighe",
                column: "ProdottoId");

            migrationBuilder.CreateIndex(
                name: "IX_Offerenti_IncidentId",
                schema: "crm",
                table: "Offerenti",
                column: "IncidentId");

            migrationBuilder.CreateIndex(
                name: "IX_Offerenti_LegacyCrmId",
                schema: "crm",
                table: "Offerenti",
                column: "LegacyCrmId",
                unique: true,
                filter: "[LegacyCrmId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Preistruttorie_IncidentId",
                schema: "crm",
                table: "Preistruttorie",
                column: "IncidentId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Preistruttorie_LegacyCrmId",
                schema: "crm",
                table: "Preistruttorie",
                column: "LegacyCrmId",
                unique: true,
                filter: "[LegacyCrmId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Prodotti_LegacyCrmId",
                schema: "crm",
                table: "Prodotti",
                column: "LegacyCrmId",
                unique: true,
                filter: "[LegacyCrmId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Stati_Codice",
                schema: "crm",
                table: "Stati",
                column: "Codice",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Transizioni_AStatoId",
                schema: "crm",
                table: "Transizioni",
                column: "AStatoId");

            migrationBuilder.CreateIndex(
                name: "IX_Transizioni_DaStatoId_Evento",
                schema: "crm",
                table: "Transizioni",
                columns: new[] { "DaStatoId", "Evento" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AttivitaAllegati",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "IncidentRighe",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "Offerenti",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "Preistruttorie",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "Transizioni",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "Attivita",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "Prodotti",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "Incidenti",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "Contatti",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "Stati",
                schema: "crm");

            migrationBuilder.DropSequence(
                name: "NumeroIncident",
                schema: "crm");
        }
    }
}

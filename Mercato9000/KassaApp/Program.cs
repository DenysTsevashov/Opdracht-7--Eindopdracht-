using WinkelDomein;
using BetaalSysteemMock;
using System.Globalization;

namespace KassaApp;

enum LaatsteActie { Geen, Scan, Verwijder }

public class Program
{
    private static Kassa _kassa = null!;
    private static KlantschermWeergave _klantscherm = null!;

    // De solutionmap: vanuit bin/Debug/net10.0 vier niveaus omhoog.
    private static readonly string SolutionPad =
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
    private static readonly string DataPad = Path.Combine(SolutionPad, "data");
    private static readonly string KlantschermPad = Path.Combine(SolutionPad, "klantscherm");
    private static readonly string ProductenCsv = Path.Combine(DataPad, "producten.csv");
    private static readonly string GewichtsartikelenCsv =
    Path.Combine(DataPad, "gewichtsartikelen.csv");

    private const string WinkelNaam = "Mercato 9000";
    private const string WinkelAdres = "Henleykaai 84, 9000 Gent";
    private const string Ondernemingsnummer = "0123.456.789";

    private static LaatsteActie _laatsteActie = LaatsteActie.Geen;
    private static string? _laatsteBarcode;

    public static void Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Console.Title = $"Kassa — {WinkelNaam}";

        Initialiseer();

        // De kassa stopt als het venster gesloten wordt (of als de invoer eindigt).
        // Geparkeerde tickets staan enkel in het geheugen en gaan dan verloren.
        while (true)
        {
            if (_kassa.HuidigTicket == null || _kassa.HuidigTicket.Status != TicketStatus.Open)
            {
                _kassa.StartNieuwTicket();
                _laatsteActie = LaatsteActie.Geen;
                _laatsteBarcode = null;
            }

            WerkKlantschermBij();
            ToonTicketEnMenu();

            string? invoer = LeesInvoer("> ");
            if (invoer == null) break;          // einde van de invoer
            if (invoer.Length == 0) continue;

            string invoerUpper = invoer.ToUpper();

            try
            {
                switch (invoerUpper)
                {
                    case "K":  VerwerkKaartBetaling(); break;
                    case "C":  VerwerkCashBetaling(); break;
                    case "A":  VerwerkAfbreken(); break;
                    case "Z":  VerwerkUndo(); break;
                    case "P":  VerwerkParkeren(); break;
                    case "H":  VerwerkHervatten(); break;
                    case "D":  VerwerkVerwijderen(); break;
                    case "?":  ToonHelp(); break;
                    default:
                        if (invoer.Contains('*'))
                            VerwerkAantalEnBarcode(invoer);
                        else if (int.TryParse(invoer, out int aantal) && aantal > 0)
                            VerwerkAantal(aantal);
                        else
                            VerwerkScan(invoer, 1);
                        break;
                }
            }
            catch (InvalidOperationException ex) { ToonFout(ex.Message); }
            catch (ArgumentException ex) { ToonFout(ex.Message); }
        }
    }

    // ─── Opstarten en prijzen laden ──────────────────────────────

    private static void Initialiseer()
    {
        IBetaalTerminal terminal = new MockBetaalTerminal();

        // producten.csv werd vooraf uit de databank geëxporteerd.
        var lader = new ProductCsvLader(ProductenCsv);
        var producten = lader.LaadProducten();
        // Lees de barcodes van producten die per kilogram verkocht worden.
        if (File.Exists(GewichtsartikelenCsv))
        {
            foreach (string barcode in File.ReadAllLines(GewichtsartikelenCsv)
                 .Select(regel => regel.Trim())
                 .Where(regel => regel.Length > 0))
            {
                if (producten.TryGetValue(barcode, out Product? product))
                {
                    producten[barcode] = new Product(
                        product.Barcode,
                        product.Naam,
                        product.Prijs,
                        product.BtwPercentage,
                        true);
                }
                else
                {
                    ToonFout($"Gewichtsartikel '{barcode}' staat niet in producten.csv.");
                }
            }
        }
        else
        {
            ToonFout($"Bestand '{GewichtsartikelenCsv}' niet gevonden.");
        }
        foreach (string melding in lader.Meldingen.Take(5))
            ToonFout(melding);
        if (lader.Meldingen.Count > 5)
            ToonFout($"... en nog {lader.Meldingen.Count - 5} meldingen bij het inlezen.");
        if (producten.Count == 0)
            ToonFout($"Geen producten ingeladen uit {ProductenCsv}: de kassa start zonder producten.");
        else
            Console.WriteLine($"{producten.Count} producten ingeladen uit {Path.GetFileName(ProductenCsv)}.");

        _kassa = new Kassa(producten, terminal, WinkelNaam, WinkelAdres, Ondernemingsnummer);
        _klantscherm = new KlantschermWeergave(KlantschermPad, WinkelNaam);
    }

    // ─── Weergave ────────────────────────────────────────────────

    private static void WerkKlantschermBij()
    {
        Kassaticket ticket = _kassa.HuidigTicket!;
        _klantscherm.ToonTicket(_kassa.BerekenRegels(ticket), ticket.LaatsteBarcode, ticket.BerekenTotaal());
    }

    private static void ToonTicketEnMenu()
    {
        Console.WriteLine();

        if (_kassa.HuidigTicket != null && _kassa.HuidigTicket.Status == TicketStatus.Open)
            Console.WriteLine(_kassa.GenereerTicketTekst());

        if (_kassa.GeparkeerdeTickets.Count > 0)
        {
            Console.ForegroundColor = ConsoleColor.Cyan;
            string tijdstippen = string.Join(", ", _kassa.GeparkeerdeTickets.Select(t => $"{t.GeparkeerdOp:HH:mm:ss}"));
            Console.WriteLine($"  [{_kassa.GeparkeerdeTickets.Count} geparkeerd: {tijdstippen}]");
            Console.ResetColor();
        }

        Console.ForegroundColor = ConsoleColor.DarkGray;
        Console.WriteLine($"  {_kassa.Producten.Count} producten in het assortiment");
        Console.WriteLine("  <barcode> = scan product | gewichtsartikel vraagt gewicht in kg");
Console.WriteLine("  <aantal>*<barcode> = meerdere stuks van een gewoon product");
        Console.WriteLine("  [aantal]<Enter> = extra aantal van laatste product");
        Console.WriteLine("  [D]<Enter> = verwijderen | [Z]<Enter> = undo-laatste");
        Console.WriteLine("  [K]<Enter> = betalen met Kaart | [C]<Enter> = betaald met Cash");
        Console.WriteLine("  [P]<Enter> = parkeren | [H]<Enter> = hervatten | [A]<Enter> = afbreken");
        Console.WriteLine("  [?]<Enter> = help");
        Console.ResetColor();
    }

    // ─── Kassahandelingen ────────────────────────────────────────


private static void VerwerkScan(string barcode, int aantal)
{
    Product? product = _kassa.ZoekOpBarcode(barcode);

    if (product == null)
    {
        _kassa.ScanProduct(barcode, aantal);
        return;
    }

    if (product.IsGewichtsartikel)
    {
        if (aantal != 1)
            throw new InvalidOperationException(
                "Gebruik voor een gewichtsartikel de barcode en voer daarna het gewicht in.");

        string invoer = LeesInvoer("  Gewicht in kg (bv. 1,5): ") ?? "";

        if (!decimal.TryParse(
                invoer,
                NumberStyles.Number,
                CultureInfo.GetCultureInfo("nl-BE"),
                out decimal gewicht) || gewicht <= 0)
        {
            ToonFout("Ongeldig gewicht. Voer een positief gewicht in kg in.");
            return;
        }

        _kassa.ScanProduct(barcode, gewicht);
    }
    else
    {
        _kassa.ScanProduct(barcode, aantal);
    }

    _laatsteActie = LaatsteActie.Scan;
    _laatsteBarcode = barcode;
}


    private static void VerwerkAantalEnBarcode(string invoer)
{
    string[] delen = invoer.Split('*');

    if (delen.Length != 2 ||
        !int.TryParse(delen[0], out int aantal) ||
        aantal <= 0 ||
        string.IsNullOrWhiteSpace(delen[1]))
    {
        ToonFout("Ongeldig formaat. Gebruik: aantal*barcode (bv. 3*2100017064397).");
        return;
    }

    string barcode = delen[1].Trim();

    VerwerkScan(barcode, aantal);
}

    private static void VerwerkAantal(int aantal)
    {
        if (_laatsteActie == LaatsteActie.Geen || _laatsteBarcode == null)
        {
            ToonFout("Geen recente actie. Scan eerst een product.");
            return;
        }

        if (_laatsteActie == LaatsteActie.Scan)
            _kassa.ScanProduct(_laatsteBarcode, aantal);
        else
            _kassa.VerwijderProduct(_laatsteBarcode, aantal);
    }

private static void VerwerkVerwijderen()
{
    string barcode = LeesInvoer("  Barcode: ") ?? "";

    if (string.IsNullOrEmpty(barcode))
    {
        ToonFout("Geen barcode ingevoerd.");
        return;
    }

    Product? product = _kassa.ZoekOpBarcode(barcode);

    if (product == null)
    {
        _kassa.VerwijderProduct(barcode, 1);
        return;
    }

    if (product.IsGewichtsartikel)
    {
        string invoer = LeesInvoer("  Te verwijderen gewicht in kg (bv. 0,5): ") ?? "";

        if (!decimal.TryParse(
                invoer,
                NumberStyles.Number,
                CultureInfo.GetCultureInfo("nl-BE"),
                out decimal gewicht) || gewicht <= 0)
        {
            ToonFout("Ongeldig gewicht. Voer een positief gewicht in kg in.");
            return;
        }

        _kassa.VerwijderProduct(barcode, gewicht);
    }
    else
    {
        _kassa.VerwijderProduct(barcode, 1);
    }

    _laatsteActie = LaatsteActie.Verwijder;
    _laatsteBarcode = barcode;
}

    private static void VerwerkUndo()
    {
        _kassa.UndoLaatsteActie();
        _laatsteActie = LaatsteActie.Geen;
        _laatsteBarcode = null;
    }

    private static void VerwerkKaartBetaling()
    {
        if (_kassa.HuidigTicket!.IsLeeg)
            throw new InvalidOperationException("Kan een leeg ticket niet afrekenen.");

        decimal totaal = _kassa.TeBetalen();

        Console.WriteLine();
        ToonKader("BETAALTERMINAL", $"Bedrag: € {Afronding.OpCent(totaal),8:N2}", "Bied uw kaart aan...");

        BetaalResultaat? resultaat = _kassa.BetaalMetKaart();

        if (resultaat == null)
        {
            ToonFout("✗ Betaling geweigerd.");
            return;
        }

        ToonBetaalSucces(resultaat);
    }

    private static void VerwerkCashBetaling()
    {
        BetaalResultaat resultaat = _kassa.BetaalContant();
        ToonBetaalSucces(resultaat);
    }

    private static void ToonBetaalSucces(BetaalResultaat resultaat)
    {
        Console.WriteLine();
        Console.WriteLine(_kassa.GenereerTicketTekst(resultaat.Ticket));

        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine($"  ✓ Betaling ontvangen — € {Afronding.OpCent(resultaat.Betaling.Bedrag):N2}");
        Console.ResetColor();
        Console.WriteLine();
    }

    private static void VerwerkAfbreken()
    {
        _kassa.Annuleer();
    }

    private static void VerwerkParkeren()
    {
        _kassa.Parkeer();
    }

    private static void VerwerkHervatten()
    {
        var geparkeerd = _kassa.GeparkeerdeTickets;
        if (geparkeerd.Count == 0)
        {
            ToonFout("Er zijn geen geparkeerde tickets.");
            return;
        }

        // Het tijdstip van parkeren identificeert het ticket voor de kassabediende.
        Console.WriteLine("  Geparkeerde tickets:");
        for (int i = 0; i < geparkeerd.Count; i++)
        {
            Kassaticket t = geparkeerd[i];
            Console.WriteLine($"    {i + 1}. geparkeerd om {t.GeparkeerdOp:HH:mm:ss} " +
                $"({t.AantalStuks} stuks, € {Afronding.OpCent(t.BerekenTotaal()):N2})");
        }

        string keuze = LeesInvoer("  Keuze: ") ?? "";
        if (!int.TryParse(keuze, out int index) || index < 1 || index > geparkeerd.Count)
        {
            ToonFout("Ongeldige keuze.");
            return;
        }

        // Staan er al producten op het huidige ticket, dan wordt dat eerst geparkeerd.
        if (_kassa.HuidigTicket != null && _kassa.HuidigTicket.Status == TicketStatus.Open && !_kassa.HuidigTicket.IsLeeg)
            _kassa.Parkeer();

        _kassa.Hervat(index - 1);
        _laatsteActie = LaatsteActie.Geen;
        _laatsteBarcode = null;
    }

    private static void ToonHelp()
{
    Console.WriteLine();
    Console.WriteLine("========== HELP - MERCATO 9000 ==========");
    Console.WriteLine();

    Console.WriteLine("Barcode       = Scan een product");
    Console.WriteLine("3*barcode     = Scan 3 stuks van hetzelfde product");
    Console.WriteLine("Aantal        = Voer extra aantal in");
    Console.WriteLine("D             = Verwijder een product");
    Console.WriteLine("Z             = Maak laatste actie ongedaan");
    Console.WriteLine("K             = Betaal met kaart");
    Console.WriteLine("C             = Betaal met cash");
    Console.WriteLine("P             = Parkeer het huidige ticket");
    Console.WriteLine("H             = Hervat een geparkeerd ticket");
    Console.WriteLine("A             = Annuleer het huidige ticket");
    Console.WriteLine("?             = Toon dit helpscherm");
    Console.WriteLine("Gewicht       = Voer het gewicht in kg in bij een gewichtsartikel");

    Console.WriteLine();
    Console.WriteLine("=========================================");
    Console.WriteLine();
}

    // ─── Console-hulp ────────────────────────────────────────────

    /// <summary>Leest één regel invoer; null als de invoer beëindigd is.</summary>
    private static string? LeesInvoer(string prompt)
    {
        Console.Write(prompt);
        Console.ForegroundColor = ConsoleColor.Yellow;
        string? invoer = Console.ReadLine()?.Trim();
        Console.ResetColor();
        return invoer;
    }

    /// <summary>
    /// Tekent een kader rond de regels. Elke regel wordt aangevuld tot dezelfde
    /// breedte, zodat de rechterrand altijd aansluit, ongeacht het bedrag.
    /// </summary>
    private static void ToonKader(params string[] regels)
    {
        int breedte = regels.Max(r => r.Length) + 4;
        Console.WriteLine($"  ┌{new string('─', breedte)}┐");
        foreach (string regel in regels)
            Console.WriteLine($"  │  {regel.PadRight(breedte - 2)}│");
        Console.WriteLine($"  └{new string('─', breedte)}┘");
    }

    private static void ToonFout(string bericht)
    {
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine($"  {bericht}");
        Console.ResetColor();
    }
}

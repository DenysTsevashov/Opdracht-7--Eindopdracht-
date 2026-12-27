using System.Globalization;
using System.Text;

namespace WinkelDomein;

public enum TicketStatus
{
    Open,
    Betaald,
    Geannuleerd,
    Geparkeerd
}

public class Kassaticket
{
    private const int Breedte = 52;

    private string? _definitiefNummer;
    private DateTime? _definitiefTijdstip;

    public string Nummer => _definitiefNummer ?? MaakNummer(DateTime.Now);
    public DateTime Tijdstip => _definitiefTijdstip ?? DateTime.Now;
    public TicketStatus Status { get; private set; }

    /// <summary>
    /// Tijdstip waarop het ticket (het laatst) geparkeerd werd. Zolang een ticket
    /// geparkeerd staat, identificeert dit tijdstip het in de lijst van geparkeerde tickets.
    /// </summary>
    public DateTime? GeparkeerdOp { get; private set; }
    public BetaalDetails? Betaling { get; private set; }

    private readonly List<string> _scanVolgorde = new();
    private readonly Dictionary<string, decimal> _hoeveelheden = new();
    private readonly Dictionary<string, Product> _producten = new();
    private readonly Stack<(string Barcode, decimal Aantal, bool IsVerwijdering, Product Ref)> _undoStack = new();

    public Kassaticket() { Status = TicketStatus.Open; }

    public bool IsLeeg => _hoeveelheden.Count == 0 ||
                           _hoeveelheden.Values.All(h => h <= 0);
    public int AantalRegels => _hoeveelheden.Count(kv => kv.Value > 0);
   public decimal AantalStuks => _hoeveelheden.Values.Where(h => h > 0).Sum();
    /// <summary>Barcode van de regel die het laatst gewijzigd werd (onderaan het ticket).</summary>
    public string? LaatsteBarcode => _scanVolgorde.Count > 0 ? _scanVolgorde[^1] : null;

    // ─── Scannen ─────────────────────────────────────────────────

    /// <summary>
    /// Scant een product. Staat het product al op het ticket, dan wordt de
    /// hoeveelheid opgeteld en blijft de prijs van de eerste scan gelden.
    /// </summary>
    public void Scan(Product product, decimal aantal)
    {
        VereisStatus(TicketStatus.Open);
        if (aantal <= 0)
            throw new ArgumentException("Aantal moet positief zijn.", nameof(aantal));

        string bc = product.Barcode;
        if (_producten.ContainsKey(bc))
        {
            _scanVolgorde.Remove(bc);
            _scanVolgorde.Add(bc);
            _hoeveelheden[bc] += aantal;
        }
        else
        {
            _producten[bc] = product;
            _scanVolgorde.Add(bc);
            _hoeveelheden[bc] = aantal;
        }
        _undoStack.Push((bc, aantal, false, _producten[bc]));
    }

    // ─── Verwijderen ─────────────────────────────────────────────

    public void Verwijder(string barcode, decimal aantal)
    {
        VereisStatus(TicketStatus.Open);
        if (aantal <= 0)
            throw new ArgumentException("Aantal moet positief zijn.", nameof(aantal));
        if (!_hoeveelheden.ContainsKey(barcode) || _hoeveelheden[barcode] <= 0)
            throw new InvalidOperationException($"Product '{barcode}' staat niet op het ticket.");

        decimal huidig = _hoeveelheden[barcode];
        if (aantal > huidig)
            throw new InvalidOperationException(
                $"Kan {aantal} niet verwijderen, er staan er maar {huidig} op het ticket.");

        Product product = _producten[barcode];
        _hoeveelheden[barcode] -= aantal;
        if (_hoeveelheden[barcode] <= 0)
        {
            _hoeveelheden.Remove(barcode);
            _producten.Remove(barcode);
            _scanVolgorde.Remove(barcode);
        }
        _undoStack.Push((barcode, aantal, true, product));
    }

    // ─── Undo ────────────────────────────────────────────────────

    public (string ProductNaam, decimal Aantal, bool WasVerwijdering) UndoLaatsteActie()
    {
        VereisStatus(TicketStatus.Open);
        if (_undoStack.Count == 0)
            throw new InvalidOperationException("Niets om ongedaan te maken.");

        var (bc, aantal, isVerwijdering, product) = _undoStack.Pop();

        if (isVerwijdering)
        {
            if (!_producten.ContainsKey(bc))
            {
                _producten[bc] = product;
                _scanVolgorde.Add(bc);
                _hoeveelheden[bc] = 0;
            }
            _hoeveelheden[bc] += aantal;
        }
        else
        {
            _hoeveelheden[bc] -= aantal;
            if (_hoeveelheden[bc] <= 0)
            {
                _hoeveelheden.Remove(bc);
                _producten.Remove(bc);
                _scanVolgorde.Remove(bc);
            }
        }
        return (product.Naam, aantal, isVerwijdering);
    }

    // ─── Status ──────────────────────────────────────────────────

    public void MarkeerBetaald(BetaalDetails betaling)
    {
        VereisStatus(TicketStatus.Open);
        if (IsLeeg) throw new InvalidOperationException("Kan een leeg ticket niet afronden.");
        Betaling = betaling;
        Status = TicketStatus.Betaald;
        Finaliseer();
    }

    public void Annuleer()
    {
        if (Status != TicketStatus.Open)
            throw new InvalidOperationException($"Ticket is {Status.ToString().ToLower()}.");
        Status = TicketStatus.Geannuleerd;
        Finaliseer();
    }

    public void Parkeer()
    {
        VereisStatus(TicketStatus.Open);
        if (IsLeeg) throw new InvalidOperationException("Kan een leeg ticket niet parkeren.");
        Status = TicketStatus.Geparkeerd;
        GeparkeerdOp = DateTime.Now;
    }

    public void Hervat()
    {
        VereisStatus(TicketStatus.Geparkeerd);
        Status = TicketStatus.Open;
        GeparkeerdOp = null;
    }

    private void Finaliseer()
    {
        _definitiefTijdstip = DateTime.Now;
        _definitiefNummer = MaakNummer(_definitiefTijdstip.Value);
    }

    // ─── Berekeningen ────────────────────────────────────────────

   public decimal HoeveelheidVan(string barcode)
    => _hoeveelheden.TryGetValue(barcode, out decimal h) ? h : 0;

    public List<TicketRegel> BerekenRegels()
    {
        var regels = new List<TicketRegel>();
        foreach (string bc in _scanVolgorde)
        {
            if (!_hoeveelheden.ContainsKey(bc) || _hoeveelheden[bc] <= 0) continue;
            regels.Add(new TicketRegel(_producten[bc], _hoeveelheden[bc]));
        }
        return regels;
    }

    /// <summary>Per btw-tarief het totaal, de maatstaf van heffing en het btw-bedrag, van laag naar hoog tarief.</summary>
    public List<BtwRegel> BerekenBtw()
        => BerekenRegels()
            .GroupBy(r => r.BtwPercentage)
            .OrderBy(g => g.Key)
            .Select(g => new BtwRegel(g.Key, g.Sum(r => r.LijnTotaalIncl)))
            .ToList();

    /// <summary>Het totaal inclusief btw: de som van de regels (die al op de cent liggen).</summary>
    public decimal BerekenTotaal()
        => BerekenRegels().Sum(r => r.LijnTotaalIncl);

    // ─── Ticket generatie ────────────────────────────────────────

    /// <summary>Het unieke ticketnummer: het tijdstip tot op de milliseconde, bv. 2026.11.23.09.45.15.123.</summary>
    public static string MaakNummer(DateTime tijdstip)
        => tijdstip.ToString("yyyy.MM.dd.HH.mm.ss.fff", CultureInfo.InvariantCulture);

    public string GenereerTicketTekst(
        string winkelNaam, string winkelAdres, string ondernemingsnummer)
    {
        var sb = new StringBuilder();
        var regels = BerekenRegels();
        string dubbel = new('=', Breedte);
        string enkel = new('-', Breedte);

        sb.AppendLine(dubbel);
        sb.AppendLine(Centreer(winkelNaam));
        sb.AppendLine(Centreer(winkelAdres));
        sb.AppendLine(Centreer($"Ondernemingsnr. {ondernemingsnummer}"));
        sb.AppendLine(dubbel);
        sb.AppendLine($"  Ticket: {Nummer}");
        sb.AppendLine($"  Datum:  {Tijdstip:dd-MM-yyyy}   Tijd: {Tijdstip:HH:mm:ss}");
        sb.AppendLine(enkel);

        if (regels.Count == 0)
        {
            sb.AppendLine("  (leeg)");
            sb.AppendLine(dubbel);
            return sb.ToString();
        }

     // Eén regel per product: aantal of gewicht, omschrijving,
// prijs per eenheid, lijntotaal en btw-tarief.
sb.AppendLine($"  {"Ant",7} {"Omschrijving",-24} {"Prijs",7} {"Totaal",8} {"Btw",4}");
sb.AppendLine($"  {"",7} (in euro, incl. btw)");

foreach (var r in regels)
{
    string hoeveelheid = r.Product.IsGewichtsartikel
        ? $"{r.Aantal:0.###} kg"
        : $"{r.Aantal:0} st.";

    string prijsEenheid = r.Product.IsGewichtsartikel
        ? $"{Getal(r.Product.PrijsInclBtw)}/kg"
        : Getal(r.Product.PrijsInclBtw);

    sb.AppendLine($"  {hoeveelheid,7} {Inkorten(r.Product.Naam, 24),-24} {prijsEenheid,7} {Getal(r.LijnTotaalIncl),8} {r.BtwPercentage,3:0.##}%");
}
        sb.AppendLine(enkel);
        sb.AppendLine($"  {"Tarief",6}  {"Maatstaf",13}  {"Btw",11}  {"Totaal",11}");
        foreach (var b in BerekenBtw())
            sb.AppendLine($"  {b.Percentage,4:0.##} %  {Euro(b.Maatstaf),13}  {Euro(b.BtwBedrag),11}  {Euro(b.TotaalIncl),11}");

        sb.AppendLine(enkel);
        decimal totaal = BerekenTotaal();
        sb.AppendLine(Rij("TOTAAL incl. btw", totaal));
        // Bij contante betaling wordt het totaal op 5 cent afgerond (wettelijk verplicht).
        if (Betaling == null || Betaling.Methode != "Contant")
            sb.AppendLine(Rij("Bij contante betaling", Afronding.OpVijfCent(totaal)));
        sb.AppendLine(dubbel);

        if (Betaling != null)
        {
            if (Betaling.Methode == "Contant")
            {
                decimal afronding = Betaling.Bedrag - totaal;
                if (afronding != 0)
                    sb.AppendLine(Rij("Afronding contant", afronding));
                sb.AppendLine(Rij("Contant betaald", Betaling.Bedrag));
            }
            else
            {
                sb.AppendLine($"  {Betaling.KaartType} {Betaling.KaartVariant}");
                sb.AppendLine($"  {Betaling.GemaskerdKaartnummer}");
                sb.AppendLine($"  {Betaling.Methode}");
                sb.AppendLine(Rij("Betaald met kaart", Betaling.Bedrag));
            }
            sb.AppendLine($"  Ref: {Betaling.TransactieReferentie}");
            sb.AppendLine(dubbel);
        }
        else if (Status == TicketStatus.Geannuleerd)
        {
            sb.AppendLine("  ** GEANNULEERD **");
            sb.AppendLine(dubbel);
        }

        return sb.ToString();
    }

    public IEnumerable<(Product Product, decimal Aantal)> GeefProducten()
    {
        foreach (string bc in _scanVolgorde)
            if (_hoeveelheden.ContainsKey(bc) && _hoeveelheden[bc] > 0)
                yield return (_producten[bc], _hoeveelheden[bc]);
    }

    private void VereisStatus(TicketStatus verwacht)
    {
        if (Status != verwacht)
            throw new InvalidOperationException(
                $"Ticket is {Status.ToString().ToLower()}, verwacht: {verwacht.ToString().ToLower()}.");
    }

    private static string Centreer(string tekst)
    {
        if (tekst.Length >= Breedte) return tekst;
        return new string(' ', (Breedte - tekst.Length) / 2) + tekst;
    }

    private static readonly CultureInfo NlBe = CultureInfo.GetCultureInfo("nl-BE");

    /// <summary>Een bedrag zoals het op het ticket komt: op 1 cent afgerond, met decimaalkomma.</summary>
    private static string Euro(decimal bedrag) => "€ " + Getal(bedrag);

    /// <summary>Een bedrag zonder euroteken, voor de kolommen met de productregels.</summary>
    private static string Getal(decimal bedrag) => Afronding.OpCent(bedrag).ToString("N2", NlBe);

    /// <summary>Een regel met een omschrijving links en een bedrag rechts, over de volle breedte.</summary>
    private static string Rij(string label, decimal bedrag) => $"  {label,-28}{Euro(bedrag),22}";

    /// <summary>
    /// Kort een omschrijving in tot <paramref name="max"/> tekens, zodat elk product op
    /// één regel van het ticket past. Het klantenscherm toont de volledige omschrijving.
    /// </summary>
    private static string Inkorten(string tekst, int max)
        => tekst.Length <= max ? tekst : tekst[..(max - 1)] + "…";
}

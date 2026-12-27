namespace WinkelDomein;

public class BetaalResultaat
{
    public BetaalDetails Betaling { get; }
    public Kassaticket Ticket { get; }

    public BetaalResultaat(BetaalDetails betaling, Kassaticket ticket)
    {
        Betaling = betaling;
        Ticket = ticket;
    }
}

public class Kassa
{
    private readonly Dictionary<string, Product> _producten;
    private readonly IBetaalTerminal _betaalTerminal;

    private readonly string _winkelNaam;
    private readonly string _winkelAdres;
    private readonly string _ondernemingsnummer;

    private Kassaticket? _huidigTicket;
    private readonly List<Kassaticket> _geparkeerdeTickets = new();

    public Kassaticket? HuidigTicket => _huidigTicket;
    public IReadOnlyList<Kassaticket> GeparkeerdeTickets => _geparkeerdeTickets.AsReadOnly();
    public IReadOnlyDictionary<string, Product> Producten => _producten;
    public string WinkelNaam => _winkelNaam;

    public Kassa(
        Dictionary<string, Product> producten,
        IBetaalTerminal betaalTerminal,
        string winkelNaam, string winkelAdres,
        string ondernemingsnummer)
    {
        _producten = producten;
        _betaalTerminal = betaalTerminal;
        _winkelNaam = winkelNaam;
        _winkelAdres = winkelAdres;
        _ondernemingsnummer = ondernemingsnummer;
    }

    // ─── Assortiment ─────────────────────────────────────────────

    public Product? ZoekOpBarcode(string barcode)
    {
        _producten.TryGetValue(barcode, out Product? p);
        return p;
    }

    // ─── Ticket ──────────────────────────────────────────────────

    public Kassaticket StartNieuwTicket()
    {
        if (_huidigTicket != null && _huidigTicket.Status == TicketStatus.Open)
            throw new InvalidOperationException("Er is al een open ticket.");
        _huidigTicket = new Kassaticket();
        return _huidigTicket;
    }
public void ScanProduct(string barcode, int aantal)
{
    ScanProduct(barcode, (decimal)aantal);
}

public void ScanProduct(string barcode, decimal aantal)
{
    VereisOpenTicket();

    Product? product = ZoekOpBarcode(barcode);
    if (product == null)
        throw new ArgumentException($"Barcode '{barcode}' niet gevonden: het product is niet scanbaar.");

    _huidigTicket!.Scan(product, aantal);
}

 public void VerwijderProduct(string barcode, int aantal)
{
    VerwijderProduct(barcode, (decimal)aantal);
}

public void VerwijderProduct(string barcode, decimal aantal)
{
    VereisOpenTicket();

    Product? product = ZoekOpBarcode(barcode);
    if (product == null)
        throw new ArgumentException($"Barcode '{barcode}' niet gevonden: het product is niet scanbaar.");

    _huidigTicket!.Verwijder(barcode, aantal);
}

    
public (string ProductNaam, decimal Aantal, bool WasVerwijdering) UndoLaatsteActie()
{
    VereisOpenTicket();
    return _huidigTicket!.UndoLaatsteActie();
}

    public decimal TeBetalen()
    {
        VereisOpenTicket();
        return _huidigTicket!.BerekenTotaal();
    }

    public BetaalResultaat? BetaalMetKaart()
    {
        VereisOpenTicket();
        if (_huidigTicket!.IsLeeg)
            throw new InvalidOperationException("Kan een leeg ticket niet afrekenen.");

        decimal totaal = _huidigTicket.BerekenTotaal();
        string boodschap = $"{_winkelNaam} - Ticket {_huidigTicket.Nummer}";

        BetaalDetails? betaling = _betaalTerminal.VerzoekBetaling(totaal, boodschap);
        if (betaling == null)
            return null;

        return VerwerkBetaling(betaling);
    }

    public BetaalResultaat BetaalContant()
    {
        VereisOpenTicket();
        if (_huidigTicket!.IsLeeg)
            throw new InvalidOperationException("Kan een leeg ticket niet afrekenen.");

        // Bij cash wordt het totaal afgerond op 5 cent (wettelijk verplicht in België).
        decimal teBetalen = Afronding.OpVijfCent(_huidigTicket.BerekenTotaal());
        string ref_ = $"CASH-{DateTime.Now:yyyyMMdd}-{Random.Shared.Next(100000, 999999)}";
        var betaling = new BetaalDetails("Contant", "", "Contant", "", ref_, teBetalen);

        return VerwerkBetaling(betaling);
    }

    private BetaalResultaat VerwerkBetaling(BetaalDetails betaling)
    {
        _huidigTicket!.MarkeerBetaald(betaling);

        var resultaat = new BetaalResultaat(betaling, _huidigTicket);
        _huidigTicket = null;
        return resultaat;
    }

    public void Annuleer()
    {
        VereisOpenTicket();
        _huidigTicket!.Annuleer();
        _huidigTicket = null;
    }

    public void Parkeer()
    {
        VereisOpenTicket();
        _huidigTicket!.Parkeer();
        _geparkeerdeTickets.Add(_huidigTicket);
        _huidigTicket = null;
    }

    /// <summary>
    /// Maakt het geparkeerde ticket op positie <paramref name="index"/> opnieuw het huidige ticket.
    /// Een leeg open ticket wordt daarbij vervangen; een ticket met producten moet eerst geparkeerd worden.
    /// </summary>
    public Kassaticket Hervat(int index)
    {
        if (index < 0 || index >= _geparkeerdeTickets.Count)
            throw new ArgumentException("Ongeldig ticketnummer.");
        if (_huidigTicket != null && _huidigTicket.Status == TicketStatus.Open && !_huidigTicket.IsLeeg)
            throw new InvalidOperationException("Er is al een open ticket met producten: parkeer of reken het eerst af.");

        // Een leeg open ticket wordt gewoon vervangen: er valt niets te bewaren.
        Kassaticket ticket = _geparkeerdeTickets[index];
        _geparkeerdeTickets.RemoveAt(index);
        ticket.Hervat();
        _huidigTicket = ticket;
        return ticket;
    }

    public List<TicketRegel> BerekenRegels(Kassaticket ticket)
        => ticket.BerekenRegels();

    public string GenereerTicketTekst(Kassaticket ticket)
        => ticket.GenereerTicketTekst(_winkelNaam, _winkelAdres, _ondernemingsnummer);

    public string GenereerTicketTekst()
    {
        if (_huidigTicket == null)
            throw new InvalidOperationException("Geen actief ticket.");
        return GenereerTicketTekst(_huidigTicket);
    }

    private void VereisOpenTicket()
    {
        if (_huidigTicket == null || _huidigTicket.Status != TicketStatus.Open)
            throw new InvalidOperationException("Geen open ticket.");
    }

}

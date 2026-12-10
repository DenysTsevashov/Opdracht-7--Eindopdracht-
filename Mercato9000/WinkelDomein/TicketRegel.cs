namespace WinkelDomein;

/// <summary>Eén productregel op een kassaticket.</summary>
public class TicketRegel
{
    public Product Product { get; }
    public int Aantal { get; }
    public decimal BtwPercentage => Product.BtwPercentage;

    /// <summary>Aantal x de prijs per stuk inclusief btw (de prijs aan het rek, op 1 cent).</summary>
    public decimal LijnTotaalIncl => Product.PrijsInclBtw * Aantal;

    public TicketRegel(Product product, int aantal)
    {
        Product = product;
        Aantal = aantal;
    }
}

/// <summary>
/// Eén btw-tarief op een kassaticket: het totaal inclusief btw van alle regels aan dat
/// tarief, de maatstaf van heffing (dat totaal exclusief btw) en het btw-bedrag.
/// </summary>
public class BtwRegel
{
    public decimal Percentage { get; }
    public decimal TotaalIncl { get; }

    /// <summary>Het totaal exclusief btw, één keer berekend op het hele tarief en dan op 1 cent afgerond.</summary>
    public decimal Maatstaf => Afronding.OpCent(TotaalIncl / (1 + Percentage / 100m));

    /// <summary>Wat overblijft: zo tellen maatstaf en btw altijd op tot het totaal.</summary>
    public decimal BtwBedrag => TotaalIncl - Maatstaf;

    public BtwRegel(decimal percentage, decimal totaalIncl)
    {
        Percentage = percentage;
        TotaalIncl = totaalIncl;
    }
}

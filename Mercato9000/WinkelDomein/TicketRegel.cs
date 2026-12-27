
namespace WinkelDomein;

/// <summary>Eén productregel op een kassaticket.</summary>
public class TicketRegel
{
    public Product Product { get; }
    public decimal Aantal { get; }
    public decimal BtwPercentage => Product.BtwPercentage;

    public decimal LijnTotaalIncl =>
        Product.IsGewichtsartikel
            ? Afronding.OpCent(Product.Prijs * (1 + BtwPercentage / 100m) * Aantal)
            : Product.PrijsInclBtw * Aantal;

    public TicketRegel(Product product, decimal aantal)
    {
        Product = product;
        Aantal = aantal;
    }

    public string Eenheid => Product.IsGewichtsartikel ? "kg" : "st.";
}

/// <summary>Een btw-tarief op een kassaticket.</summary>
public class BtwRegel
{
    public decimal Percentage { get; }
    public decimal TotaalIncl { get; }

    public decimal Maatstaf =>
        Afronding.OpCent(TotaalIncl / (1 + Percentage / 100m));

    public decimal BtwBedrag => TotaalIncl - Maatstaf;

    public BtwRegel(decimal percentage, decimal totaalIncl)
    {
        Percentage = percentage;
        TotaalIncl = totaalIncl;
    }
}

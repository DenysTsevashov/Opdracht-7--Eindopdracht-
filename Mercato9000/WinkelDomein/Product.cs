namespace WinkelDomein;

/// <summary>
/// Een scanbaar product zoals de kassa het kent: één regel uit producten.csv.
/// Onveranderlijk: een product wordt één keer ingelezen bij het opstarten.
/// </summary>
public class Product
{
    public string Barcode { get; }
    public string Naam { get; }

    /// <summary>Eenheidsprijs exclusief btw.</summary>
    public decimal Prijs { get; }

    /// <summary>Btw-percentage, bv. 6 of 21.</summary>
    public decimal BtwPercentage { get; }

    public Product(string barcode, string naam, decimal prijs, decimal btwPercentage)
    {
        if (string.IsNullOrWhiteSpace(barcode))
            throw new ArgumentException("Barcode mag niet leeg zijn.", nameof(barcode));
        if (string.IsNullOrWhiteSpace(naam))
            throw new ArgumentException("Naam mag niet leeg zijn.", nameof(naam));
        if (prijs < 0)
            throw new ArgumentException("Prijs mag niet negatief zijn.", nameof(prijs));
        if (btwPercentage < 0 || btwPercentage > 100)
            throw new ArgumentException("Btw-percentage moet tussen 0 en 100 liggen.", nameof(btwPercentage));

        Barcode = barcode;
        Naam = naam;
        Prijs = prijs;
        BtwPercentage = btwPercentage;
    }

    /// <summary>Eenheidsprijs inclusief btw, afgerond op de cent.</summary>
    public decimal PrijsInclBtw => Afronding.OpCent(Prijs * (1 + BtwPercentage / 100m));

    public override string ToString() =>
        $"{Barcode} - {Naam} (€{Prijs:F2} excl., {BtwPercentage:0.##}% btw)";
}

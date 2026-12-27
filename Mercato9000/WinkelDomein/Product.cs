
namespace WinkelDomein;

/// <summary>
/// Een scanbaar product zoals de kassa het kent.
/// </summary>
public class Product
{
    public string Barcode { get; }
    public string Naam { get; }
    public decimal Prijs { get; }
    public decimal BtwPercentage { get; }
    public bool IsGewichtsartikel { get; }

    public Product(
        string barcode,
        string naam,
        decimal prijs,
        decimal btwPercentage,
        bool isGewichtsartikel = false)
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
        IsGewichtsartikel = isGewichtsartikel;
    }

    /// <summary>Prijs per stuk of per kilogram inclusief btw.</summary>
    public decimal PrijsInclBtw =>
        Afronding.OpCent(Prijs * (1 + BtwPercentage / 100m));

    public override string ToString() =>
        $"{Barcode} - {Naam} (€{Prijs:F2} excl., {BtwPercentage:0.##}% btw)";
}

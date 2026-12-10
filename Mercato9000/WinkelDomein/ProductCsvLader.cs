using System.Globalization;

namespace WinkelDomein;

/// <summary>
/// Leest producten.csv, de export van de scanbare producten uit de databank:
/// UTF-8, geen kopregel, één product per regel:
///     Ean;Omschrijving;BedragExclBtw;Percentage
/// Bedragen en percentages met een decimaalpunt.
/// </summary>
public class ProductCsvLader
{
    private const char Sep = ';';
    private const int VerwachtVelden = 4;
    private readonly string _pad;

    public ProductCsvLader(string pad) { _pad = pad; }

    public string Pad => _pad;

    /// <summary>Problemen bij het laatste inlezen: een ontbrekend bestand, overgeslagen of dubbele regels.</summary>
    public List<string> Meldingen { get; } = new();

    public Dictionary<string, Product> LaadProducten()
    {
        var producten = new Dictionary<string, Product>();
        Meldingen.Clear();

        if (!File.Exists(_pad))
        {
            Meldingen.Add($"Productbestand '{_pad}' niet gevonden.");
            return producten;
        }

        string[] regels;
        try { regels = File.ReadAllLines(_pad); }
        catch (IOException ex)
        {
            Meldingen.Add($"Kan producten niet lezen: {ex.Message}");
            return producten;
        }

        for (int i = 0; i < regels.Length; i++)
        {
            string regel = regels[i].Trim();
            if (string.IsNullOrEmpty(regel)) continue;
            try
            {
                var p = ParseRegel(regel);
                if (!producten.TryAdd(p.Barcode, p))
                    Meldingen.Add($"Regel {i + 1}: dubbele barcode '{p.Barcode}', tweede regel genegeerd.");
            }
            catch (FormatException ex)
            {
                Meldingen.Add($"Regel {i + 1} overgeslagen: {ex.Message}");
            }
        }
        return producten;
    }

    private static Product ParseRegel(string regel)
    {
        string[] v = regel.Split(Sep);
        if (v.Length != VerwachtVelden)
            throw new FormatException($"Verwacht {VerwachtVelden} velden, {v.Length} gevonden.");

        string barcode = v[0].Trim();
        string naam = v[1].Trim();
        if (string.IsNullOrWhiteSpace(barcode) || string.IsNullOrWhiteSpace(naam))
            throw new FormatException("Barcode en naam mogen niet leeg zijn.");

        if (!decimal.TryParse(v[2].Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out decimal prijs) || prijs < 0)
            throw new FormatException($"Ongeldige prijs: '{v[2].Trim()}'.");
        if (!decimal.TryParse(v[3].Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out decimal btw) || btw < 0 || btw > 100)
            throw new FormatException($"Ongeldig btw-percentage: '{v[3].Trim()}'.");

        return new Product(barcode, naam, prijs, btw);
    }
}

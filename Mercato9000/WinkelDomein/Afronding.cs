namespace WinkelDomein;

/// <summary>
/// Afronden van eurobedragen. Intern wordt met de niet-afgeronde bedragen
/// gerekend; afgerond wordt pas waar een bedrag op het ticket komt of betaald wordt.
/// </summary>
public static class Afronding
{
    /// <summary>
    /// Rondt af tot op 1 cent: is de 3e decimaal 0–4, dan naar beneden;
    /// is ze 5–9, dan naar boven. 2,345 wordt 2,35 en 2,344 wordt 2,34.
    /// Let op: Math.Round(bedrag, 2) zonder MidpointRounding rondt af naar het
    /// even getal ("bankiersafronding"): 2,345 wordt daar 2,34.
    /// </summary>
    public static decimal OpCent(decimal bedrag)
        => Math.Round(bedrag, 2, MidpointRounding.AwayFromZero);

    /// <summary>
    /// Afronding van het totaal bij een contante betaling, verplicht in België
    /// sinds 1 december 2019: op 0 of 5 cent. Eindigt het bedrag op 1 of 2 cent,
    /// dan naar beneden; op 3, 4, 6 of 7 naar 5; op 8 of 9 naar boven.
    /// Bedragen tot en met 5 cent worden niet afgerond.
    /// </summary>
    public static decimal OpVijfCent(decimal bedrag)
    {
        decimal opCent = OpCent(bedrag);
        if (opCent <= 0.05m) return opCent;
        return Math.Round(opCent * 20, MidpointRounding.AwayFromZero) / 20;
    }
}

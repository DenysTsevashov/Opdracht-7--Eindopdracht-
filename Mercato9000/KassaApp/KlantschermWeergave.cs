using System.Globalization;
using System.Net;
using System.Text;
using WinkelDomein;

namespace KassaApp;

/// <summary>
/// Bouwt de HTML voor het klantenscherm en schrijft die weg via KlantschermBestand.
/// Het klantenscherm toont altijd het huidige ticket (ook als het nog leeg is):
/// de producten met hun volledige omschrijving en prijzen inclusief btw, het
/// laatst gescande product in de verf, het totaal en het bedrag bij contante betaling.
/// </summary>
public class KlantschermWeergave
{
    private static readonly CultureInfo NlBe = CultureInfo.GetCultureInfo("nl-BE");

    private const string Stijl = """
        * { box-sizing: border-box; }
        body { margin: 0; height: 100vh; display: flex; flex-direction: column;
               font-family: "Segoe UI", Arial, sans-serif; background: #f4f1ea; color: #1f2933; }
        header { background: #1f4e5f; color: #fff; padding: 0.6em 1.2em; font-size: 1.6rem; font-weight: bold; }
        main { flex: 1; display: flex; flex-direction: column; padding: 1em 1.2em; overflow: hidden; }
        table { width: 100%; border-collapse: collapse; font-size: 1.3rem; }
        th { text-align: left; font-size: 0.9rem; color: #52606d; border-bottom: 2px solid #1f4e5f; padding: 0.3em 0.4em; }
        td { padding: 0.35em 0.4em; border-bottom: 1px solid #d9d4c7; vertical-align: top; }
        td.getal, th.getal { text-align: right; white-space: nowrap; }
        tr.laatste { background: #fff3c4; font-weight: bold; }
        .leeg { color: #7b8794; font-style: italic; padding: 1em 0.4em; }
        .weg { color: #7b8794; font-size: 1rem; padding-bottom: 0.4em; }
        footer { display: flex; justify-content: space-between; align-items: baseline; gap: 1em;
                 background: #1f4e5f; color: #fff; padding: 0.6em 1.2em; }
        .totaal { font-size: 2.6rem; font-weight: bold; }
        .contant { font-size: 1.2rem; }
        """;

    private const int MaxZichtbareRegels = 10;

    private readonly string _map;
    private readonly string _winkelNaam;

    public KlantschermWeergave(string map, string winkelNaam)
    {
        _map = map;
        _winkelNaam = winkelNaam;
    }

    public void ToonTicket(IReadOnlyList<TicketRegel> regels, string? laatsteBarcode, decimal totaal)
    {
        var sb = new StringBuilder();
        if (regels.Count == 0)
        {
            sb.AppendLine($"""<p class="leeg">Welkom bij {E(_winkelNaam)}. Uw aankopen verschijnen hier zodra ze gescand worden.</p>""");
        }
        else
        {
            // Nieuwste onderaan, zoals op het kassaticket; zijn er te veel, dan vallen de oudste weg.
            int verborgen = Math.Max(0, regels.Count - MaxZichtbareRegels);
            if (verborgen > 0)
                sb.AppendLine($"""<p class="weg">… en nog {verborgen} {(verborgen == 1 ? "product" : "producten")} hierboven</p>""");
            sb.AppendLine("""<table><tr><th>Aantal / gewicht</th><th>Product</th><th class="getal">Prijs per eenheid</th><th class="getal">Bedrag</th></tr>""");
            foreach (var r in regels.Skip(verborgen))
            {
                string klasse = r.Product.Barcode == laatsteBarcode ? " class=\"laatste\"" : "";
                string hoeveelheid = r.Product.IsGewichtsartikel
                    ? $"{r.Aantal:0.###} kg"
                     : $"{r.Aantal:0} ×";

                string prijsEenheid = r.Product.IsGewichtsartikel
                ? $"{Bedrag(r.Product.PrijsInclBtw)} / kg"
                : Bedrag(r.Product.PrijsInclBtw);

                sb.AppendLine($"""<tr{klasse}><td>{hoeveelheid}</td><td>{E(r.Product.Naam)}</td><td class="getal">{prijsEenheid}</td><td class="getal">{Bedrag(r.LijnTotaalIncl)}</td></tr>""");
            }
            sb.AppendLine("</table>");
        }

        string html = $"""
            <!doctype html>
            <html lang="nl">
            <head>
            <meta charset="utf-8">
            <title>Klantenscherm — {E(_winkelNaam)}</title>
            <style>{Stijl}</style>
            </head>
            <body>
            <header>{E(_winkelNaam)}</header>
            <main>
            {sb}
            </main>
            <footer>
              <span class="totaal">Totaal {Bedrag(totaal)}</span>
              <span class="contant">Bij contante betaling: {Bedrag(Afronding.OpVijfCent(totaal))}</span>
            </footer>
            </body>
            </html>
            """;
        KlantschermBestand.Schrijf(_map, html);
    }

    /// <summary>Tekst veilig in HTML zetten: "Fris &amp; Co" moet &amp;amp; worden.</summary>
    private static string E(string tekst) => WebUtility.HtmlEncode(tekst);

    /// <summary>Op 1 cent afgerond, met decimaalkomma.</summary>
    private static string Bedrag(decimal bedrag) => "€ " + Afronding.OpCent(bedrag).ToString("N2", NlBe);
}

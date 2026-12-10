using System.Text;

namespace KassaApp;

/// <summary>
/// Schrijft de HTML voor het klantenscherm naar schijf, zodat
/// klantscherm/index.html (open in de browser) ze kan tonen.
///
/// Gebruik:  KlantschermBestand.Schrijf(map, html);
///
/// Er worden twee bestanden geschreven:
///   klantscherm.html         je volledige HTML-pagina
///   klantscherm-versie.js    een teller; index.html kijkt daar een paar
///                            keer per seconde naar en laadt de pagina
///                            enkel opnieuw als de teller veranderd is.
///
/// Beide bestanden worden eerst als .tmp weggeschreven en daarna in één
/// keer vervangen, zodat de browser nooit een half geschreven pagina toont.
/// </summary>
public static class KlantschermBestand
{
    public const string HtmlBestand = "klantscherm.html";
    public const string VersieBestand = "klantscherm-versie.js";

    /// <summary>
    /// Schrijft de pagina weg. Geeft false terug als dat (na enkele pogingen)
    /// niet lukte, bv. omdat de browser het bestand net aan het lezen was.
    /// </summary>
    public static bool Schrijf(string map, string html)
    {
        try
        {
            Directory.CreateDirectory(map);
            SchrijfAtomair(Path.Combine(map, HtmlBestand), html);
            // De versie pas ná de HTML aanpassen: de browser ziet een nieuwe
            // versie dus nooit vóór de nieuwe pagina klaarstaat.
            string versie = DateTime.Now.Ticks.ToString();
            SchrijfAtomair(Path.Combine(map, VersieBestand), $"window.klantschermVersie = \"{versie}\";\n");
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static void SchrijfAtomair(string pad, string inhoud)
    {
        string tijdelijk = pad + ".tmp";
        File.WriteAllText(tijdelijk, inhoud, new UTF8Encoding(false));
        for (int poging = 1; ; poging++)
        {
            try
            {
                File.Move(tijdelijk, pad, overwrite: true);
                return;
            }
            catch (IOException) when (poging < 5)
            {
                Thread.Sleep(20); // de browser leest het bestand misschien net
            }
        }
    }
}

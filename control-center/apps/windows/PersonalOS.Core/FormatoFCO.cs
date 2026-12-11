using System.Globalization;

namespace PersonalOS.Core;

/// <summary>Cifras y fechas en español para Finanzas, Compras y Ocio (coma decimal, punto de millares), sin depender de la cultura del equipo.</summary>
public static class FormatoFCO
{
    private static readonly NumberFormatInfo Es = new()
    {
        NumberDecimalSeparator = ",",
        NumberGroupSeparator = ".",
        NumberGroupSizes = new[] { 3 },
        NegativeSign = "-",
    };

    private static readonly string[] Meses = { "ene", "feb", "mar", "abr", "may", "jun", "jul", "ago", "sep", "oct", "nov", "dic" };

    /// <summary>«82,5» / «80»: sin ceros de más y con la coma del idioma.</summary>
    public static string Numero(double v, int decimales = 1)
    {
        var patron = "#,##0" + (decimales > 0 ? "." + new string('#', decimales) : "");
        return v.ToString(patron, Es);
    }

    /// <summary>Siempre con <paramref name="n"/> decimales: «1.234,50».</summary>
    public static string Decimales(double v, int n) => v.ToString("#,##0." + new string('0', n), Es);

    /// <summary>Texto → número, aceptando la coma («82,5»). Null si no es un número.</summary>
    public static double? LeerNumero(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        var t = s.Trim().Replace(',', '.');
        return double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) && double.IsFinite(d) ? d : null;
    }

    /// <summary>«11 dic» a partir de «2026-12-11» (si no es un día, el texto tal cual).</summary>
    public static string FechaCorta(string? clave)
    {
        if (clave is null) return "";
        var p = clave.Split('-');
        if (p.Length < 3 || !int.TryParse(p[1], out var m) || m < 1 || m > 12) return clave;
        var dia = p[2].Length >= 2 ? p[2][..2] : p[2];
        return int.TryParse(dia, out var d) ? $"{d} {Meses[m - 1]}" : clave;
    }

    /// <summary>«dic 2026» a partir de «2026-12».</summary>
    public static string NombreMes(string clave)
    {
        var p = clave.Split('-');
        if (p.Length < 2 || !int.TryParse(p[1], out var n) || n < 1 || n > 12) return clave;
        return $"{Meses[n - 1]} {p[0]}";
    }
}

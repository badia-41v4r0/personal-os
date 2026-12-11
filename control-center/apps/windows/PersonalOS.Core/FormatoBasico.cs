using System.Globalization;

namespace PersonalOS.Core;

/// <summary>Textos de fechas y cifras en español para Tareas, Entrenamiento, Salud, Objetivos y Estilo de vida
/// (no dependen del idioma del equipo ni de ICU, así que dan lo mismo en cualquier sitio).</summary>
public static class FormatoBasico
{
    private static readonly string[] MesesCortos = { "ene", "feb", "mar", "abr", "may", "jun", "jul", "ago", "sep", "oct", "nov", "dic" };
    private static readonly string[] MesesLargos =
        { "enero", "febrero", "marzo", "abril", "mayo", "junio", "julio", "agosto", "septiembre", "octubre", "noviembre", "diciembre" };
    private static readonly string[] DiasCortos = { "dom", "lun", "mar", "mié", "jue", "vie", "sáb" };
    private static readonly string[] DiasLargos = { "domingo", "lunes", "martes", "miércoles", "jueves", "viernes", "sábado" };

    /// <summary>«11 dic» a partir de «2026-12-11».</summary>
    public static string FechaCorta(string? clave)
    {
        if (clave is null) return "";
        return PODate.Dia(clave) is { } d ? $"{d.Day} {MesesCortos[d.Month - 1]}" : clave;
    }

    /// <summary>«vie 11 dic».</summary>
    public static string FechaConDia(string? clave)
    {
        if (clave is null) return "";
        return PODate.Dia(clave) is { } d ? $"{DiasCortos[(int)d.DayOfWeek]} {d.Day} {MesesCortos[d.Month - 1]}" : clave;
    }

    /// <summary>«Hoy», «Mañana», «Ayer» o «Viernes 11 de diciembre».</summary>
    public static string DiaRelativo(string? clave, DateTimeOffset? ahora = null)
    {
        if (clave is null) return "";
        if (PODate.Dia(clave) is not { } d) return clave;
        var hoy = ahora ?? DateTimeOffset.Now;
        if (clave == PODate.ClaveDia(hoy)) return "Hoy";
        if (clave == PODate.ClaveDia(hoy.AddDays(1))) return "Mañana";
        if (clave == PODate.ClaveDia(hoy.AddDays(-1))) return "Ayer";
        var dia = DiasLargos[(int)d.DayOfWeek];
        return $"{char.ToUpperInvariant(dia[0])}{dia[1..]} {d.Day} de {MesesLargos[d.Month - 1]}";
    }

    /// <summary>«82,5» / «80»: sin ceros de más, con la coma del español y el punto de millares desde las decenas de millar.</summary>
    public static string Numero(double v, int decimales = 1)
    {
        if (double.IsNaN(v) || double.IsInfinity(v)) return "";
        var r = Math.Round(v, decimales, MidpointRounding.AwayFromZero);
        var s = r.ToString("0." + new string('#', Math.Max(decimales, 0)), CultureInfo.InvariantCulture);
        var neg = s.StartsWith('-');
        if (neg) s = s[1..];
        var partes = s.Split('.');
        var entera = partes[0];
        if (entera.Length >= 5)
        {
            var sb = new System.Text.StringBuilder();
            for (var i = 0; i < entera.Length; i++)
            {
                if (i > 0 && (entera.Length - i) % 3 == 0) sb.Append('.');
                sb.Append(entera[i]);
            }
            entera = sb.ToString();
        }
        var res = partes.Length > 1 ? entera + "," + partes[1] : entera;
        return (neg && r != 0 ? "-" : "") + res;
    }

    /// <summary>«1830 kg».</summary>
    public static string Kg(double? v) => v is null ? "—" : $"{Numero(v.Value, 1)} kg";

    /// <summary>«60 kg × 9» o «PC × 10» (peso corporal).</summary>
    public static string Serie(double? peso, double? reps)
    {
        var r = reps is null ? "?" : Numero(reps.Value, 1);
        return peso is > 0 ? $"{Numero(peso.Value, 2)} kg × {r}" : $"PC × {r}";
    }

    /// <summary>«1:30» o «0:05».</summary>
    public static string Reloj(int segundos)
    {
        var s = Math.Max(0, segundos);
        return $"{s / 60}:{s % 60:00}";
    }

    /// <summary>«62 min» o «1 h 5 min»; null si no hay duración.</summary>
    public static string? Duracion(double? minutos)
    {
        if (minutos is not > 0) return null;
        var t = (int)Math.Round(minutos.Value, MidpointRounding.AwayFromZero);
        return t >= 60 ? $"{t / 60} h {t % 60} min" : $"{t} min";
    }

    /// <summary>Texto → número, aceptando la coma («82,5»).</summary>
    public static double? LeerNumero(string? s)
    {
        if (s is null) return null;
        var t = s.Trim().Replace(',', '.');
        return double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) && !double.IsNaN(d) && !double.IsInfinity(d) ? d : null;
    }

    /// <summary>Pone la primera letra en mayúscula.</summary>
    public static string Capital(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}

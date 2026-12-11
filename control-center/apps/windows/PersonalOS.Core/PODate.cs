using System.Globalization;

namespace PersonalOS.Core;

/// <summary>Fechas del servidor: ISO 8601 en UTC con «Z» (a veces con microsegundos) o solo el día («2026-12-10»).</summary>
public static class PODate
{
    public static DateTimeOffset? Parse(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        s = s.Trim();
        if (s.Length == 10) return Dia(s);
        // Sin zona, el servidor siempre manda UTC (AssumeUniversal).
        var estilos = DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal;
        return DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, estilos, out var d) ? d : null;
    }

    /// <summary>«AAAA-MM-DD» en la zona horaria del equipo, a las 12:00 para no caer en otro día por cambios de hora.</summary>
    public static DateTimeOffset? Dia(string s)
    {
        var partes = s.Split('-');
        if (partes.Length != 3
            || !int.TryParse(partes[0], out var y) || !int.TryParse(partes[1], out var m) || !int.TryParse(partes[2], out var d))
            return null;
        try { return new DateTimeOffset(new DateTime(y, m, d, 12, 0, 0, DateTimeKind.Local)); }
        catch (ArgumentOutOfRangeException) { return null; }
    }

    public static string ClaveDia(DateTimeOffset d)
    {
        var l = d.ToLocalTime();
        return $"{l.Year:0000}-{l.Month:00}-{l.Day:00}";
    }

    /// <summary>«hace 5 min», «hace 2 h», «ayer»…</summary>
    public static string Hace(DateTimeOffset d, DateTimeOffset? ahora = null)
    {
        var s = (int)((ahora ?? DateTimeOffset.UtcNow) - d).TotalSeconds;
        if (s < 60) return "ahora";
        if (s < 3600) return $"hace {s / 60} min";
        if (s < 86_400) return $"hace {s / 3600} h";
        if (s < 172_800) return "ayer";
        return $"hace {s / 86_400} días";
    }
}

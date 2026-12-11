namespace PersonalOS.Core;

/// <summary>Una fila del chat ya preparada para pintar.</summary>
public sealed record ChatItem(string Id, ChatItemTipo Tipo, string Texto, IReadOnlyList<string>? Pasos = null);

public enum ChatItemTipo
{
    Usuario,
    Asistente,
    /// <summary>Los pasos que dio Jarvis antes de responder («Ha mirado 3 cosas»).</summary>
    Herramientas,
    /// <summary>El mensaje del canal «encargo»: lo que devolvieron los asistentes, para que Jarvis responda.</summary>
    ResultadosEncargo,
}

/// <summary>Lógica del chat sin interfaz: filas, menciones con @.</summary>
public static class ChatLogic
{
    /// <summary>Agrupa los pasos seguidos en una sola fila y aparta el mensaje de resultados de los encargos.</summary>
    public static List<ChatItem> Construir(IEnumerable<MensajeChat> mensajes)
    {
        var salida = new List<ChatItem>();
        var pasos = new List<string>();
        var primerPaso = 0;
        void Volcar()
        {
            if (pasos.Count > 0) salida.Add(new ChatItem($"pasos-{primerPaso}", ChatItemTipo.Herramientas, "", pasos.ToList()));
            pasos.Clear();
        }
        foreach (var m in mensajes)
        {
            if (m.Rol == "tool")
            {
                if (pasos.Count == 0) primerPaso = m.Id;
                pasos.Add(m.Texto);
                continue;
            }
            Volcar();
            if (m.Rol == "user" && m.Canal == "encargo") salida.Add(new ChatItem($"m-{m.Id}", ChatItemTipo.ResultadosEncargo, m.Texto));
            else if (m.Rol == "user") salida.Add(new ChatItem($"m-{m.Id}", ChatItemTipo.Usuario, m.Texto));
            else if (m.Rol == "assistant") salida.Add(new ChatItem($"m-{m.Id}", ChatItemTipo.Asistente, m.Texto));
        }
        Volcar();
        return salida;
    }

    /// <summary>La mención a medio escribir al final del texto («@ag»), si la hay.</summary>
    public static string? MencionEnCurso(string texto)
    {
        if (texto.EndsWith(' ') || texto.EndsWith('\n')) return null;
        var i = texto.LastIndexOfAny(new[] { ' ', '\n' });
        var ultimo = texto[(i + 1)..];
        return ultimo.StartsWith('@') ? ultimo[1..].ToLowerInvariant() : null;
    }

    public static List<Subagente> Sugerencias(IEnumerable<Subagente> subagentes, string texto)
    {
        var prefijo = MencionEnCurso(texto);
        if (prefijo is null) return new();
        return subagentes.Where(s => prefijo.Length == 0
            || s.Clave.StartsWith(prefijo, StringComparison.OrdinalIgnoreCase)
            || s.Nombre.StartsWith(prefijo, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    public static string InsertarMencion(string clave, string texto)
    {
        if (MencionEnCurso(texto) is not null)
        {
            var at = texto.LastIndexOf('@');
            return texto[..at] + $"@{clave} ";
        }
        var sep = texto.Length == 0 || texto.EndsWith(' ') || texto.EndsWith('\n') ? "" : " ";
        return texto + sep + $"@{clave} ";
    }
}

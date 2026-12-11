using System.Text.Json;
using System.Text.Json.Serialization;

namespace PersonalOS.Core;

// Finanzas: los JSON son los de `/api/v1/finance/…` (backend/app/modules/finance.py). Los importes llegan como texto
// («1234.50», `money()` del servidor); aquí se aceptan también como número.

/// <summary>Un importe que el servidor manda como texto o como número.</summary>
[JsonConverter(typeof(FinImporteConverter))]
public readonly record struct FinImporte(double Valor);

public sealed class FinImporteConverter : JsonConverter<FinImporte>
{
    public override FinImporte Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Number) return new FinImporte(reader.GetDouble());
        if (reader.TokenType == JsonTokenType.String
            && double.TryParse(reader.GetString()?.Trim(), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var d))
            return new FinImporte(d);
        throw new JsonException("Importe no válido");
    }

    public override void Write(Utf8JsonWriter writer, FinImporte value, JsonSerializerOptions options) => writer.WriteNumberValue(value.Valor);
}

public sealed record FinanzasCuenta
{
    [JsonPropertyName("id")] public int Id { get; init; }
    [JsonPropertyName("name")] public string Name { get; init; } = "";
    [JsonPropertyName("kind")] public string Kind { get; init; } = "";
    [JsonPropertyName("balance")] public FinImporte? Balance { get; init; }
}

public sealed record FinanzasResumenMes
{
    [JsonPropertyName("ingresos")] public FinImporte Ingresos { get; init; }
    [JsonPropertyName("gastos")] public FinImporte Gastos { get; init; }
    [JsonPropertyName("ahorro")] public FinImporte Ahorro { get; init; }
    [JsonPropertyName("por_categoria")] public Dictionary<string, FinImporte>? PorCategoria { get; init; }
}

public sealed record FinanzasPatrimonio
{
    [JsonPropertyName("activos")] public FinImporte Activos { get; init; }
    [JsonPropertyName("pasivos")] public FinImporte Pasivos { get; init; }
    [JsonPropertyName("patrimonio")] public FinImporte Patrimonio { get; init; }
}

public sealed record FinanzasPresupuesto
{
    [JsonPropertyName("cuenta")] public string Cuenta { get; init; } = "";
    [JsonPropertyName("presupuesto")] public FinImporte Presupuesto { get; init; }
    [JsonPropertyName("gastado")] public FinImporte Gastado { get; init; }
    [JsonPropertyName("excedido")] public bool Excedido { get; init; }
}

public sealed record FinanzasConciliacion
{
    [JsonPropertyName("id")] public int Id { get; init; }
    [JsonPropertyName("cuenta")] public string Cuenta { get; init; } = "";
    [JsonPropertyName("fecha")] public string Fecha { get; init; } = "";
    [JsonPropertyName("banco")] public FinImporte Banco { get; init; }
    [JsonPropertyName("ledger")] public FinImporte Ledger { get; init; }
    [JsonPropertyName("diferencia")] public FinImporte Diferencia { get; init; }
    [JsonPropertyName("cuadra")] public bool Cuadra { get; init; }
}

public sealed record FinanzasSaldo
{
    [JsonPropertyName("name")] public string Name { get; init; } = "";
    [JsonPropertyName("balance")] public FinImporte Balance { get; init; }
}

/// <summary>`/finance/summary`: el mes en curso, el patrimonio, el presupuesto, los descuadres y lo que queda por revisar.</summary>
public sealed record FinanzasResumen
{
    [JsonPropertyName("resumen")] public FinanzasResumenMes Resumen { get; init; } = new();
    [JsonPropertyName("patrimonio")] public FinanzasPatrimonio Patrimonio { get; init; } = new();
    [JsonPropertyName("presupuesto")] public List<FinanzasPresupuesto> Presupuesto { get; init; } = new();
    [JsonPropertyName("conciliacion")] public List<FinanzasConciliacion> Conciliacion { get; init; } = new();
    [JsonPropertyName("conciliadas")] public List<FinanzasSaldo> Conciliadas { get; init; } = new();
    [JsonPropertyName("por_revisar")] public int PorRevisar { get; init; }
    [JsonPropertyName("hay_datos")] public bool HayDatos { get; init; }
}

public sealed record FinanzasLinea
{
    [JsonPropertyName("cuenta")] public string Cuenta { get; init; } = "";
    [JsonPropertyName("importe")] public FinImporte Importe { get; init; }
}

/// <summary>Un asiento del libro: un movimiento del banco o un ajuste.</summary>
public sealed record FinanzasAsiento
{
    [JsonPropertyName("id")] public int Id { get; init; }
    [JsonPropertyName("fecha")] public string Fecha { get; init; } = "";
    [JsonPropertyName("descripcion")] public string Descripcion { get; init; } = "";
    [JsonPropertyName("estado")] public string Estado { get; init; } = "";
    [JsonPropertyName("lineas")] public List<FinanzasLinea> Lineas { get; init; } = new();

    [JsonIgnore] public bool Pendiente => Estado == "pending";
    [JsonIgnore] public bool Confirmado => Estado == "posted";

    /// <summary>La línea del dinero real (banco o tarjeta); si no hay, la primera.</summary>
    [JsonIgnore]
    public FinanzasLinea? LineaDeBanco =>
        Lineas.FirstOrDefault(l => l.Cuenta.StartsWith("asset:", StringComparison.Ordinal) || l.Cuenta.StartsWith("liability:", StringComparison.Ordinal))
        ?? Lineas.FirstOrDefault();
}

public sealed record FinanzasMes
{
    [JsonPropertyName("mes")] public string Mes { get; init; } = "";
    [JsonPropertyName("ingresos")] public FinImporte Ingresos { get; init; }
    [JsonPropertyName("gastos")] public FinImporte Gastos { get; init; }
    [JsonPropertyName("bizum_recibido")] public FinImporte BizumRecibido { get; init; }
    [JsonPropertyName("bizum_enviado")] public FinImporte BizumEnviado { get; init; }

    [JsonIgnore] public double BizumNeto => BizumRecibido.Valor - BizumEnviado.Valor;
}

public sealed record FinanzasCategoriaAnual(string Nombre, double Valor);

/// <summary>`/finance/overview`: el año ya agregado.</summary>
public sealed record FinanzasAnual
{
    [JsonPropertyName("meses")] public List<FinanzasMes> Meses { get; init; } = new();
    [JsonPropertyName("categorias")] public Dictionary<string, FinImporte> Categorias { get; init; } = new();

    /// <summary>Categorías del año de más a menos gasto.</summary>
    [JsonIgnore]
    public IReadOnlyList<FinanzasCategoriaAnual> CategoriasOrdenadas =>
        Categorias.Select(k => new FinanzasCategoriaAnual(k.Key, k.Value.Valor)).OrderByDescending(c => c.Valor).ToList();
}

public sealed record FinanzasAnalisis
{
    [JsonPropertyName("texto")] public string? Texto { get; init; }
    [JsonPropertyName("fecha")] public string? Fecha { get; init; }
}

public sealed record FinanzasPlanFila
{
    [JsonPropertyName("cuenta")] public string Cuenta { get; init; } = "";
    [JsonPropertyName("media")] public FinImporte Media { get; init; }
    [JsonPropertyName("presupuesto")] public FinImporte? Presupuesto { get; init; }
    [JsonPropertyName("gastado")] public FinImporte? Gastado { get; init; }
}

public sealed record FinanzasAhorroCuenta
{
    [JsonPropertyName("cuenta")] public string Cuenta { get; init; } = "";
    [JsonPropertyName("saldo")] public FinImporte Saldo { get; init; }
    [JsonPropertyName("valorada")] public string? Valorada { get; init; }
    [JsonPropertyName("dudosa")] public bool Dudosa { get; init; }
}

public sealed record FinanzasAhorro
{
    [JsonPropertyName("cuentas")] public List<FinanzasAhorroCuenta> Cuentas { get; init; } = new();
    [JsonPropertyName("patrimonio")] public FinImporte? Patrimonio { get; init; }
}

public static class FinanzasNombre
{
    /// <summary>«expense:comida-fuera» → «Comida fuera»; «asset:revolut» → «Revolut». Sin prefijo, el nombre tal cual.</summary>
    public static string Corto(string cuenta)
    {
        var i = cuenta.IndexOf(':');
        var baseTxt = i > 0 && i < cuenta.Length - 1 ? cuenta[(i + 1)..] : cuenta;
        var limpio = baseTxt.Replace('-', ' ').Replace('_', ' ');
        if (limpio.Length == 0) return cuenta;
        return char.ToUpperInvariant(limpio[0]) + limpio[1..];
    }

    /// <summary>Cuentas a las que se puede mandar un movimiento por revisar (categorías y «otras cuentas propias»).</summary>
    public static bool EsDestino(FinanzasCuenta c) =>
        (c.Kind == "expense" || c.Kind == "income" || c.Name == "asset:otras-cuentas-propias") && !c.Name.EndsWith("sin-categorizar", StringComparison.Ordinal);
}

public static class FinanzasFormato
{
    /// <summary>«1.234,50 €».</summary>
    public static string Eur(double v) => FormatoFCO.Decimales(v, 2) + " €";
}

/// <summary>Las llamadas de Finanzas a la API.</summary>
public static class FinanzasApi
{
    public static Task<FinanzasResumen> FinanzasResumenAsync(this ApiClient c, CancellationToken ct = default) =>
        c.SendAsync<FinanzasResumen>(HttpMethod.Get, "/api/v1/finance/summary", ct: ct);

    public static Task<List<FinanzasCuenta>> FinanzasCuentasAsync(this ApiClient c, CancellationToken ct = default) =>
        c.SendAsync<List<FinanzasCuenta>>(HttpMethod.Get, "/api/v1/finance/accounts", ct: ct);

    /// <summary>Movimientos del más reciente al más antiguo; con <c>estado: "pending"</c>, solo los que faltan por revisar.</summary>
    public static Task<List<FinanzasAsiento>> FinanzasMovimientosAsync(this ApiClient c, int limite = 50, string? estado = null, CancellationToken ct = default)
    {
        var q = new List<KeyValuePair<string, string>> { new("limit", limite.ToString()) };
        if (estado is not null) q.Add(new("estado", estado));
        return c.SendAsync<List<FinanzasAsiento>>(HttpMethod.Get, "/api/v1/finance/entries", q, ct: ct);
    }

    public static Task<FinanzasAnual> FinanzasAnualAsync(this ApiClient c, CancellationToken ct = default) =>
        c.SendAsync<FinanzasAnual>(HttpMethod.Get, "/api/v1/finance/overview", ct: ct);

    public static Task<FinanzasAnalisis> FinanzasAnalisisAsync(this ApiClient c, CancellationToken ct = default) =>
        c.SendAsync<FinanzasAnalisis>(HttpMethod.Get, "/api/v1/finance/analysis", ct: ct);

    /// <summary>Pide al agente de finanzas un análisis nuevo (solo administrador). Llega después; se vuelve a leer con FinanzasAnalisisAsync.</summary>
    public static Task FinanzasPedirAnalisisAsync(this ApiClient c, CancellationToken ct = default) =>
        c.DataAsync(HttpMethod.Post, "/api/v1/finance/analysis/run", ct: ct);

    public static Task<List<FinanzasPlanFila>> FinanzasPlanAsync(this ApiClient c, CancellationToken ct = default) =>
        c.SendAsync<List<FinanzasPlanFila>>(HttpMethod.Get, "/api/v1/finance/budgets/plan", ct: ct);

    /// <summary>Fija el límite mensual de una categoría desde ese mes (<c>mes</c> es «AAAA-MM»; solo administrador).</summary>
    public static Task FinanzasFijarPresupuestoAsync(this ApiClient c, string cuenta, string mes, double importe, CancellationToken ct = default) =>
        c.DataAsync(HttpMethod.Post, "/api/v1/finance/budgets",
            body: new Dictionary<string, object?> { ["cuenta"] = cuenta, ["mes"] = mes, ["importe"] = importe }, ct: ct);

    public static Task<FinanzasAhorro> FinanzasAhorroAsync(this ApiClient c, CancellationToken ct = default) =>
        c.SendAsync<FinanzasAhorro>(HttpMethod.Get, "/api/v1/finance/savings", ct: ct);

    /// <summary>Pone una cuenta de ahorro en su valor real de hoy (solo administrador).</summary>
    public static Task FinanzasValorarAsync(this ApiClient c, string cuenta, double valor, CancellationToken ct = default) =>
        c.DataAsync(HttpMethod.Post, "/api/v1/finance/value",
            body: new Dictionary<string, object?> { ["cuenta"] = cuenta, ["valor"] = valor }, ct: ct);

    /// <summary>Crea una cuenta o categoría. <c>nombre</c> ya con prefijo («asset:fondo», «expense:mascotas»).</summary>
    public static Task FinanzasCrearCuentaAsync(this ApiClient c, string nombre, string tipo, CancellationToken ct = default) =>
        c.DataAsync(HttpMethod.Post, "/api/v1/finance/accounts",
            body: new Dictionary<string, object?> { ["name"] = nombre, ["kind"] = tipo }, ct: ct);

    public static Task FinanzasCategorizarAsync(this ApiClient c, int id, string cuenta, bool recordar, CancellationToken ct = default) =>
        c.DataAsync(HttpMethod.Post, $"/api/v1/finance/entries/{id}/categorize",
            body: new Dictionary<string, object?> { ["cuenta"] = cuenta, ["recordar"] = recordar }, ct: ct);

    public static Task FinanzasRevertirAsync(this ApiClient c, int id, CancellationToken ct = default) =>
        c.DataAsync(HttpMethod.Post, $"/api/v1/finance/entries/{id}/reverse", ct: ct);
}

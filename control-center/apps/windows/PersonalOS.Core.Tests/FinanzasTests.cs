using System.Text.Json;
using PersonalOS.Core;
using Xunit;

namespace PersonalOS.Core.Tests;

/// <summary>Finanzas: los JSON son los de `/api/v1/finance/…` (backend/app/modules/finance.py), con datos de ejemplo.</summary>
public class FinanzasTests
{
    private static T Dec<T>(string json) => JsonSerializer.Deserialize<T>(json, JsonOpts.Options)!;

    private static readonly ApiClient Cliente = new(new Uri("https://panel.example.test"), "tok");

    [Fact]
    public void Resumen()
    {
        var r = Dec<FinanzasResumen>("""
        {"resumen":{"mes":"2026-12","ingresos":"1800.00","gastos":"642.35","ahorro":"1157.65","por_categoria":{"expense:comida":"210.10"}},
         "patrimonio":{"activos":"5200.00","pasivos":"0.00","patrimonio":"5200.00"},
         "presupuesto":[{"cuenta":"expense:comida","presupuesto":"300.00","gastado":"210.10","excedido":false}],
         "conciliadas":[{"name":"asset:banco","balance":"1234.50"}],
         "conciliacion":[{"id":1,"cuenta":"asset:banco","fecha":"2026-12-01","banco":"100.00","ledger":"90.00","diferencia":"-10.00","cuadra":false}],
         "por_revisar":3,"hay_datos":true}
        """);
        Assert.Equal(642.35, r.Resumen.Gastos.Valor, 3);
        Assert.Equal(210.10, r.Resumen.PorCategoria!["expense:comida"].Valor, 3);
        Assert.False(r.Presupuesto[0].Excedido);
        Assert.Equal(1234.5, r.Conciliadas[0].Balance.Valor, 3);
        Assert.False(r.Conciliacion[0].Cuadra);
        Assert.Equal(3, r.PorRevisar);
        Assert.True(r.HayDatos);
    }

    [Fact]
    public void Importe_como_numero()
    {
        var l = Dec<FinanzasLinea>("""{"cuenta":"asset:banco","importe":-12.5,"moneda":"EUR"}""");
        Assert.Equal(-12.5, l.Importe.Valor, 3);
        Assert.Throws<JsonException>(() => Dec<FinanzasLinea>("""{"cuenta":"x","importe":"abc"}"""));
    }

    [Fact]
    public void Asientos()
    {
        var l = Dec<List<FinanzasAsiento>>("""
        [{"id":5,"fecha":"2026-12-09","descripcion":"Supermercado","estado":"posted","revierte":null,
          "lineas":[{"cuenta":"expense:comida","importe":"23.40","moneda":"EUR"},{"cuenta":"asset:banco","importe":"-23.40","moneda":"EUR"}]},
         {"id":6,"fecha":"2026-12-10","descripcion":"Pago raro","estado":"pending","revierte":null,
          "lineas":[{"cuenta":"expense:sin-categorizar","importe":"9.00","moneda":"EUR"},{"cuenta":"asset:banco","importe":"-9.00","moneda":"EUR"}]}]
        """);
        Assert.Equal("asset:banco", l[0].LineaDeBanco?.Cuenta);
        Assert.Equal(-23.4, l[0].LineaDeBanco!.Importe.Valor, 3);
        Assert.True(l[0].Confirmado);
        Assert.True(l[1].Pendiente);
    }

    [Fact]
    public void Anual_plan_y_ahorro()
    {
        var a = Dec<FinanzasAnual>("""
        {"año":"2026","meses":[{"mes":"2026-11","bizum_enviado":"10.00","bizum_recibido":"25.00","gastos":"500.00","ingresos":"1800.00"}],
         "categorias":{"comida":"210.00","ocio":"90.00"},"mayores_comercios":[],"restaurantes_y_ocio":{},"nota":"x"}
        """);
        Assert.Equal(15, a.Meses[0].BizumNeto, 3);
        Assert.Equal(new[] { "comida", "ocio" }, a.CategoriasOrdenadas.Select(c => c.Nombre));
        var p = Dec<List<FinanzasPlanFila>>("""[{"cuenta":"expense:comida","media":"200.00","presupuesto":null,"gastado":null},{"cuenta":"expense:ocio","media":"50.00","presupuesto":"60.00","gastado":"10.00"}]""");
        Assert.Null(p[0].Presupuesto);
        Assert.Equal(60, p[1].Presupuesto!.Value.Valor, 3);
        var s = Dec<FinanzasAhorro>("""{"cuentas":[{"cuenta":"asset:fondo","saldo":"100.00","valorada":null,"dudosa":true}],"patrimonio":null}""");
        Assert.True(s.Cuentas[0].Dudosa);
        Assert.Null(s.Patrimonio);
        Assert.Null(Dec<FinanzasAnalisis>("""{"texto":null,"fecha":null}""").Texto);
    }

    [Fact]
    public void Nombres_y_destinos()
    {
        Assert.Equal("Comida fuera", FinanzasNombre.Corto("expense:comida-fuera"));
        Assert.Equal("Revolut", FinanzasNombre.Corto("asset:revolut"));
        Assert.Equal("Sin prefijo", FinanzasNombre.Corto("sin prefijo"));
        var cs = Dec<List<FinanzasCuenta>>("""
        [{"id":1,"name":"expense:comida","kind":"expense","balance":"1.00","currency":"EUR"},
         {"id":2,"name":"expense:sin-categorizar","kind":"expense","balance":"1.00","currency":"EUR"},
         {"id":3,"name":"asset:banco","kind":"asset","balance":"1.00","currency":"EUR"},
         {"id":4,"name":"asset:otras-cuentas-propias","kind":"asset","balance":null}]
        """);
        Assert.Equal(new[] { 1, 4 }, cs.Where(FinanzasNombre.EsDestino).Select(c => c.Id));
    }

    [Fact]
    public void Formato()
    {
        Assert.Equal("1.234,50 €", FinanzasFormato.Eur(1234.5));
        Assert.Equal("-10,00 €", FinanzasFormato.Eur(-10));
        Assert.Equal("0,00 €", FinanzasFormato.Eur(0));
        Assert.Equal("82,5", FormatoFCO.Numero(82.5));
        Assert.Equal("80", FormatoFCO.Numero(80));
        Assert.Equal(82.5, FormatoFCO.LeerNumero(" 82,5 "));
        Assert.Null(FormatoFCO.LeerNumero("abc"));
        Assert.Null(FormatoFCO.LeerNumero(""));
        Assert.Equal("11 dic", FormatoFCO.FechaCorta("2026-12-11"));
        Assert.Equal("dic 2026", FormatoFCO.NombreMes("2026-12"));
    }

    [Fact]
    public async Task Peticiones()
    {
        var r = Cliente.MakeRequest(HttpMethod.Get, "/api/v1/finance/entries", new[] { new KeyValuePair<string, string>("limit", "50") });
        Assert.Equal("https://panel.example.test/api/v1/finance/entries?limit=50", r.RequestUri!.AbsoluteUri);
        var b = Cliente.MakeRequest(HttpMethod.Post, "/api/v1/finance/entries/3/categorize",
            body: new Dictionary<string, object?> { ["cuenta"] = "expense:comida", ["recordar"] = true });
        var doc = JsonDocument.Parse(await b.Content!.ReadAsStringAsync()).RootElement;
        Assert.Equal("expense:comida", doc.GetProperty("cuenta").GetString());
        Assert.True(doc.GetProperty("recordar").GetBoolean());
    }
}

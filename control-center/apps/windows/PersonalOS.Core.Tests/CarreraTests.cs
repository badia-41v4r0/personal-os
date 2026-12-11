using System.Text.Json;
using PersonalOS.Core;
using Xunit;

namespace PersonalOS.Core.Tests;

public class CarreraTests
{
    private static T Dec<T>(string json) => JsonSerializer.Deserialize<T>(json, JsonOpts.Options)!;

    [Fact]
    public void Resumen()
    {
        var r = Dec<CarreraResumen>("""
            {"candidaturas":[
              {"id":3,"empresa":"Acme","puesto":"Analista","estado":"aplicado","enlace":"https://ejemplo.test/1","proximo_paso":"Esperar","follow_up":"2026-12-18"},
              {"id":4,"empresa":"Globex","puesto":"Desarrollador","estado":"interés","enlace":"","proximo_paso":"","follow_up":null}],
             "ofertas":[
              {"id":"abc123","titulo":"Analista de datos","empresa":"Acme","lugar":"Madrid","enlace":"https://ejemplo.test/o1","puntos":4,"visto":"2026-12-10","modalidad":"híbrido","externa":false,"fuente":"linkedin"},
              {"id":77,"titulo":"Desarrollador","empresa":null,"lugar":null,"enlace":"https://ejemplo.test/o2","puntos":"3","visto":"2026-12-09","modalidad":null,"externa":null,"fuente":"infojobs"}],
             "estados":["interés","aplicado","entrevista","oferta","descartado"],
             "estado_laboral":[]}
            """);
        Assert.Equal(2, r.Candidaturas.Count);
        Assert.Equal("2026-12-18", r.Candidaturas[0].FollowUp);
        Assert.Null(r.Candidaturas[1].FollowUp);
        Assert.Equal(5, r.Estados!.Count);
        var o = r.Ofertas!;
        Assert.Equal("4 pts", o[0].PuntosTexto);
        Assert.Equal("solo en LinkedIn", o[0].ComoSolicitar);
        Assert.Equal("abc123", o[0].Id);
        Assert.Equal("77", o[1].Id);
        Assert.Equal("3 pts", o[1].PuntosTexto);
        Assert.Equal("formulario en infojobs", o[1].ComoSolicitar);
    }

    [Fact]
    public void ResumenSinOfertas()
    {
        var r = Dec<CarreraResumen>("""{"candidaturas":[]}""");
        Assert.Empty(r.Candidaturas);
        Assert.Null(r.Ofertas);
    }

    [Fact]
    public async Task PeticionDeCambioSoloLlevaLoQueCambia()
    {
        var c = new ApiClient(new Uri("http://localhost:8770"), "t");
        var b = new Dictionary<string, object?> { ["estado"] = "oferta" };
        using var req = c.MakeRequest(HttpMethod.Patch, "/api/v1/me/career/applications/3", body: b);
        Assert.Equal("PATCH", req.Method.Method);
        Assert.Equal("""{"estado":"oferta"}""", await req.Content!.ReadAsStringAsync());
    }
}

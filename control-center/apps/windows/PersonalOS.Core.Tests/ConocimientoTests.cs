using System.Text.Json;
using PersonalOS.Core;
using Xunit;

namespace PersonalOS.Core.Tests;

public class ConocimientoTests
{
    private static T Dec<T>(string json) => JsonSerializer.Deserialize<T>(json, JsonOpts.Options)!;

    [Fact]
    public void Arbol()
    {
        var a = Dec<ConocimientoArbol>("""
            {"path":"","items":[{"name":"Jarvis","path":"Jarvis","dir":true,"size":4096,"mtime":1765400000.5},
            {"name":"Ideas.md","path":"Ideas.md","dir":false,"size":120,"mtime":1765400100.0}]}
            """);
        Assert.Equal(2, a.Items.Count);
        Assert.True(a.Items[0].Dir);
        Assert.Equal("Ideas", a.Items[1].Titulo);
        Assert.Equal("Jarvis", a.Items[0].Titulo);
    }

    [Fact]
    public void ArchivoYBusqueda()
    {
        var f = Dec<ConocimientoArchivo>("""
            {"path":"Jarvis/Panel.md","content":"# Panel","sha":"abc123","mtime":1765400000.0,"editable":false,"note":"Lo genera un script."}
            """);
        Assert.False(f.Editable);
        Assert.Equal("abc123", f.Sha);
        var h = Dec<List<ConocimientoHallazgo>>("""[{"path":"Ideas.md","name":"Ideas","snippet":"…una idea…","score":3,"mtime":1.0}]""");
        Assert.Equal("Ideas.md", h[0].Path);
        var r = Dec<List<ConocimientoRef>>("""[{"path":"Ideas.md","name":"Ideas","mtime":1765400100.0},{"path":"Otra.md","name":"Otra"}]""");
        Assert.Null(r[1].Mtime);
    }

    [Fact]
    public void CabeceraYEnlaces()
    {
        var t = "---\ntitulo: Una nota\ntipo: idea\n---\n\n# Hola\nVer [[Otra nota#Parte|esta]] y [[Ideas]] y ![[foto.png]] y [[Ideas]].";
        var (meta, cuerpo) = ConocimientoTexto.SepararCabecera(t);
        Assert.Equal(2, meta.Count);
        Assert.Equal(("titulo", "Una nota"), meta[0]);
        Assert.StartsWith("# Hola", cuerpo);
        Assert.Equal(new[] { "Otra nota", "Ideas" }, ConocimientoTexto.Enlaces(cuerpo));
        Assert.Equal("Ver esta y B y [imagen: f.png]", ConocimientoTexto.SinWikilinks("Ver [[A|esta]] y [[B]] y ![[f.png]]"));
        var (m2, c2) = ConocimientoTexto.SepararCabecera("Sin cabecera");
        Assert.Empty(m2);
        Assert.Equal("Sin cabecera", c2);
        var (m3, c3) = ConocimientoTexto.SepararCabecera("---\nsin cierre");
        Assert.Empty(m3);
        Assert.Equal("---\nsin cierre", c3);
    }

    [Fact]
    public void Bloques()
    {
        var b = ConocimientoTexto.Bloques("# Título\nUna línea\notra\n\n- uno\n  - dos\n- [x] hecha\n- [ ] por hacer\n> cita\n---\n```\ncódigo\n```\nFin [[X|y]]");
        Assert.Equal(ConocimientoBloqueTipo.Titulo, b[0].Tipo);
        Assert.Equal(1, b[0].Nivel);
        Assert.Equal("Una línea\notra", b[1].Texto);
        Assert.Equal(ConocimientoBloqueTipo.Vineta, b[2].Tipo);
        Assert.Equal(1, b[3].Nivel);
        Assert.True(b[4].Hecha);
        Assert.Equal(ConocimientoBloqueTipo.Tarea, b[5].Tipo);
        Assert.False(b[5].Hecha);
        Assert.Equal(ConocimientoBloqueTipo.Cita, b[6].Tipo);
        Assert.Equal(ConocimientoBloqueTipo.Regla, b[7].Tipo);
        Assert.Equal("código", b[8].Texto);
        Assert.Equal("Fin y", b[9].Texto);
    }

    [Fact]
    public void Hechos()
    {
        var hechos = Dec<List<HechoSobreTi>>("""
            [{"id":1,"subject":"usuario","predicate":"ciudad","value":{"v":"Valencia"},"valid_from":"2026-12-01T10:00:00Z","valid_to":null,"verification":"inferred","confidence":0.6},
             {"id":2,"subject":"usuario","predicate":"horario","value":{"desde":8,"hasta":15},"valid_from":"2026-12-01T10:00:00Z","valid_to":null,"verification":"confirmed","confidence":null}]
            """);
        Assert.Equal("Valencia", hechos[0].ValorTexto);
        Assert.Equal("Propuesto por un agente", hechos[0].EtiquetaDeOrigen);
        Assert.Contains("hasta", hechos[1].ValorTexto);
        Assert.Null(hechos[1].Confidence);
    }

    [Fact]
    public async Task PeticionDeGuardar()
    {
        var c = new ApiClient(new Uri("http://localhost:8770"), "t");
        var b = new Dictionary<string, object?> { ["path"] = "A.md", ["content"] = "hola", ["base_sha"] = "x" };
        using var req = c.MakeRequest(HttpMethod.Put, "/api/v1/memory/file", body: b);
        Assert.Equal("PUT", req.Method.Method);
        Assert.Contains("\"base_sha\":\"x\"", await req.Content!.ReadAsStringAsync());
    }
}

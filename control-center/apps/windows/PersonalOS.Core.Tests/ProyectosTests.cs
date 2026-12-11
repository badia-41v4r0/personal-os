using System.Text.Json;
using PersonalOS.Core;
using Xunit;

namespace PersonalOS.Core.Tests;

public class ProyectosTests
{
    private static T Dec<T>(string json) => JsonSerializer.Deserialize<T>(json, JsonOpts.Options)!;

    [Fact]
    public void Lista()
    {
        var l = Dec<List<ProyectoResumen>>("""
            [{"nombre":"mi-app","area":"trabajo","modelo":"sonnet","minutos":30,"subagentes":true,
              "local":{"clonada":true,"rama_actual":"main","principal":"main","staging":true,"staging_por_delante":2,"staging_por_detras":0,
                       "ultimo_commit":{"hash":"a1b2c3d","author":"Ana","date":"2026-12-10T09:30:00+01:00","subject":"Arregla el login"}},
              "github":{"prs":[{"titulo":"Staging","url":"https://github.com/ejemplo/mi-app/pull/3","numero":3}],
                        "issues":[{"titulo":"Decidir el diseño","url":"https://github.com/ejemplo/mi-app/issues/4","numero":4,"etiquetas":["decision"]}],
                        "pr_staging":"https://github.com/ejemplo/mi-app/pull/3","error":null},
              "encargos":3,"encargos_pendientes":1},
             {"nombre":"otra","area":null,"modelo":null,"minutos":null,"subagentes":null,"local":{"clonada":false},
              "github":{"prs":[],"issues":[],"pr_staging":null,"error":"Falta la cuenta de GitHub"},"encargos":0,"encargos_pendientes":0}]
            """);
        Assert.Equal(2, l.Count);
        Assert.Equal(2, l[0].Local.StagingPorDelante);
        Assert.Equal(new[] { "decision" }, l[0].Github.Issues[0].Etiquetas);
        Assert.False(l[1].Local.Clonada);
        Assert.Equal("Falta la cuenta de GitHub", l[1].Github.Error);
    }

    [Fact]
    public void Detalle()
    {
        var d = Dec<ProyectoDetalle>("""
            {"nombre":"mi-app","owner":"ejemplo","config":{"area":"trabajo","modelo":"sonnet","minutos":30,"subagentes":true},
             "local":{"clonada":true,"rama_actual":"main","principal":"main","staging":true,"staging_por_delante":2,"staging_por_detras":0,"ultimo_commit":null},
             "commits":{"staging":[{"hash":"e4f5a6b","author":"Ana","date":"2026-12-11T08:00:00+01:00","subject":"Prueba"}],
                        "main":[{"hash":"a1b2c3d","author":"Ana","date":"2026-12-10T09:30:00+01:00","subject":"Arregla el login"}]},
             "github":{"prs":[],"issues":[],"pr_staging":null,"error":null},
             "encargos":[{"id":"2026-12-10-login","estado":"en-curso","path":"Jarvis/Encargos/en-curso/2026-12-10-login.md",
                          "meta":{"tipo":"arreglo","repo":"mi-app"},"titulo":"Arreglar el login","resumen":"…","resultado":"","mtime":1765400000.0}]}
            """);
        Assert.Equal(new[] { "main", "staging" }, d.Ramas);
        Assert.Equal("trabajo", d.Area);
        Assert.Equal("30", d.Minutos);
        Assert.True(d.ConSubagentes);
        Assert.Equal("arreglo", d.Encargos[0].Tipo);
        Assert.Equal("en curso", d.Encargos[0].EtiquetaDeEstado);
        Assert.NotNull(PODate.Parse(d.Commits["main"][0].Date));
    }

    [Fact]
    public void Ruta()
    {
        var u = ApiClient.BuildUrl(new Uri("http://localhost:8770"), $"/api/v1/projects/{Uri.EscapeDataString("mi app")}");
        Assert.Equal("http://localhost:8770/api/v1/projects/mi%20app", u!.AbsoluteUri);
    }
}

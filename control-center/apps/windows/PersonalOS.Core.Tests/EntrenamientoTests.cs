using System.Text.Json;
using PersonalOS.Core;
using Xunit;

namespace PersonalOS.Core.Tests;

public class EntrenamientoTests
{
    private static T Dec<T>(string json) => JsonSerializer.Deserialize<T>(json, JsonOpts.Options)!;

    private const string ResumenJson = """
        {"hoy":"2026-10-20",
         "ultima":{"id":"2026-10-16-upper","fecha":"2026-10-16","nombre":"Upper","series":4,"volumen":1280.0,"duracion_min":null},
         "semana":{"sesiones":1,"previstas":5,"series":6,"volumen":1500.0,"desde":"2026-10-19"},
         "mes":{"sesiones":8,"series":40,"volumen":18000.5,"desde":"2026-10-01"},
         "consistencia":{"semanas":[{"semana":"2026-10-12","hechas":5,"previstas":5}],"porcentaje":90,"media_semanal":4.5,"criterio":"x"},
         "siguiente":{"fecha":"2026-10-20","dia":"Martes","nombre":"Push","origen":"rutina","estado":"recomendacion","nivel":"recomendacion",
           "ejercicios":[
             {"id":"press-de-banca-barra","nombre":"Press de Banca (Barra)","principales":["pecho"],"series":3,"rango":[6,10],"descanso_s":150,
              "objetivo":{"accion":"subir_peso","motivo":"Llegaste al tope del rango con 60 kg","evidencia":["60×10"],"precaucion":null,
                          "top":{"peso":62.5,"reps":6,"rir":0},
                          "backoffs":[{"peso":57.5,"reps":"6–10","rir":"1–2"},{"peso":57.5,"reps":"6–10","rir":"1–2"}],
                          "series_objetivo":[{"peso":62.5,"reps":6,"rir":0},{"peso":57.5,"reps":"6–10","rir":"1–2"},{"peso":57.5,"reps":"6–10","rir":"1–2"}]},
              "ultimo":{"fecha":"2026-10-13","top":{"peso":60,"reps":9,"calentamiento":false},"series":["60×9","55×9"]},"mejor":null,"opcional":false},
             {"id":"fondos","nombre":"Fondos","series":2,"rango":[8,12],"descanso_s":90,
              "objetivo":{"accion":"mantener","motivo":"Sin datos","top":null,"backoffs":[]},"ultimo":null,"opcional":true}],
           "duracion_estimada_min":55,"objetivo":"Progresar en el top set","justificacion":"Toca Push.","huella":"abc123"},
         "planificada":null,"decisiones_pendientes":1,
         "semanas":[{"semana":"2026-10-05","sesiones":5,"series":22,"volumen":8200.5},{"semana":"2026-10-12","sesiones":5,"series":24,"volumen":9000}],
         "rutina":{"id":"r-1","nombre":"Torso y pierna","version":2}}
        """;

    [Fact]
    public void Resumen_gym()
    {
        var r = Dec<GymResumen>(ResumenJson);
        Assert.Equal(1, r.Semana!.Sesiones);
        Assert.Equal(5, r.Semana.Previstas);
        Assert.Equal(2, r.Semanas!.Count);
        Assert.Equal("Torso y pierna", r.Rutina!.Nombre);
        Assert.Equal(90, r.Consistencia!.Porcentaje);
        Assert.Null(r.Planificada);
        var s = r.SesionDeHoy!;
        Assert.Equal("Push", s.Nombre);
        Assert.Equal(2, s.Lista.Count);
        Assert.Equal(55, s.DuracionEstimadaMin);
        var banca = s.Lista[0];
        Assert.Equal(3, banca.NumSeries);
        Assert.Equal(150, banca.DescansoSegundos);
        Assert.Equal("3 × 6–10", banca.SeriesTexto);
        Assert.Equal(3, banca.SeriesObjetivoLista.Count);
        Assert.Equal(62.5, banca.SeriesObjetivoLista[0].Peso);
        Assert.Equal(6, banca.SeriesObjetivoLista[0].RepsNumero);
        Assert.Equal("6–10", banca.SeriesObjetivoLista[1].RepsTexto);
        Assert.Null(banca.SeriesObjetivoLista[1].RepsNumero);
        Assert.Equal("60×9", banca.Ultimo!.Series![0]);
        Assert.True(s.Lista[1].Opcional);
        Assert.Empty(s.Lista[1].SeriesObjetivoLista);
    }

    [Fact]
    public void Plan_aceptado()
    {
        var p = Dec<GymSesionPlan>("""
            {"id":"7d1c0f0e","fecha":"2026-10-20","nombre":"Push","estado":"aceptada","workout_id":null,
             "ejercicios":[{"id":"fondos","nombre":"Fondos","series":3,"rango":[8,12],"descanso_s":90,
                            "objetivo":{"top":{"peso":null,"reps":8,"rir":0},"backoffs":[{"peso":null,"reps":"8–12","rir":"1–2"}]}}],
             "justificacion":""}
            """);
        Assert.False(p.Hecha);
        Assert.Equal(2, p.Lista[0].SeriesObjetivoLista.Count);
        Assert.Null(p.Lista[0].SeriesObjetivoLista[0].Peso);
        var hecha = Dec<GymSesionPlan>("""{"id":"x","fecha":"2026-10-20","nombre":"Push","estado":"hecha","workout_id":"2026-10-20-push","ejercicios":[]}""");
        Assert.True(hecha.Hecha);
    }

    [Fact]
    public void Historial_y_detalle()
    {
        var l = Dec<List<GymEntrenoResumen>>("""
            [{"id":"2026-10-16-upper","fecha":"2026-10-16","nombre":"Upper","series":4,"volumen":1280.0,"ejercicios":2,"duracion_min":null},
             {"id":"2026-10-13-push","fecha":"2026-10-13","nombre":"Push","series":6,"volumen":1830.0,"ejercicios":2,"duracion_min":62.0}]
            """);
        Assert.Equal(new[] { "2026-10-16-upper", "2026-10-13-push" }, l.Select(x => x.Id));
        Assert.Equal(62, l[1].DuracionMin);
        Assert.Equal(2, l[0].Ejercicios);
        var d = Dec<GymEntrenoDetalle>("""
            {"id":"2026-10-13-push","fecha":"2026-10-13","nombre":"Push","series":6,"volumen":1830.0,"duracion_min":null,
             "ejercicios":[
               {"id":"press","nombre":"Press de Banca (Barra)","volumen":1020.0,"efectivas":2,
                "series":[{"peso":60.0,"reps":9,"calentamiento":false,"fallo":false,"drop":false,"rpe":null,"e1rm":78.0,"rol":"top"},
                          {"peso":55.0,"reps":9,"calentamiento":false,"fallo":false,"drop":false,"rpe":8.5,"e1rm":71.5,"rol":"backoff"}]},
               {"id":"fondos","nombre":"Fondos","volumen":0.0,"efectivas":1,
                "series":[{"peso":null,"reps":10,"calentamiento":false,"fallo":true,"drop":false,"rpe":null,"e1rm":null,"rol":"top"}]}],
             "comparacion":{"estado":"asociada","cumplimiento":83.5,"ejercicios":[],"anadidos":[]},
             "records":[{"nombre":"Press de Banca (Barra)","tipo":"peso_max","valor":60,"detalle":"60 kg"}]}
            """);
        Assert.Equal(2, d.Ejercicios!.Count);
        Assert.Equal(8.5, d.Ejercicios[0].Series![1].Rpe);
        Assert.Null(d.Ejercicios[1].Series![0].Peso);
        Assert.True(d.Ejercicios[1].Series![0].Fallo);
        Assert.Equal(83.5, d.Comparacion!.Cumplimiento);
        Assert.Equal("60 kg", d.Records![0].Detalle);
        var sin = Dec<GymEntrenoDetalle>("""{"id":"a","fecha":"2026-10-13","nombre":"Pull","comparacion":null,"plan":null,"ejercicios":[]}""");
        Assert.Null(sin.Comparacion);
    }

    [Fact]
    public void Registro_previa_y_resultado()
    {
        var p = Dec<GymRegistroPrevia>("""{"sesion":"Push","ejercicios":[{"nombre":"Fondos","series":["PC×10","PC×8"]}],"avisos":["«Cardio» no tiene series: no se apunta"]}""");
        Assert.Equal(new[] { "PC×10", "PC×8" }, p.Ejercicios[0].Series);
        Assert.Single(p.Avisos);
        var r = Dec<GymRegistroResultado>("""{"ok":true,"sesion":"Push","ejercicios":2}""");
        Assert.Equal(2, r.Ejercicios);
    }

    [Fact]
    public void Texto_de_registro()
    {
        var t = GymTextoRegistro.Componer(new[]
        {
            new GymTextoRegistro.Ejercicio("Press de Banca (Barra)", new (double?, int)[] { (60, 9), (55.5, 9) }),
            new GymTextoRegistro.Ejercicio("Fondos: lastre", new (double?, int)[] { (null, 10), (0, 8), (null, 0) }),
            new GymTextoRegistro.Ejercicio("Sin hacer", Array.Empty<(double?, int)>()),
            new GymTextoRegistro.Ejercicio("  ", new (double?, int)[] { (10, 10) }),
        });
        Assert.Equal("Press de Banca (Barra)\nSet 1: 60 kg x 9\nSet 2: 55.5 kg x 9\n\nFondos lastre\nSet 1: 10\nSet 2: 8", t);
        Assert.Equal("", GymTextoRegistro.Componer(Array.Empty<GymTextoRegistro.Ejercicio>()));
        Assert.Equal("Remo 1 barra", GymTextoRegistro.LimpiarNombre("Remo # 1:\n  barra"));
    }

    [Fact]
    public void Entreno_en_curso()
    {
        var s = Dec<GymResumen>(ResumenJson).SesionDeHoy!;
        var e = GymEntrenoLogica.Empezar(s, new DateTimeOffset(2026, 10, 20, 9, 0, 0, TimeSpan.Zero));
        Assert.Equal("Push", e.Sesion);
        Assert.Equal(2, e.Ejercicios.Count);
        var banca = e.Ejercicios[0];
        Assert.Equal(3, banca.Series.Count);
        Assert.Equal("62,5", banca.Series[0].Peso);
        Assert.Equal("6", banca.Series[0].Reps);
        Assert.Equal("6", banca.Series[1].Reps);           // «6–10» → el primer número
        Assert.Equal("57,5 kg × 6–10", banca.Series[1].Objetivo);
        Assert.Equal(150, banca.DescansoS);
        Assert.Equal("3 × 6–10 · último 60×9, 55×9", banca.Resumen);
        Assert.True(e.Ejercicios[1].Opcional);
        Assert.Equal("", e.Ejercicios[1].Series[0].Peso);   // peso corporal
        Assert.Equal(5, e.SeriesTotales);
        Assert.Equal(0, e.SeriesHechas);

        // Marcar series y componer el texto.
        banca.Series[0].Hecha = true;
        banca.Series[1].Peso = "57,5";
        banca.Series[1].Hecha = true;
        Assert.Equal("Press de Banca (Barra)\nSet 1: 62.5 kg x 6\nSet 2: 57.5 kg x 6", GymEntrenoLogica.TextoRegistro(e));
        Assert.Equal(2, e.SeriesHechas);

        // Validaciones al marcar.
        Assert.NotNull(GymEntrenoLogica.ProblemaAlMarcar(new SerieEnCurso { Peso = "60", Reps = "" }));
        Assert.NotNull(GymEntrenoLogica.ProblemaAlMarcar(new SerieEnCurso { Peso = "abc", Reps = "5" }));
        Assert.Null(GymEntrenoLogica.ProblemaAlMarcar(new SerieEnCurso { Peso = "", Reps = "5" }));

        // Añadir serie copia la última sin marcar; ejercicio libre con 3 series.
        GymEntrenoLogica.AnadirSerie(banca);
        Assert.Equal(4, banca.Series.Count);
        Assert.False(banca.Series[3].Hecha);
        GymEntrenoLogica.AnadirEjercicio(e, "  Remo ");
        Assert.Equal("Remo", e.Ejercicios[^1].Nombre);
        Assert.Equal(3, e.Ejercicios[^1].Series.Count);

        // Libre: sin sesión. El borrador sobrevive a guardarse y leerse como JSON.
        var json = JsonSerializer.Serialize(e, JsonOpts.Options);
        var otra = JsonSerializer.Deserialize<EntrenoEnCurso>(json, JsonOpts.Options)!;
        Assert.Equal(e.Ejercicios.Count, otra.Ejercicios.Count);
        Assert.Equal(e.Ejercicios[0].Id, otra.Ejercicios[0].Id);
        Assert.Equal(2, otra.SeriesHechas);
        Assert.Null(GymEntrenoLogica.Empezar(null).Sesion);
        Assert.Equal(6, GymEntrenoLogica.PrimerEntero("6–10"));
        Assert.Null(GymEntrenoLogica.PrimerEntero("AMRAP"));
    }
}

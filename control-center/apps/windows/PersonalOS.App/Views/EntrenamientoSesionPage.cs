using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PersonalOS.Core;

namespace PersonalOS.App.Views;

/// <summary>La sesión que toca, con todo el detalle de cada ejercicio, y el botón de empezarla.</summary>
public sealed class EntrenamientoSesionPage : PaginaBase
{
    private readonly GymSesionPlan _sesion;
    private readonly StackPanel _cont = new() { Spacing = 14 };

    public EntrenamientoSesionPage(GymSesionPlan sesion)
    {
        _sesion = sesion;
        Content = Ui.Pagina(_cont, 720);
    }

    protected override void AlMostrar() => Pintar();

    private void Pintar()
    {
        _cont.Children.Clear();
        var partes = new[] { FormatoBasico.DiaRelativo(_sesion.Fecha), _sesion.DuracionEstimadaMin is double m ? $"unos {(int)m} min" : null }
            .Where(x => !string.IsNullOrEmpty(x));
        _cont.Children.Add(AreaBasica.CabeceraAtras("← Entrenamiento", "Rutina de hoy", null));
        var cab = Ui.V(4, Ui.T(_sesion.Nombre, 22, true, serif: true), Ui.T(string.Join(" · ", partes), 12.5, color: Calma.T2));
        if (!string.IsNullOrEmpty(_sesion.Objetivo)) cab.Children.Add(Ui.T(_sesion.Objetivo!, 13.5, color: Calma.T2));
        _cont.Children.Add(cab);

        var n = 1;
        foreach (var e in _sesion.Lista) _cont.Children.Add(TarjetaEjercicio(n++, e));
        if (!string.IsNullOrEmpty(_sesion.Justificacion)) _cont.Children.Add(Ui.T(_sesion.Justificacion!, 12.5, color: Calma.T2));

        var enCurso = EntrenamientoBorrador.Actual is not null;
        var empezar = Ui.Principal("Empezar", () =>
        {
            EntrenamientoBorrador.Empezar(_sesion);
            App.Ventana?.Abrir(new EntrenoEnCursoPage());
        }, ancho: true);
        empezar.IsEnabled = M.EsAdmin && !enCurso;
        _cont.Children.Add(empezar);
        if (enCurso)
            _cont.Children.Add(Ui.T("Ya tienes un entreno en curso: termínalo o descártalo antes de empezar otro.", 12.5, color: Calma.T2));
        _cont.Children.Add(AreaBasica.EnPanel("Ver y modificar en el panel", "/entrenamiento/?tab=training", "Entreno de hoy"));
    }

    private static UIElement TarjetaEjercicio(int n, GymEjercicioPlan e)
    {
        var pastillas = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        if (e.Opcional == true) pastillas.Children.Add(Ui.Pastilla("Opcional"));
        if (e.Objetivo?.Accion is { } a && TextoAccion(a) is { } t) pastillas.Children.Add(Ui.Pastilla(t, TonoAccion(a)));
        var pila = Ui.V(6, Ui.Fila(new[] { "*", "Auto" }, Ui.T($"{n}. {e.Nombre}", 14.5, true), pastillas));

        var partes = new List<string>();
        if (e.SeriesTexto.Length > 0) partes.Add(e.SeriesTexto);
        if (e.Objetivo?.Top is { } top) partes.Add("top " + GymEntrenoLogica.TextoObjetivo(top));
        if (e.DescansoSegundos > 0) partes.Add("descanso " + FormatoBasico.Reloj(e.DescansoSegundos));
        if (partes.Count > 0) pila.Children.Add(Ui.T(string.Join(" · ", partes), 13.5));
        if (!string.IsNullOrEmpty(e.Objetivo?.Motivo)) pila.Children.Add(Ui.T(e.Objetivo!.Motivo!, 12.5, color: Calma.T2));
        if (!string.IsNullOrEmpty(e.Objetivo?.Precaucion))
            pila.Children.Add(Ui.T("⚠  " + e.Objetivo!.Precaucion, 12.5, color: Calma.Warn));
        if (e.Ultimo?.Series is { Count: > 0 } u)
            pila.Children.Add(Ui.T("Último: " + string.Join(", ", u), 12, color: Calma.T2));
        return Ui.Tarjeta(pila);
    }

    private static string? TextoAccion(string a) => a switch
    {
        "subir_peso" => "Subir peso",
        "mas_reps" => "+1 rep",
        "mantener" => "Consolidar",
        "bajar_peso" => "Bajar peso",
        "precaucion" => "Precaución",
        "lastre" => "Lastre",
        _ => null,
    };

    private static Tono TonoAccion(string a) => a switch
    {
        "subir_peso" or "lastre" or "mas_reps" => Tono.Acc,
        "bajar_peso" or "precaucion" => Tono.Warn,
        _ => Tono.Neutro,
    };
}

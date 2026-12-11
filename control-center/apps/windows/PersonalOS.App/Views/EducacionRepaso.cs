using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PersonalOS.Core;

namespace PersonalOS.App.Views;

// La pestaña Repaso de Educación: cifras, la sesión de repaso espaciado y el acierto por asignatura.
// Los simulacros y la gestión de tarjetas siguen en el panel.
public sealed partial class EducacionPage
{
    /// <summary>La cola de la sesión de repaso; null = no hay sesión en marcha.</summary>
    private List<EduTarjeta>? _cola;
    private int _indice;
    private int _repasadas;
    private string? _errorRepaso;
    private bool _verRespuesta;

    private EduTarjeta? TarjetaActual => _cola is { } c && _indice < c.Count ? c[_indice] : null;

    private async Task EmpezarRepasoAsync()
    {
        if (M.Client is not { } c) return;
        _ocupado = true;
        _verRespuesta = false;
        try
        {
            _cola = await c.EduTarjetasPendientesAsync(20);
            _indice = 0;
            _repasadas = 0;
            _errorRepaso = null;
        }
        catch (Exception e)
        {
            if (M.Mensaje(e) is { } m) _errorRepaso = m;
        }
        _ocupado = false;
        Pintar();
    }

    /// <summary>0 otra vez, 3 difícil, 4 bien, 5 fácil.</summary>
    private async Task ResponderAsync(int nota)
    {
        if (M.Client is not { } c || TarjetaActual is not { } t) return;
        _ocupado = true;
        _verRespuesta = false;
        try
        {
            await c.EduRepasarAsync(t.Id, nota);
            _indice++;
            _repasadas++;
            _errorRepaso = null;
        }
        catch (Exception e)
        {
            if (M.Mensaje(e) is { } m) _errorRepaso = m;
        }
        _ocupado = false;
        Pintar();
    }

    private async Task TerminarRepasoAsync()
    {
        _cola = null;
        _indice = 0;
        _errorRepaso = null;
        _verRespuesta = false;
        Pintar();
        if (M.Client is not { } c) return;
        try { _repaso = await c.EduRepasoStatsAsync(); }
        catch (Exception e) { _ = M.Mensaje(e); }
        Pintar();
    }

    private void PestanaRepaso()
    {
        if (_errorRepaso is { } e) _cont.Children.Add(Ui.Aviso(e, () => Lanzar(EmpezarRepasoAsync)));
        if (_cola is { } cola) Sesion(cola);
        else
        {
            ResumenRepaso();
            Retencion();
        }
    }

    // ---- Resumen ----

    private void ResumenRepaso()
    {
        var s = _repaso;
        var hoy = s?.Hoy ?? 0;
        var caja = Ui.V(12, EduUi.Sobretitulo("Repaso espaciado"),
            Ui.Fila(new[] { "*", "*", "*", "*" },
                EduUi.Cifra($"{hoy}", "hoy"),
                EduUi.Cifra($"{s?.Total ?? 0}", "total"),
                EduUi.Cifra($"{s?.Nuevas ?? 0}", "nuevas"),
                EduUi.Cifra($"{s?.RachaDias ?? 0} d", "racha")));
        var repasar = Ui.Principal(hoy > 0 ? $"Repasar {Math.Min(hoy, 20)}" : "Nada que repasar hoy", () => Lanzar(EmpezarRepasoAsync));
        repasar.IsEnabled = hoy > 0 && Admin;
        repasar.HorizontalAlignment = HorizontalAlignment.Left;
        caja.Children.Add(repasar);
        if (!M.EsAdmin) caja.Children.Add(Ui.T("Repasar guarda tus notas: hace falta una cuenta de administrador.", 12, color: Calma.T2));
        caja.Children.Add(EduUi.VerEnPanel("Simulacro y tarjetas en el panel", "/educacion/?tab=repaso", "Repaso"));
        _cont.Children.Add(Ui.Tarjeta(caja, relleno: 16));
    }

    private void Retencion()
    {
        _cont.Children.Add(Ui.Seccion("Acierto por asignatura (30 días)"));
        var lista = _repaso?.Retencion ?? new();
        if (lista.Count == 0) _cont.Children.Add(Ui.T("Aún no hay repasos que medir.", 13, color: Calma.T2));
        foreach (var r in lista)
        {
            var acierto = Math.Min(Math.Max(r.Acierto ?? 0, 0), 100);
            _cont.Children.Add(Ui.V(4,
                Ui.Fila(new[] { "Auto", "*" }, Ui.Pastilla(r.Asig, Tono.Info),
                    new TextBlock
                    {
                        Text = $"{r.Acierto ?? 0} % · {r.Revisiones ?? 0} repasos", FontSize = 12, Foreground = Calma.T2,
                        HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
                    }),
                EduUi.Barra(acierto, 100)));
        }
        _cont.Children.Add(Ui.T("Acierto = «difícil», «bien» o «fácil». Las que más fallas vuelven antes.", 12, color: Calma.T2));
    }

    // ---- Sesión ----

    private void Sesion(List<EduTarjeta> cola)
    {
        var progreso = TarjetaActual is not null ? Ui.T($"{_indice + 1} de {cola.Count}", 13, color: Calma.T2) : Ui.T("", 13);
        progreso.VerticalAlignment = VerticalAlignment.Center;
        _cont.Children.Add(Ui.Fila(new[] { "*", "Auto" }, progreso, Ui.Boton("Salir", () => Lanzar(TerminarRepasoAsync))));

        if (TarjetaActual is not { } t)
        {
            _cont.Children.Add(Ui.Vacio(_repasadas > 0 ? "Sesión terminada" : "No hay tarjetas pendientes hoy",
                _repasadas > 0 ? $"{_repasadas} tarjetas repasadas." : ""));
            _cont.Children.Add(Ui.Boton("Volver", () => Lanzar(TerminarRepasoAsync)));
            return;
        }

        var caja = Ui.V(14, Ui.H(8, Ui.Pastilla(t.Asignatura, Tono.Info),
            Ui.T(t.Tipo == "examen" ? "Tipo examen" : "Concepto", 12, color: Calma.T2)));
        caja.Children.Add(Ui.T(t.Frente, 18, true, seleccionable: true));
        if (_verRespuesta)
        {
            caja.Children.Add(Ui.Tarjeta(Ui.T(t.Dorso, 14, seleccionable: true), Calma.Fill, 14));
            caja.Children.Add(Ui.Fila(new[] { "*", "*", "*", "*" },
                Nota("Otra vez", 0, Tono.Bad), Nota("Difícil", 3, Tono.Warn), Nota("Bien", 4, Tono.Acc), Nota("Fácil", 5, Tono.Info)));
        }
        else
        {
            var ver = Ui.Principal("Ver respuesta", () =>
            {
                _verRespuesta = true;
                Pintar();
            });
            ver.HorizontalAlignment = HorizontalAlignment.Left;
            caja.Children.Add(ver);
        }
        _cont.Children.Add(Ui.Tarjeta(caja, relleno: 16));
    }

    private Button Nota(string titulo, int valor, Tono tono)
    {
        var b = Ui.Suave(titulo, tono, () => Lanzar(() => ResponderAsync(valor)), ancho: true);
        b.IsEnabled = Admin;
        return b;
    }
}

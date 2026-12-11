using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PersonalOS.Core;

namespace PersonalOS.App.Views;

/// <summary>Un entreno ya hecho, con todas sus series.</summary>
public sealed class EntrenamientoDetallePage : PaginaBase
{
    private readonly string _id;
    private readonly string _titulo;
    private GymEntrenoDetalle? _detalle;
    private string? _error;
    private bool _cargando = true;

    private readonly StackPanel _cont = new() { Spacing = 14 };

    public EntrenamientoDetallePage(string id, string titulo)
    {
        _id = id;
        _titulo = titulo;
        Content = Ui.Pagina(_cont, 720);
    }

    protected override void AlMostrar()
    {
        Pintar();
        Lanzar(CargarAsync);
    }

    private async Task CargarAsync()
    {
        if (M.Client is not { } c) return;
        _cargando = true;
        Pintar();
        try
        {
            _detalle = await c.GymEntrenoAsync(_id);
            _error = null;
        }
        catch (Exception e) { _error = M.Mensaje(e) ?? _error; }
        _cargando = false;
        Pintar();
    }

    private void Pintar()
    {
        _cont.Children.Clear();
        _cont.Children.Add(AreaBasica.CabeceraAtras("← Entrenamiento", _titulo, null, Ui.Boton("Actualizar", () => Lanzar(CargarAsync))));
        if (_error is { } e) _cont.Children.Add(Ui.Aviso(e, () => Lanzar(CargarAsync)));
        if (_detalle is { } d) Contenido(d);
        else if (_cargando) _cont.Children.Add(new ProgressRing { IsActive = true, Width = 28, Height = 28 });
        _cont.Children.Add(AreaBasica.EnPanel("Ver en el panel (comparar, plan previsto)",
            "/entrenamiento/?tab=history&w=" + Uri.EscapeDataString(_id), _titulo));
    }

    private void Contenido(GymEntrenoDetalle d)
    {
        var partes = new[]
        {
            FormatoBasico.FechaConDia(d.Fecha),
            d.Series is int s ? $"{s} series" : null,
            d.Volumen is double v ? FormatoBasico.Kg(v) : null,
            FormatoBasico.Duracion(d.DuracionMin),
        }.Where(x => !string.IsNullOrEmpty(x));
        var cab = Ui.V(6, Ui.T(d.Nombre, 22, true, serif: true), Ui.T(string.Join(" · ", partes), 12.5, color: Calma.T2));
        if (d.Comparacion is { Estado: "asociada", Cumplimiento: double p })
            cab.Children.Add(Ui.Pastilla($"Cumplimiento {(int)Math.Round(p, MidpointRounding.AwayFromZero)} %", p >= 80 ? Tono.Acc : Tono.Warn));
        _cont.Children.Add(cab);

        if (d.Records is { Count: > 0 } records)
        {
            var l = Ui.V(4);
            foreach (var r in records)
            {
                var texto = string.Join(": ", new[] { r.Nombre, r.Detalle }.Where(x => !string.IsNullOrEmpty(x)));
                l.Children.Add(Ui.T("🏆  " + texto, 13.5, color: Calma.AccInk));
            }
            _cont.Children.Add(l);
        }

        foreach (var e in d.Ejercicios ?? new())
        {
            var pila = Ui.V(8, Ui.T(e.Nombre, 14.5, true));
            var j = 1;
            foreach (var serie in e.Series ?? new())
            {
                var fila = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
                var num = Ui.T(j.ToString(), 13, color: Calma.T2);
                num.Width = 22;
                fila.Children.Add(num);
                fila.Children.Add(Ui.T(FormatoBasico.Serie(serie.Peso, serie.Reps), 14));
                if (serie.Calentamiento == true) fila.Children.Add(Ui.Pastilla("Calentamiento"));
                if (serie.Fallo == true) fila.Children.Add(Ui.Pastilla("Fallo", Tono.Warn));
                if (serie.Drop == true) fila.Children.Add(Ui.Pastilla("Drop", Tono.Info));
                if (serie.Rpe is double rpe) fila.Children.Add(Ui.T("RPE " + FormatoBasico.Numero(rpe), 12, color: Calma.T2));
                pila.Children.Add(fila);
                j++;
            }
            _cont.Children.Add(Ui.Tarjeta(pila));
        }
    }
}

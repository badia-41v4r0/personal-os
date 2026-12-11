using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PersonalOS.Core;

namespace PersonalOS.App.Views;

// La pestaña Plan de Educación: una semana cada vez, con bloques de estudio y entregas.
public sealed partial class EducacionPage
{
    private DateTime _semanaDesde = EduFechas.Lunes(DateTime.Now);
    private List<EduDia> _semana = new();
    private string? _errorSemana;
    private bool _cargandoSemana;

    private async Task CargarSemanaAsync()
    {
        if (M.Client is not { } c) return;
        _cargandoSemana = true;
        Pintar();
        try
        {
            var p = await c.EduPlanAsync(EduFechas.Clave(_semanaDesde), 7);
            _semana = p.Dias;
            _errorSemana = null;
        }
        catch (Exception e)
        {
            if (M.Mensaje(e) is { } m) _errorSemana = m;
        }
        _cargandoSemana = false;
        Pintar();
    }

    private Task MoverSemanaAsync(int semanas)
    {
        _semanaDesde = _semanaDesde.AddDays(7 * semanas);
        return CargarSemanaAsync();
    }

    private Task IrASemanaActualAsync()
    {
        _semanaDesde = EduFechas.Lunes(DateTime.Now);
        return CargarSemanaAsync();
    }

    private void PestanaPlan()
    {
        var rango = $"{EduFechas.Corta(EduFechas.Clave(_semanaDesde))} – {EduFechas.Corta(EduFechas.Clave(_semanaDesde.AddDays(6)))}";
        var anterior = Ui.Boton("◀", () => Lanzar(() => MoverSemanaAsync(-1)));
        var siguiente = Ui.Boton("▶", () => Lanzar(() => MoverSemanaAsync(1)));
        ToolTipService.SetToolTip(anterior, "Semana anterior");
        ToolTipService.SetToolTip(siguiente, "Semana siguiente");
        var titulo = Ui.T(rango, 16, true);
        titulo.TextAlignment = TextAlignment.Center;
        titulo.VerticalAlignment = VerticalAlignment.Center;
        _cont.Children.Add(Ui.Fila(new[] { "Auto", "*", "Auto", "Auto" }, anterior, titulo, siguiente,
            Ui.Suave("Hoy", Tono.Neutro, () => Lanzar(IrASemanaActualAsync))));

        if (_errorSemana is { } e) _cont.Children.Add(Ui.Aviso(e, () => Lanzar(CargarSemanaAsync)));
        if (_cargandoSemana && _semana.Count == 0) _cont.Children.Add(new ProgressRing { IsActive = true, Width = 28, Height = 28 });
        foreach (var d in _semana) _cont.Children.Add(TarjetaDia(d));
    }

    private UIElement TarjetaDia(EduDia d)
    {
        var esHoy = d.Dia == EduFechas.Clave(DateTime.Now);
        var bloques = d.Bloques ?? new();
        var entregas = d.Entregas ?? new();
        var cab = Ui.H(8, Ui.T(EduFechas.ConDia(d.Dia), 14, true));
        if (esHoy) cab.Children.Add(Ui.Pastilla("hoy", Tono.Acc));
        var caja = Ui.V(6, cab);

        foreach (var e in entregas)
        {
            var hecha = e.Hecha == true;
            var tono = hecha ? Tono.Neutro : ((e.Dias ?? 9) <= 2 ? Tono.Bad : Tono.Warn);
            var linea = Ui.H(6, Ui.Pastilla($"Entrega {e.Hora ?? ""}".Trim(), tono));
            if (!string.IsNullOrEmpty(e.Asig)) linea.Children.Add(Ui.Pastilla(e.Asig!, Tono.Info));
            var texto = Ui.T(EduFechas.SinAsignatura(e.Texto), 14, color: hecha ? Calma.T2 : Calma.Ink);
            if (hecha) texto.TextDecorations = Windows.UI.Text.TextDecorations.Strikethrough;
            linea.Children.Add(texto);
            caja.Children.Add(linea);
        }
        if (bloques.Count == 0 && entregas.Count == 0) caja.Children.Add(Ui.T("Libre", 13, color: Calma.T2));
        foreach (var b in bloques)
        {
            var bloque = b;
            var detalle = bloque.Hora is { Length: > 0 } h ? (h.Length > 5 ? h[..5] : h) : null;
            caja.Children.Add(EduUi.FilaMarca(bloque.Texto, bloque.Hecho == true, Admin,
                v => Lanzar(() => MarcarAsync(bloque.Clave, v)), detalle));
        }
        return Ui.Tarjeta(caja, esHoy ? Calma.AccSoft : Calma.Surface, 14);
    }
}

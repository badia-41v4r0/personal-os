using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PersonalOS.Core;

namespace PersonalOS.App.Views;

/// <summary>«Qué sé de ti»: lo que el asistente da por cierto. Lo propuesto por un agente no cuenta hasta que lo confirmes.</summary>
public sealed class ConocimientoSobreTiPage : PaginaBase
{
    private List<HechoSobreTi> _hechos = new();
    private string? _error;
    private bool _cargando;
    private bool _cargado;
    private bool _ocupado;

    private readonly StackPanel _cont = new() { Spacing = 10 };

    public ConocimientoSobreTiPage() => Content = Ui.Pagina(_cont, 820);

    protected override void AlMostrar()
    {
        M.ConexionCambiada += AlConectar;
        Lanzar(CargarAsync);
    }

    protected override void AlOcultar() => M.ConexionCambiada -= AlConectar;

    private void AlConectar()
    {
        if (M.Conectado) Lanzar(CargarAsync);
    }

    private async Task CargarAsync()
    {
        if (M.Client is not { } c) return;
        _cargando = true;
        Pintar();
        try
        {
            _hechos = await c.HechosSobreTiAsync();
            _error = null;
            _cargado = true;
        }
        catch (Exception e) { _error = M.Mensaje(e) ?? _error; }
        _cargando = false;
        Pintar();
    }

    /// <summary>Confirma o descarta un hecho y recarga la lista (con o sin error).</summary>
    private async Task CambiarAsync(HechoSobreTi h, bool confirmar)
    {
        if (M.Client is not { } c) return;
        _ocupado = true;
        Pintar();
        try
        {
            if (confirmar) await c.HechoConfirmarAsync(h.Id);
            else await c.HechoDescartarAsync(h.Id);
            _error = null;
        }
        catch (Exception e) { _error = M.Mensaje(e) ?? _error; }
        _ocupado = false;
        await CargarAsync();
    }

    private void Pintar()
    {
        _cont.Children.Clear();
        _cont.Children.Add(EduUi.Cabecera("Qué sé de ti",
            $"Lo que {M.NombreAsistente} da por cierto. Lo propuesto por un agente no cuenta hasta que lo confirmes.",
            "← Atrás", Ui.Boton("Actualizar", () => Lanzar(CargarAsync))));
        if (_error is { } e) _cont.Children.Add(Ui.Aviso(e, () => Lanzar(CargarAsync)));
        if (!M.EsAdmin)
            _cont.Children.Add(EduUi.SoloLectura("Para confirmar o descartar hechos hace falta una cuenta de administrador."));
        if (_cargando && !_cargado) _cont.Children.Add(new ProgressRing { IsActive = true, Width = 28, Height = 28 });
        if (_hechos.Count == 0 && _cargado && _error is null)
            _cont.Children.Add(Ui.Vacio("Todavía no hay hechos guardados"));

        var porConfirmar = _hechos.Where(h => h.Verification == "inferred").ToList();
        var resto = _hechos.Where(h => h.Verification != "inferred").ToList();
        if (porConfirmar.Count > 0) Seccion("Por confirmar", porConfirmar);
        if (resto.Count > 0) Seccion(porConfirmar.Count == 0 ? "Hechos" : "Confirmados y otros", resto);
    }

    private void Seccion(string titulo, List<HechoSobreTi> lista)
    {
        _cont.Children.Add(Ui.Seccion(titulo));
        var caja = Ui.V(0);
        for (var i = 0; i < lista.Count; i++)
        {
            if (i > 0) caja.Children.Add(Ui.Regla());
            caja.Children.Add(Fila(lista[i]));
        }
        _cont.Children.Add(Ui.Tarjeta(caja, relleno: 14));
    }

    private UIElement Fila(HechoSobreTi h)
    {
        var tono = h.Verification == "confirmed" ? Tono.Acc : (h.Verification == "inferred" ? Tono.Warn : Tono.Neutro);
        var texto = Ui.V(3,
            Ui.T($"{h.Subject} · {h.Predicate}", 12, color: Calma.T2),
            Ui.T(h.ValorTexto, 15, true, seleccionable: true),
            Ui.Pastilla(h.EtiquetaDeOrigen, tono));
        var botones = Ui.H(8);
        if (h.Verification != "confirmed")
        {
            var confirmar = Ui.Suave("Confirmar", Tono.Acc, () => Lanzar(() => CambiarAsync(h, true)));
            confirmar.IsEnabled = M.EsAdmin && !_ocupado;
            botones.Children.Add(confirmar);
        }
        var descartar = Ui.Suave("Descartar", Tono.Neutro, () => Lanzar(() => CambiarAsync(h, false)));
        descartar.IsEnabled = M.EsAdmin && !_ocupado;
        botones.Children.Add(descartar);
        var fila = Ui.V(8, texto, botones);
        fila.Margin = new Thickness(0, 10, 0, 10);
        return fila;
    }
}

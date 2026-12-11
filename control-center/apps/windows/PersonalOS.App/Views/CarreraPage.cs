using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PersonalOS.Core;

namespace PersonalOS.App.Views;

/// <summary>Carrera: tus candidaturas (con su estado y seguimiento) y las ofertas del radar. Lo pesado (solicitudes que
/// prepara el agente, CV a medida, documentos, perfil y cuentas de los portales) sigue en el panel.</summary>
public sealed class CarreraPage : PaginaBase
{
    private List<CarreraCandidatura> _candidaturas = new();
    private List<CarreraOferta> _ofertas = new();
    private List<string> _estados = new() { "interés", "aplicado", "entrevista", "oferta", "descartado" };
    private string? _error;
    private bool _cargando;
    private bool _cargado;

    private readonly StackPanel _cont = new() { Spacing = 10 };

    public CarreraPage() => Content = Ui.Pagina(_cont, 820);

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
            var r = await c.CarreraAsync();
            _candidaturas = r.Candidaturas;
            _ofertas = r.Ofertas ?? new();
            if (r.Estados is { Count: > 0 } lista) _estados = lista;
            _error = null;
            _cargado = true;
        }
        catch (Exception e) { _error = M.Mensaje(e) ?? _error; }
        _cargando = false;
        Pintar();
    }

    /// <summary>Hace un cambio y recarga. Devuelve null si fue bien o el texto del error.</summary>
    private async Task<string?> EscribirAsync(Func<ApiClient, Task> accion)
    {
        if (M.Client is not { } c) return "Sin conexión con el servidor.";
        try { await accion(c); }
        catch (Exception e) { return M.Mensaje(e) ?? "No se ha podido completar."; }
        _error = null;
        await CargarAsync();
        return null;
    }

    private static Tono TonoDeEstado(string estado) => estado switch
    {
        "aplicado" => Tono.Info,
        "entrevista" => Tono.Plum,
        "oferta" => Tono.Acc,
        "descartado" => Tono.Bad,
        _ => Tono.Neutro,
    };

    private static string Capital(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    // ---- Pantalla ----

    private void Pintar()
    {
        _cont.Children.Clear();
        var nueva = Ui.Principal("Nueva candidatura", () => Lanzar(NuevaAsync));
        nueva.IsEnabled = M.EsAdmin;
        var actualizar = Ui.Boton("Actualizar", () => Lanzar(CargarAsync));
        _cont.Children.Add(EduUi.Cabecera("Carrera", "Tus candidaturas y las ofertas del radar.", "← Áreas", actualizar, nueva));

        if (_error is { } e) _cont.Children.Add(Ui.Aviso(e, () => Lanzar(CargarAsync)));
        if (!M.EsAdmin)
            _cont.Children.Add(EduUi.SoloLectura("Tu cuenta solo puede ver Carrera. Para cambiar candidaturas hace falta una cuenta de administrador."));
        if (_cargando && !_cargado) _cont.Children.Add(new ProgressRing { IsActive = true, Width = 28, Height = 28 });

        _cont.Children.Add(Ui.Seccion($"Candidaturas · {_candidaturas.Count}"));
        if (_candidaturas.Count == 0 && _cargado)
            _cont.Children.Add(Ui.Vacio("Sin candidaturas", "Aún no sigues ninguna. Añade una o sigue una oferta del radar."));
        foreach (var c in _candidaturas) _cont.Children.Add(FilaCandidatura(c));

        _cont.Children.Add(Ui.Seccion("Ofertas del radar"));
        if (_ofertas.Count == 0 && _cargado)
            _cont.Children.Add(Ui.T("Sin ofertas relevantes en los últimos 14 días.", 13, color: Calma.T2));
        var seguidos = _candidaturas.Select(c => c.Enlace).Where(x => !string.IsNullOrEmpty(x)).ToHashSet();
        foreach (var o in _ofertas) _cont.Children.Add(FilaOferta(o, !string.IsNullOrEmpty(o.Enlace) && seguidos.Contains(o.Enlace)));

        _cont.Children.Add(Ui.Seccion("En el panel"));
        _cont.Children.Add(EduUi.VerEnPanel("Solicitudes, CV y documentos en el panel", "/carrera/", "Carrera"));
        _cont.Children.Add(Ui.T("Las solicitudes las prepara el agente y nunca se envían sin tu aprobación.", 12, color: Calma.T2));
    }

    private UIElement FilaCandidatura(CarreraCandidatura c)
    {
        var info = Ui.V(3, Ui.Fila(new[] { "*", "Auto" }, Ui.T(c.Empresa, 15, true), Ui.Pastilla(c.Estado, TonoDeEstado(c.Estado))),
            Ui.T(c.Puesto, 13, color: Calma.T2));
        if (!string.IsNullOrEmpty(c.ProximoPaso)) info.Children.Add(Ui.T($"Próximo paso: {c.ProximoPaso}", 12, color: Calma.T2));
        if (!string.IsNullOrEmpty(c.FollowUp)) info.Children.Add(Ui.T($"Seguimiento {EduFechas.Corta(c.FollowUp)}", 12, color: Calma.Warn));

        var editar = Ui.Boton(M.EsAdmin ? "Editar" : "Ver", () => Lanzar(() => EditarAsync(c)));
        var borrar = Ui.Suave("Borrar", Tono.Bad, () => Lanzar(() => BorrarAsync(c)));
        borrar.IsEnabled = M.EsAdmin;
        return Ui.Tarjeta(Ui.Fila(new[] { "*", "Auto" }, info, Ui.V(6, editar, borrar)), relleno: 12);
    }

    private UIElement FilaOferta(CarreraOferta o, bool yaSeguida)
    {
        var meta = string.Join(" · ", new[] { o.Empresa, o.Lugar, o.Modalidad, o.ComoSolicitar, o.PuntosTexto }.Where(x => !string.IsNullOrEmpty(x)));
        var info = Ui.V(3, EduUi.Enlace(o.Titulo, o.Enlace, 15));
        if (meta.Length > 0) info.Children.Add(Ui.T(meta, 12, color: Calma.T2));
        var seguir = Ui.Suave(yaSeguida ? "Siguiendo" : "Seguir", yaSeguida ? Tono.Neutro : Tono.Acc, () => Lanzar(() => SeguirOfertaAsync(o)));
        seguir.IsEnabled = !yaSeguida && M.EsAdmin;
        seguir.VerticalAlignment = VerticalAlignment.Center;
        return Ui.Tarjeta(Ui.Fila(new[] { "*", "Auto" }, info, seguir), relleno: 12);
    }

    // ---- Acciones ----

    private async Task SeguirOfertaAsync(CarreraOferta o)
    {
        var msg = await EscribirAsync(c => c.CarreraSeguirAsync(o.Empresa ?? "", o.Titulo, o.Enlace ?? "", "Aplicar"));
        if (msg is not null)
        {
            _error = msg;
            Pintar();
        }
    }

    private async Task NuevaAsync()
    {
        var empresa = Ui.Campo("Empresa");
        var puesto = Ui.Campo("Puesto");
        var enlace = Ui.Campo("Enlace (opcional)");
        await EduUi.Formulario(XamlRoot, "Nueva candidatura", Ui.V(10, empresa, puesto, enlace), "Añadir", async () =>
        {
            var e = empresa.Text.Trim();
            var p = puesto.Text.Trim();
            if (e.Length == 0 || p.Length == 0) return "Escribe la empresa y el puesto.";
            return await EscribirAsync(c => c.CarreraSeguirAsync(e, p, enlace.Text.Trim()));
        }, puedeGuardar: M.EsAdmin);
    }

    private async Task EditarAsync(CarreraCandidatura cand)
    {
        var opciones = _estados.ToList();
        if (!opciones.Contains(cand.Estado)) opciones.Add(cand.Estado);
        var estado = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, Header = "Estado" };
        foreach (var o in opciones)
        {
            var item = new ComboBoxItem { Content = Capital(o), Tag = o };
            estado.Items.Add(item);
            if (o == cand.Estado) estado.SelectedItem = item;
        }
        var paso = EduUi.CampoLargo("Próximo paso", cand.ProximoPaso ?? "", 60);
        var inicial = string.IsNullOrEmpty(cand.FollowUp) ? null : PODate.Dia(cand.FollowUp);
        var conSeguimiento = new CheckBox { Content = "Seguimiento", IsChecked = inicial is not null };
        var fecha = new CalendarDatePicker { Date = inicial ?? DateTimeOffset.Now, IsEnabled = inicial is not null, Language = "es-ES" };
        conSeguimiento.Click += (s, e) => fecha.IsEnabled = conSeguimiento.IsChecked == true;

        var cabecera = Ui.V(2, Ui.T(cand.Empresa, 16, true), Ui.T(cand.Puesto, 13, color: Calma.T2));
        if (EduUi.Web(cand.Enlace) is not null) cabecera.Children.Add(EduUi.Enlace("Abrir la oferta", cand.Enlace, 13, false));

        await EduUi.Formulario(XamlRoot, "Candidatura", Ui.V(10, cabecera, estado, paso, conSeguimiento, fecha), "Guardar", async () =>
        {
            // El servidor no deja quitar un seguimiento: solo se envía si hay fecha.
            var f = conSeguimiento.IsChecked == true && fecha.Date is { } d ? PODate.ClaveDia(d) : null;
            var elegido = (estado.SelectedItem as ComboBoxItem)?.Tag as string ?? cand.Estado;
            string? cambioEstado = elegido != cand.Estado ? elegido : null;
            string? cambioPaso = paso.Text != (cand.ProximoPaso ?? "") ? paso.Text : null;
            if (cambioEstado is null && cambioPaso is null && f == cand.FollowUp) return null;
            return await EscribirAsync(c => c.CarreraCambiarAsync(cand.Id, cambioEstado, cambioPaso, f));
        }, puedeGuardar: M.EsAdmin);
    }

    private async Task BorrarAsync(CarreraCandidatura cand)
    {
        var texto = Ui.T($"«{cand.Empresa} · {cand.Puesto}». No se puede deshacer.", 14);
        await EduUi.Formulario(XamlRoot, "¿Borrar esta candidatura?", texto, "Borrar",
            () => EscribirAsync(c => c.CarreraBorrarAsync(cand.Id)), puedeGuardar: M.EsAdmin);
    }
}

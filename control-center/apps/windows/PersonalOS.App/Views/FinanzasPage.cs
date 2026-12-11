using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PersonalOS.Core;

namespace PersonalOS.App.Views;

/// <summary>Finanzas: el mes, los movimientos, el presupuesto y las cuentas de ahorro. Lo pesado (importar extractos,
/// conectar el banco, fotos de tickets) se queda en el panel. Cada parte guarda su propio error para que, si una falla,
/// las demás se sigan viendo. Escribir pide cuenta de administrador.</summary>
public sealed class FinanzasPage : PaginaBase
{
    private FinanzasResumen? _resumen;
    private List<FinanzasCuenta> _cuentas = new();
    private List<FinanzasAsiento> _pendientes = new();
    private List<FinanzasAsiento> _movimientos = new();
    private FinanzasAnual? _anual;
    private FinanzasAnalisis? _analisis;
    private List<FinanzasPlanFila> _plan = new();
    private FinanzasAhorro? _ahorro;
    private readonly Dictionary<string, string> _errores = new();
    private string? _errorAccion;
    private bool _cargando;
    private bool _cargado;
    private bool _ocupado;
    private bool _analisisPedido;
    private bool _recordar = true;
    private int _pestana;   // 0 resumen, 1 movimientos, 2 presupuesto, 3 cuentas y ahorro
    private readonly Dictionary<string, string> _valores = new();
    private Button? _botonGuardarPresupuesto;

    private readonly StackPanel _cont = new() { Spacing = 14 };

    public FinanzasPage() => Content = Ui.Pagina(_cont, 760);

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

    // ---- Datos ----

    private async Task<T?> Intentar<T>(string clave, Func<ApiClient, Task<T>> operacion) where T : class
    {
        if (M.Client is not { } c) return null;
        try
        {
            var r = await operacion(c);
            _errores.Remove(clave);
            return r;
        }
        catch (Exception e)
        {
            if (M.Mensaje(e) is { } m) _errores[clave] = m;
            return null;
        }
    }

    private async Task CargarAsync()
    {
        if (M.Client is null) return;
        _cargando = true;
        Pintar();
        if (await Intentar("resumen", c => c.FinanzasResumenAsync()) is { } resumen) _resumen = resumen;
        if (await Intentar("cuentas", c => c.FinanzasCuentasAsync()) is { } cuentas) _cuentas = cuentas;
        if (await Intentar("movimientos", c => c.FinanzasMovimientosAsync(50)) is { } mov) _movimientos = mov;
        if (await Intentar("movimientos", c => c.FinanzasMovimientosAsync(200, "pending")) is { } pend) _pendientes = pend;
        if (await Intentar("anual", c => c.FinanzasAnualAsync()) is { } anual) _anual = anual;
        if (await Intentar("analisis", c => c.FinanzasAnalisisAsync()) is { } analisis)
        {
            if (analisis.Texto != _analisis?.Texto || analisis.Fecha != _analisis?.Fecha) _analisisPedido = false;
            _analisis = analisis;
        }
        if (await Intentar("plan", c => c.FinanzasPlanAsync()) is { } plan) _plan = plan;
        if (await Intentar("ahorro", c => c.FinanzasAhorroAsync()) is { } ahorro) _ahorro = ahorro;
        _cargado = true;
        _cargando = false;
        Pintar();
    }

    /// <summary>Ejecuta un cambio y, si sale bien, vuelve a leer todo.</summary>
    private async Task<bool> AccionAsync(Func<ApiClient, Task> operacion)
    {
        if (M.Client is not { } c) return false;
        _ocupado = true;
        try
        {
            await operacion(c);
            _errorAccion = null;
        }
        catch (Exception e)
        {
            if (M.Mensaje(e) is { } m) _errorAccion = m;
            _ocupado = false;
            Pintar();
            return false;
        }
        _ocupado = false;
        await CargarAsync();
        return true;
    }

    private IEnumerable<FinanzasCuenta> Destinos => _cuentas.Where(FinanzasNombre.EsDestino);

    private IEnumerable<FinanzasConciliacion> Descuadres => (_resumen?.Conciliacion ?? new()).Where(x => !x.Cuadra);

    /// <summary>Mes en curso como «AAAA-MM».</summary>
    private static string MesActual => PODate.ClaveDia(DateTimeOffset.Now)[..7];

    // ---- Pantalla ----

    private void Pintar()
    {
        _botonGuardarPresupuesto = null;
        _cont.Children.Clear();
        _cont.Children.Add(PiezasFCO.Cabecera("Finanzas", Ui.Boton("Actualizar", () => Lanzar(CargarAsync))));
        if (!M.EsAdmin) _cont.Children.Add(PiezasFCO.SoloLectura("las finanzas"));
        if (_errorAccion is { } ea) _cont.Children.Add(Ui.Aviso(ea));
        if (_errores.TryGetValue("resumen", out var er)) _cont.Children.Add(Ui.Aviso(er, () => Lanzar(CargarAsync)));
        if (_cargando && !_cargado) _cont.Children.Add(new ProgressRing { IsActive = true, Width = 28, Height = 28 });

        var etiquetas = new[]
        {
            "Resumen",
            _resumen is { PorRevisar: > 0 } r ? $"Movimientos ({r.PorRevisar})" : "Movimientos",
            "Presupuesto",
            "Cuentas y ahorro",
        };
        _cont.Children.Add(Ui.Segmentos(etiquetas, _pestana, i => { _pestana = i; Pintar(); }));

        switch (_pestana)
        {
            case 0: VistaResumen(); break;
            case 1: VistaMovimientos(); break;
            case 2: VistaPresupuesto(); break;
            default: VistaCuentas(); break;
        }

        _cont.Children.Add(Ui.Boton("Importar extractos, banco y tickets en el panel",
            () => App.Ventana?.Abrir(new PanelPage(new PanelArgs("/finanzas/", "Finanzas"))), Calma.AccSoft, Calma.AccInk));
    }

    // ---- Resumen ----

    private void VistaResumen()
    {
        if (_resumen is { } r)
        {
            var desc = Descuadres.ToList();
            if (desc.Count > 0)
            {
                var texto = string.Join(", ", desc.Select(d =>
                    $"{FinanzasNombre.Corto(d.Cuenta)} el {FormatoFCO.FechaCorta(d.Fecha)} ({FinanzasFormato.Eur(d.Diferencia.Valor)})"));
                _cont.Children.Add(Ui.Aviso("Hay descuadres con el banco: " + texto));
            }
            if (r.HayDatos)
            {
                var saldo = r.Conciliadas.Count > 0 ? FinanzasFormato.Eur(r.Conciliadas[0].Balance.Valor) : "—";
                _cont.Children.Add(Ui.Fila(new[] { "*", "*" },
                    PiezasFCO.Cifra("Saldo en la cuenta", saldo),
                    PiezasFCO.Cifra("Ingresos del mes", FinanzasFormato.Eur(r.Resumen.Ingresos.Valor))));
                _cont.Children.Add(Ui.Fila(new[] { "*", "*" },
                    PiezasFCO.Cifra("Gastos del mes", FinanzasFormato.Eur(r.Resumen.Gastos.Valor)),
                    PiezasFCO.Cifra("Ahorro del mes", FinanzasFormato.Eur(r.Resumen.Ahorro.Valor))));
            }
            else
            {
                _cont.Children.Add(Ui.Tarjeta(Ui.Vacio("Aún no hay movimientos", "Importa un extracto en el panel y aquí verás el mes.")));
            }
        }
        else if (!_errores.ContainsKey("resumen") && _cargado)
        {
            _cont.Children.Add(Ui.Tarjeta(Ui.Vacio("Sin datos")));
        }

        _cont.Children.Add(TarjetaAnalisis());

        if (_resumen is { Presupuesto.Count: > 0 } rp)
        {
            var barras = rp.Presupuesto.Select(p => PiezasFCO.Barra(FinanzasNombre.Corto(p.Cuenta), p.Gastado.Valor, p.Presupuesto.Valor,
                $"{FinanzasFormato.Eur(p.Gastado.Valor)} de {FinanzasFormato.Eur(p.Presupuesto.Valor)}", p.Excedido)).ToArray();
            _cont.Children.Add(PiezasFCO.TarjetaSeccion("Presupuesto de este mes", null, barras));
        }

        if (_errores.TryGetValue("anual", out var ean)) _cont.Children.Add(Ui.Aviso(ean, () => Lanzar(CargarAsync)));
        if (_anual is { } a)
        {
            var cats = a.CategoriasOrdenadas.Take(8).ToList();
            if (cats.Count > 0)
            {
                var maximo = cats[0].Valor <= 0 ? 1 : cats[0].Valor;
                var barras = cats.Select(c => PiezasFCO.Barra(FinanzasNombre.Corto(c.Nombre), c.Valor, maximo, FinanzasFormato.Eur(c.Valor), false)).ToArray();
                _cont.Children.Add(PiezasFCO.TarjetaSeccion("Gastos del año por categoría", null, barras));
            }
            if (a.Meses.Count > 0)
            {
                var filas = a.Meses.Select(mes => (UIElement)Ui.V(4,
                    Ui.T(FormatoFCO.NombreMes(mes.Mes), 13, true),
                    Ui.Fila(new[] { "*", "*", "*" },
                        DatoMes("Ingresos", mes.Ingresos.Valor),
                        DatoMes("Gastos", mes.Gastos.Valor),
                        DatoMes("Bizum neto", mes.BizumNeto)))).ToArray();
                _cont.Children.Add(PiezasFCO.TarjetaSeccion("Mes a mes", "Sin Bizum, que va aparte porque gran parte es dinero compartido.", filas));
            }
        }
    }

    private static UIElement DatoMes(string titulo, double valor) =>
        Ui.V(1, Ui.T(titulo, 11, color: Calma.T2), Ui.T(FinanzasFormato.Eur(valor), 12));

    private UIElement TarjetaAnalisis()
    {
        var boton = Ui.Boton(_analisisPedido ? "Analizando…" : "Actualizar", () => Lanzar(PedirAnalisisAsync));
        boton.IsEnabled = M.EsAdmin && !_analisisPedido;
        var cuerpo = Ui.V(10, Ui.Fila(new[] { "*", "Auto" }, Ui.Seccion("✨ Análisis de tus gastos"), boton));
        if (_errores.TryGetValue("analisis", out var e))
            cuerpo.Children.Add(Ui.T(e, 13, color: Calma.Bad));
        else if (_analisis?.Texto is { Length: > 0 } t)
        {
            if (_analisis.Fecha is { Length: >= 10 } f)
                cuerpo.Children.Add(Ui.T("Del agente de finanzas · " + FormatoFCO.FechaCorta(f[..10]), 12, color: Calma.T2));
            cuerpo.Children.Add(Ui.Rico(t, 13));
        }
        else
            cuerpo.Children.Add(Ui.T("Pulsa «Actualizar» para que el agente analice tus gastos.", 13, color: Calma.T2));
        if (_analisisPedido)
            cuerpo.Children.Add(Ui.T("Tarda un poco. Pulsa «Actualizar» arriba para ver el resultado cuando esté.", 12, color: Calma.T2));
        return Ui.Tarjeta(cuerpo, Calma.AccSoft);
    }

    private async Task PedirAnalisisAsync()
    {
        if (M.Client is not { } c) return;
        _analisisPedido = true;
        Pintar();
        try
        {
            await c.FinanzasPedirAnalisisAsync();
            _errorAccion = null;
        }
        catch (Exception e)
        {
            _analisisPedido = false;
            if (M.Mensaje(e) is { } m) _errorAccion = m;
        }
        Pintar();
    }

    // ---- Movimientos ----

    private void VistaMovimientos()
    {
        if (_errores.TryGetValue("movimientos", out var e)) _cont.Children.Add(Ui.Aviso(e, () => Lanzar(CargarAsync)));

        if (_pendientes.Count > 0)
        {
            var recordar = new ToggleSwitch { Header = "Recordar para este comercio", IsOn = _recordar };
            recordar.Toggled += (s, ev) => _recordar = recordar.IsOn;
            var hijos = new List<UIElement> { recordar };
            foreach (var a in _pendientes) hijos.Add(FilaPendiente(a));
            _cont.Children.Add(PiezasFCO.TarjetaSeccion($"Por revisar ({_pendientes.Count})",
                "No cuentan en los totales hasta que los categorices.", hijos.ToArray()));
        }

        var lista = new List<UIElement>();
        if (_movimientos.Count == 0 && _cargado && !_errores.ContainsKey("movimientos"))
            lista.Add(Ui.T("Sin movimientos todavía.", 13, color: Calma.T2));
        foreach (var a in _movimientos) lista.Add(FilaMovimiento(a));
        _cont.Children.Add(PiezasFCO.TarjetaSeccion("Últimos movimientos", null, lista.ToArray()));
    }

    private UIElement FilaPendiente(FinanzasAsiento a)
    {
        var importe = a.LineaDeBanco is { } l ? FinanzasFormato.Eur(l.Importe.Valor) : "";
        var info = Ui.V(2, Ui.T(a.Descripcion, 14, maxLineas: 2),
            Ui.T($"{FormatoFCO.FechaCorta(a.Fecha)} · {importe}", 12, color: Calma.T2));

        var menu = new MenuFlyout();
        foreach (var c in Destinos)
        {
            var cuenta = c.Name;
            var item = new MenuFlyoutItem { Text = FinanzasNombre.Corto(cuenta) };
            item.Click += (s, ev) => Lanzar(() => AccionAsync(cl => cl.FinanzasCategorizarAsync(a.Id, cuenta, _recordar)));
            menu.Items.Add(item);
        }
        var boton = new DropDownButton { Content = "Categoría…", Flyout = menu, IsEnabled = M.EsAdmin && !_ocupado };
        return Ui.Fila(new[] { "*", "Auto" }, info, boton);
    }

    private UIElement FilaMovimiento(FinanzasAsiento a)
    {
        var info = Ui.V(2, Ui.T(a.Descripcion, 14, maxLineas: 2));
        if (a.Pendiente) info.Children.Add(Ui.T("Por revisar", 12, color: Calma.Warn));
        var importe = a.LineaDeBanco is { } l
            ? Ui.T(FinanzasFormato.Eur(l.Importe.Valor), 14, color: l.Importe.Valor > 0 ? Calma.AccInk : Calma.Ink)
            : Ui.T("", 14);
        importe.VerticalAlignment = VerticalAlignment.Center;
        var fecha = Ui.T(FormatoFCO.FechaCorta(a.Fecha), 12, color: Calma.T2);
        fecha.VerticalAlignment = VerticalAlignment.Center;
        UIElement revertir = M.EsAdmin && a.Confirmado
            ? Ui.Suave("Revertir", Tono.Neutro, () => Lanzar(() => RevertirAsync(a)))
            : new Grid();
        return Ui.Fila(new[] { "56", "*", "Auto", "88" }, fecha, info, importe, revertir);
    }

    private async Task RevertirAsync(FinanzasAsiento a)
    {
        var si = await PiezasFCO.Confirmar(XamlRoot, "¿Revertir este movimiento?",
            $"Se apunta un asiento que lo anula; el original no se borra.\n\n«{a.Descripcion}»", "Revertir");
        if (si) await AccionAsync(c => c.FinanzasRevertirAsync(a.Id));
    }

    // ---- Presupuesto ----

    private double Original(FinanzasPlanFila f) => f.Presupuesto?.Valor ?? 0;

    private string TextoLimite(FinanzasPlanFila f)
    {
        if (_valores.TryGetValue(f.Cuenta, out var v)) return v;
        return f.Presupuesto is { } p ? FormatoFCO.Numero(p.Valor, 2) : "";
    }

    private List<(string Cuenta, double Importe)> Cambiadas()
    {
        var l = new List<(string, double)>();
        foreach (var f in _plan)
        {
            if (!_valores.TryGetValue(f.Cuenta, out var v)) continue;
            var n = FormatoFCO.LeerNumero(v) ?? 0;
            if (n != Original(f)) l.Add((f.Cuenta, n));
        }
        return l;
    }

    private void ActualizarBotonGuardar()
    {
        if (_botonGuardarPresupuesto is null) return;
        var n = Cambiadas().Count;
        _botonGuardarPresupuesto.Content = n == 0 ? "Guardar" : $"Guardar ({n})";
        _botonGuardarPresupuesto.IsEnabled = M.EsAdmin && n > 0 && !_ocupado;
    }

    private void VistaPresupuesto()
    {
        var hijos = new List<UIElement>();
        if (_errores.TryGetValue("plan", out var e)) hijos.Add(Ui.Aviso(e, () => Lanzar(CargarAsync)));
        else if (_plan.Count == 0 && _cargado) hijos.Add(Ui.T("Aún no hay gastos con los que calcular.", 13, color: Calma.T2));

        foreach (var f in _plan)
        {
            var cuenta = f.Cuenta;
            var campo = Ui.Campo("Límite", TextoLimite(f));
            campo.Width = 110;
            campo.TextAlignment = TextAlignment.Right;
            campo.IsEnabled = M.EsAdmin;
            campo.TextChanged += (s, ev) =>
            {
                _valores[cuenta] = campo.Text;
                ActualizarBotonGuardar();
            };
            var info = Ui.V(2, Ui.T(FinanzasNombre.Corto(cuenta), 14, maxLineas: 1),
                Ui.T("Media 3 meses: " + FinanzasFormato.Eur(f.Media.Valor), 12, color: Calma.T2));
            hijos.Add(Ui.Fila(new[] { "*", "Auto" }, info, campo));
        }

        if (_plan.Count > 0)
        {
            var rellenar = Ui.Boton("Rellenar vacíos con la media", () =>
            {
                foreach (var f in _plan.Where(x => x.Presupuesto is null))
                    _valores[f.Cuenta] = ((int)Math.Ceiling(f.Media.Valor)).ToString();
                Pintar();
            });
            rellenar.IsEnabled = M.EsAdmin;
            var guardar = Ui.Principal("Guardar", () => Lanzar(GuardarPresupuestosAsync));
            _botonGuardarPresupuesto = guardar;
            ActualizarBotonGuardar();
            hijos.Add(Ui.H(10, rellenar, guardar));
        }

        _cont.Children.Add(PiezasFCO.TarjetaSeccion("Presupuesto mensual",
            "Cada límite sigue vigente los meses siguientes hasta que lo cambies.", hijos.ToArray()));
    }

    /// <summary>Guarda los límites cambiados. Un importe de 0 o vacío no se manda: el servidor solo acepta límites mayores que 0.</summary>
    private async Task GuardarPresupuestosAsync()
    {
        var cambios = Cambiadas();
        var mes = MesActual;
        var ok = await AccionAsync(async c =>
        {
            foreach (var x in cambios.Where(x => x.Importe > 0))
                await c.FinanzasFijarPresupuestoAsync(x.Cuenta, mes, x.Importe);
        });
        if (ok) { _valores.Clear(); Pintar(); }
    }

    // ---- Cuentas y ahorro ----

    private void VistaCuentas()
    {
        if (_errores.TryGetValue("ahorro", out var e)) _cont.Children.Add(Ui.Aviso(e, () => Lanzar(CargarAsync)));
        if (_ahorro is { } s)
        {
            if (s.Patrimonio is { } p) _cont.Children.Add(PiezasFCO.Cifra("Patrimonio", FinanzasFormato.Eur(p.Valor)));
            var visibles = s.Cuentas.Where(c => c.Cuenta != "asset:banco" || c.Saldo.Valor != 0).ToList();
            var filas = new List<UIElement>();
            if (visibles.Count == 0) filas.Add(Ui.T("Aún no hay cuentas.", 13, color: Calma.T2));
            foreach (var c in visibles) filas.Add(FilaCuenta(c));
            _cont.Children.Add(PiezasFCO.TarjetaSeccion("Cuentas, ahorro e inversión",
                "Pon lo que tienes de verdad en cada sitio. El patrimonio aparece cuando todas las cuentas tienen su valor.", filas.ToArray()));
        }
        var nueva = Ui.Suave("Nueva cuenta de ahorro", Tono.Acc, () => Lanzar(() => NuevaCuentaAsync(true)));
        var categoria = Ui.Boton("Nueva categoría", () => Lanzar(() => NuevaCuentaAsync(false)));
        nueva.IsEnabled = M.EsAdmin;
        categoria.IsEnabled = M.EsAdmin;
        _cont.Children.Add(Ui.H(10, nueva, categoria));
    }

    private UIElement FilaCuenta(FinanzasAhorroCuenta c)
    {
        var detalle = c.Dudosa ? "Sin valor real todavía"
            : c.Valorada is { Length: > 0 } v ? "Valor del " + FormatoFCO.FechaCorta(v) : "Sin movimientos";
        var info = Ui.V(2, Ui.T(FinanzasNombre.Corto(c.Cuenta), 14, true),
            Ui.T(detalle, 12, color: c.Dudosa ? Calma.Warn : Calma.T2));
        var saldo = Ui.T(FinanzasFormato.Eur(c.Saldo.Valor), 14);
        saldo.VerticalAlignment = VerticalAlignment.Center;
        var valorar = Ui.Suave("Valorar", Tono.Acc, () => Lanzar(() => ValorarAsync(c)));
        valorar.IsEnabled = M.EsAdmin;
        return Ui.Fila(new[] { "*", "Auto", "Auto" }, info, saldo, valorar);
    }

    private async Task ValorarAsync(FinanzasAhorroCuenta c)
    {
        var campo = Ui.Campo("Valor de hoy (€)");
        var contenido = Ui.V(10, campo,
            Ui.T("Lo que vale esa cuenta ahora. La diferencia queda como un asiento que se puede revertir.", 12, color: Calma.T2));
        var d = new ContentDialog();
        campo.TextChanged += (s, ev) => d.IsPrimaryButtonEnabled = FormatoFCO.LeerNumero(campo.Text) is not null;
        var r = await PiezasFCO.Dialogo(XamlRoot, FinanzasNombre.Corto(c.Cuenta), contenido, "Guardar", primarioActivo: false, ya: d);
        if (r != ContentDialogResult.Primary || FormatoFCO.LeerNumero(campo.Text) is not { } valor) return;
        await AccionAsync(cl => cl.FinanzasValorarAsync(c.Cuenta, valor));
    }

    /// <summary>Crea una cuenta de ahorro («asset») o una categoría de gastos o ingresos.</summary>
    private async Task NuevaCuentaAsync(bool ahorro)
    {
        var campo = Ui.Campo(ahorro ? "fondo, broker, efectivo…" : "mascotas, regalos…");
        var tipo = PiezasFCO.Lista(new[] { "Gastos", "Ingresos" }, 0);
        var contenido = Ui.V(10, campo);
        if (!ahorro) contenido.Children.Add(tipo);
        var d = new ContentDialog();
        campo.TextChanged += (s, ev) => d.IsPrimaryButtonEnabled = campo.Text.Trim().Length >= 2;
        var r = await PiezasFCO.Dialogo(XamlRoot, ahorro ? "Nueva cuenta de ahorro" : "Nueva categoría", contenido, "Guardar",
            primarioActivo: false, ya: d);
        if (r != ContentDialogResult.Primary) return;
        var limpio = campo.Text.Trim().ToLowerInvariant();
        var kind = ahorro ? "asset" : tipo.SelectedIndex == 1 ? "income" : "expense";
        var completo = limpio.StartsWith(kind + ":", StringComparison.Ordinal) ? limpio : kind + ":" + limpio;
        await AccionAsync(c => c.FinanzasCrearCuentaAsync(completo, kind));
    }
}

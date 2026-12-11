using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PersonalOS.Core.Servidor;

/// <summary>Instala y maneja un servidor de Personal OS dentro de una distro WSL2 propia («PersonalOS»). Sin interfaz:
/// la app le pasa un <see cref="IProcesos"/> y se suscribe a <see cref="Linea"/> y <see cref="PasoCambiado"/> (se lanzan
/// desde hilos de fondo).</summary>
public sealed class WslServidor
{
    public const string NombreDistro = "PersonalOS";
    public const string UsuarioLinux = "pos";
    public const string UnidadBackend = "pos-cc-backend";
    public const string Repositorio = "badia-41v4r0/personal-os";

    /// <summary>Rama o etiqueta con la que se compiló la app (MSBuild PosRef → AssemblyMetadata). Vacía = la última versión.</summary>
    public static string RefCompilacion { get; set; } =
        typeof(WslServidor).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyMetadataAttribute), false)
            .OfType<System.Reflection.AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == "PosRef")?.Value ?? "";
    public const string UrlManifiesto = "https://raw.githubusercontent.com/microsoft/WSL/master/distributions/DistributionInfo.json";
    public const int PuertoPorDefecto = 8770;

    private readonly IProcesos _p;
    private readonly HttpClient _http;
    private readonly string _datos;
    private readonly string _wsl;
    private readonly Arquitectura _arq;
    private readonly object _cerrojo = new();
    private readonly List<string> _registro = new();
    private bool _ocupado;

    public AjustesServidor Ajustes { get; private set; }
    public string ArchivoAjustes => Path.Combine(_datos, "servidor.json");
    public string CarpetaDistro => Path.Combine(_datos, "wsl", NombreDistro);
    public bool Ocupado { get { lock (_cerrojo) return _ocupado; } }
    public string PasoActual { get; private set; } = "";

    public event Action<string>? Linea;
    public event Action<string>? PasoCambiado;

    public WslServidor(IProcesos procesos, HttpClient http, string carpetaDatos, string exeWsl = "wsl.exe", Arquitectura? arquitectura = null)
    {
        _p = procesos;
        _http = http;
        _datos = carpetaDatos;
        _wsl = exeWsl;
        _arq = arquitectura ?? (RuntimeInformation.OSArchitecture == System.Runtime.InteropServices.Architecture.Arm64
            ? Arquitectura.Arm64 : Arquitectura.X64);
        Ajustes = AjustesServidor.Leer(ArchivoAjustes);
    }

    public IReadOnlyList<string> Registro { get { lock (_cerrojo) return _registro.ToList(); } }

    private void Escribir(string linea)
    {
        lock (_cerrojo)
        {
            _registro.Add(linea);
            if (_registro.Count > 3000) _registro.RemoveRange(0, 1000);
        }
        Linea?.Invoke(linea);
    }

    private void Paso(string texto)
    {
        PasoActual = texto;
        Escribir("== " + texto);
        PasoCambiado?.Invoke(texto);
    }

    private void Guardar() => Ajustes.Guardar(ArchivoAjustes);

    public void Configurar(Action<AjustesServidor> cambio)
    {
        cambio(Ajustes);
        Guardar();
    }

    // ---------- Análisis de salidas (puro, probado) ----------

    /// <summary>Lee la salida de <c>wsl -l -v</c> (ya decodificada). La primera línea es la cabecera (cambia con el idioma).</summary>
    public static List<DistroWsl> ParseDistros(string salida)
    {
        var res = new List<DistroWsl>();
        var lineas = Texto.Limpiar(salida.Replace("\r", "")).Split('\n')
            .Select(l => Texto.Limpiar(l)).Where(l => l.Trim().Length > 0).ToList();
        foreach (var l in lineas.Skip(1))
        {
            var predeterminada = l.TrimStart().StartsWith('*');
            var partes = l.Replace("*", " ").Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (partes.Length < 3 || !int.TryParse(partes[^1], out var version)) continue;
            res.Add(new DistroWsl(string.Join(' ', partes[..^2]), partes[^2], version, predeterminada));
        }
        return res;
    }

    private static readonly Regex ReListo = new(@"POS-LISTO\s+puerto=(\d+)", RegexOptions.Compiled);

    /// <summary>El puerto del «POS-LISTO puerto=N» que imprime <c>bin/pos-invitado</c> al terminar, o null.</summary>
    public static int? ParseListo(string salida)
    {
        var m = ReListo.Matches(salida);
        return m.Count > 0 && int.TryParse(m[^1].Groups[1].Value, out var p) ? p : null;
    }

    /// <summary>Un paso de <c>pos-invitado</c>: las líneas que empiezan por «== ».</summary>
    public static string? ParsePaso(string linea) =>
        linea.StartsWith("== ") ? linea[3..].Trim() : null;

    /// <summary>Elige la imagen oficial de Ubuntu LTS del catálogo de WSL: prefiere «Ubuntu-26.04» y, si no, la LTS más nueva.</summary>
    public static ImagenUbuntu ElegirImagen(string manifiestoJson, Arquitectura arq, string preferida = "Ubuntu-26.04")
    {
        using var doc = JsonDocument.Parse(manifiestoJson);
        if (!doc.RootElement.TryGetProperty("ModernDistributions", out var grupos)
            || !grupos.TryGetProperty("Ubuntu", out var ubuntu) || ubuntu.ValueKind != JsonValueKind.Array)
            throw new ServidorException("El catálogo de WSL no trae imágenes de Ubuntu.");
        var clave = arq == Arquitectura.Arm64 ? "Arm64Url" : "Amd64Url";
        var candidatas = new List<ImagenUbuntu>();
        foreach (var d in ubuntu.EnumerateArray())
        {
            var nombre = d.TryGetProperty("Name", out var n) ? n.GetString() ?? "" : "";
            if (!Regex.IsMatch(nombre, @"^Ubuntu-\d\d\.04$")) continue;
            if (!d.TryGetProperty(clave, out var u) || !u.TryGetProperty("Url", out var url)) continue;
            var sha = u.TryGetProperty("Sha256", out var s) ? s.GetString() : null;
            if (!string.IsNullOrEmpty(sha) && sha.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) sha = sha[2..];
            candidatas.Add(new ImagenUbuntu(nombre, url.GetString() ?? "", string.IsNullOrWhiteSpace(sha) ? null : sha.ToLowerInvariant()));
        }
        var elegida = candidatas.FirstOrDefault(c => c.Nombre == preferida)
                      ?? candidatas.OrderByDescending(c => c.Nombre, StringComparer.Ordinal).FirstOrDefault();
        if (elegida is null || !elegida.Url.StartsWith("https://"))
            throw new ServidorException("No hay una imagen de Ubuntu para esta arquitectura en el catálogo de WSL.");
        return elegida;
    }

    public static string? TagDeRelease(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.TryGetProperty("tag_name", out var t) ? t.GetString() : null;
        }
        catch (JsonException) { return null; }
    }

    private static readonly Regex ReRef = new(@"^[A-Za-z0-9][A-Za-z0-9._/-]{0,60}$", RegexOptions.Compiled);

    public static bool RefValida(string r) => ReRef.IsMatch(r) && !r.Contains("..");

    public static string UrlScript(string referencia) =>
        $"https://raw.githubusercontent.com/{Repositorio}/{referencia}/bin/pos-invitado";

    /// <summary>La etiqueta de la última versión publicada (API de GitHub) o «main» si no se puede saber.
    /// Una referencia a mano («Avanzado») manda sobre todo.</summary>
    public async Task<string> ResolverRefAsync(string? manual, CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(manual))
        {
            var m = manual.Trim();
            if (!RefValida(m)) throw new ServidorException("Esa versión no es válida (solo letras, números, punto, guion y barra).");
            return m;
        }
        // La app instala la misma versión con la que se compiló (rama o etiqueta), para que app y servidor encajen.
        if (!string.IsNullOrWhiteSpace(RefCompilacion) && RefValida(RefCompilacion)) return RefCompilacion;
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{Repositorio}/releases/latest");
            req.Headers.UserAgent.Add(new ProductInfoHeaderValue("PersonalOS-Windows", "1"));
            req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            using var resp = await _http.SendAsync(req, ct).ConfigureAwait(false);
            if (resp.IsSuccessStatusCode)
            {
                var tag = TagDeRelease(await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
                if (!string.IsNullOrEmpty(tag) && RefValida(tag)) return tag;
            }
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested) { }
        return "main";
    }

    // ---------- Órdenes a wsl.exe ----------

    private Task<ResultadoProceso> Wsl(params string[] args) =>
        _p.EjecutarAsync(new ProcesoPeticion(_wsl, args, Utf16: true));

    private static string[] EnDistro(string usuario, params string[] cmd) =>
        new[] { "-d", NombreDistro, "-u", usuario, "--" }.Concat(cmd).ToArray();

    private Task<ResultadoProceso> Linux(string usuario, string[] cmd, Action<string>? alLinea = null, string? entrada = null,
        CancellationToken ct = default) =>
        _p.EjecutarAsync(new ProcesoPeticion(_wsl, EnDistro(usuario, cmd), Utf16: false, Entrada: entrada, AlLinea: alLinea), ct);

    /// <summary>Ejecuta un script bash dentro de la distro: lo escribe en un archivo (para que ningún comando se coma su
    /// entrada) y lo lanza sin entrada.</summary>
    private async Task<ResultadoProceso> ScriptAsync(string usuario, string script, Action<string>? alLinea, CancellationToken ct)
    {
        var w = await Linux(usuario, new[] { "bash", "-c", "cat>/tmp/pos-script.sh" }, entrada: script.Replace("\r\n", "\n"), ct: ct)
            .ConfigureAwait(false);
        if (!w.Ok) throw new ServidorException("No se pudo preparar un paso dentro de la distro: " + Cola(w.Salida));
        return await Linux(usuario, new[] { "bash", "/tmp/pos-script.sh" }, alLinea, ct: ct).ConfigureAwait(false);
    }

    private static string Cola(string salida, int n = 6) =>
        string.Join(" ", salida.Replace("\r", "").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).TakeLast(n));

    // ---------- Estado ----------

    public async Task<bool> SaludAsync(int? puerto = null, CancellationToken ct = default)
    {
        using var corto = CancellationTokenSource.CreateLinkedTokenSource(ct);
        corto.CancelAfter(TimeSpan.FromSeconds(3));
        try
        {
            using var resp = await _http.GetAsync($"http://127.0.0.1:{puerto ?? Ajustes.Puerto}/api/v1/health", corto.Token).ConfigureAwait(false);
            return resp.IsSuccessStatusCode;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or OperationCanceledException && !ct.IsCancellationRequested)
        {
            return false;
        }
    }

    public static bool EnLista(string salida, string nombre) =>
        Texto.Limpiar(salida).Split('\n').Any(l => Texto.Limpiar(l).Trim().Equals(nombre, StringComparison.OrdinalIgnoreCase));

    public async Task<InformeServidor> ComprobarAsync(CancellationToken ct = default)
    {
        var puerto = Ajustes.Puerto;
        var estado = await Wsl("--status").ConfigureAwait(false);
        if (!estado.Ok) return new InformeServidor(FaseServidor.WslFalta, null, puerto);
        var lista = await Wsl("-l", "-v").ConfigureAwait(false);
        var distro = ParseDistros(lista.Salida).FirstOrDefault(d => d.Nombre.Equals(NombreDistro, StringComparison.OrdinalIgnoreCase));
        if (distro is null) return new InformeServidor(FaseServidor.SinDistro, null, puerto);
        // El texto del estado de «-l -v» sale traducido según el idioma de Windows; «--running -q» solo da nombres.
        var enMarcha = await Wsl("--list", "--running", "--quiet").ConfigureAwait(false);
        distro = distro with { Estado = EnLista(enMarcha.Salida, NombreDistro) ? "Running" : "Stopped" };
        if (distro.EnMarcha && await SaludAsync(puerto, ct).ConfigureAwait(false))
        {
            if (!Ajustes.Instalado) Configurar(a => a.Instalado = true);
            return new InformeServidor(FaseServidor.EnMarcha, distro, puerto);
        }
        if (!Ajustes.Instalado) return new InformeServidor(FaseServidor.SinInstalar, distro, puerto);
        return new InformeServidor(distro.EnMarcha ? FaseServidor.Arrancando : FaseServidor.Parado, distro, puerto);
    }

    // ---------- 1. WSL ----------

    /// <summary>Instala WSL sin distro (pide permisos de administrador). Devuelve true si hace falta reiniciar Windows.</summary>
    public async Task<bool> InstalarWslAsync(CancellationToken ct = default)
    {
        Paso("Instalando WSL (Windows pedirá permiso de administrador)");
        var codigo = await _p.EjecutarComoAdminAsync(_wsl, "--install --no-distribution", ct).ConfigureAwait(false);
        if (codigo == -1)
            throw new ServidorException("Se canceló el permiso de administrador, así que WSL no se ha instalado.");
        if (codigo != 0 && codigo != 3010)
            throw new ServidorException($"WSL no se pudo instalar (código {codigo}). Comprueba que la virtualización está activada en la BIOS " +
                                        "y que Windows está al día, o instálalo a mano con «wsl --install --no-distribution».");
        Escribir("WSL instalado. Hay que reiniciar Windows para terminarlo.");
        return true;
    }

    // ---------- 2. Distro ----------

    private async Task DescargarAsync(ImagenUbuntu img, string destino, CancellationToken ct)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
        using var resp = await _http.GetAsync(img.Url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();
        var total = resp.Content.Headers.ContentLength ?? 0;
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await using (var entrada = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false))
        await using (var salida = File.Create(destino))
        {
            var buf = new byte[256 * 1024];
            long leido = 0;
            var ultimo = -10;
            int n;
            while ((n = await entrada.ReadAsync(buf, ct).ConfigureAwait(false)) > 0)
            {
                await salida.WriteAsync(buf.AsMemory(0, n), ct).ConfigureAwait(false);
                hash.AppendData(buf, 0, n);
                leido += n;
                if (total > 0)
                {
                    var pc = (int)(leido * 100 / total);
                    if (pc >= ultimo + 10) { ultimo = pc; Escribir($"Descargado {pc}% ({leido / 1048576} de {total / 1048576} MB)"); }
                }
            }
        }
        var obtenido = Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
        if (img.Sha256 is not null && obtenido != img.Sha256)
        {
            File.Delete(destino);
            throw new ServidorException("La descarga de Ubuntu está dañada (la suma SHA-256 no coincide). Vuelve a intentarlo.");
        }
        Escribir(img.Sha256 is null ? "Descarga completa (el catálogo no trae suma para comprobarla)." : "Descarga completa y comprobada (SHA-256).");
    }

    private const string ScriptUsuario = """
        set -e
        id -u pos >/dev/null 2>&1 || useradd -m -s /bin/bash -G sudo pos
        echo 'pos ALL=(ALL) NOPASSWD:ALL' > /etc/sudoers.d/90-pos
        chmod 440 /etc/sudoers.d/90-pos
        printf '[boot]\nsystemd=true\n\n[user]\ndefault=pos\n\n[interop]\nappendWindowsPath=false\n' > /etc/wsl.conf
        echo listo
        """;

    private const string ScriptPrevio = """
        set -e
        for i in $(seq 1 60); do
          s=$(systemctl is-system-running 2>/dev/null || true)
          case "$s" in running|degraded) break ;; esac
          sleep 1
        done
        echo "systemd: $s"
        if ! command -v curl >/dev/null 2>&1 || ! command -v sudo >/dev/null 2>&1; then
          apt-get update -qq
          DEBIAN_FRONTEND=noninteractive apt-get install -y -qq curl ca-certificates sudo >/dev/null
        fi
        echo listo
        """;

    /// <summary>Descarga Ubuntu, crea la distro «PersonalOS», el usuario y activa systemd.</summary>
    public async Task CrearDistroAsync(CancellationToken ct = default)
    {
        Paso("Buscando la imagen oficial de Ubuntu");
        string manifiesto;
        try { manifiesto = await _http.GetStringAsync(UrlManifiesto, ct).ConfigureAwait(false); }
        catch (HttpRequestException e) { throw new ServidorException("No se pudo leer el catálogo de WSL de Microsoft: " + e.Message, e); }
        var img = ElegirImagen(manifiesto, _arq);
        Escribir($"Imagen: {img.Nombre} ({img.Url})");

        var archivo = Path.Combine(_datos, "wsl", "descargas", Path.GetFileName(new Uri(img.Url).AbsolutePath));
        Paso("Descargando Ubuntu (unos 350 MB)");
        await DescargarAsync(img, archivo, ct).ConfigureAwait(false);

        Paso("Creando el sistema PersonalOS");
        Directory.CreateDirectory(CarpetaDistro);
        var imp = await _p.EjecutarAsync(new ProcesoPeticion(_wsl,
            new[] { "--import", NombreDistro, CarpetaDistro, archivo, "--version", "2" }, Utf16: true, AlLinea: Escribir), ct).ConfigureAwait(false);
        if (!imp.Ok)
            throw new ServidorException("No se pudo crear la distro: " + Cola(imp.Salida) +
                                        " (si habla de un formato no reconocido, actualiza WSL con «wsl --update»).");
        try { File.Delete(archivo); } catch (IOException) { }

        Paso("Creando tu usuario y activando systemd");
        var u = await ScriptAsync("root", ScriptUsuario, Escribir, ct).ConfigureAwait(false);
        if (!u.Ok) throw new ServidorException("No se pudo configurar la distro: " + Cola(u.Salida));
        await Wsl("--terminate", NombreDistro).ConfigureAwait(false);   // aplica wsl.conf en el próximo arranque

        var v = await Linux(UsuarioLinux, new[] { "bash", "-c", "echo ok" }, ct: ct).ConfigureAwait(false);
        if (!v.Ok || !v.Salida.Contains("ok")) throw new ServidorException("La distro no arranca con su usuario: " + Cola(v.Salida));
    }

    // ---------- 3. Instalar Personal OS ----------

    /// <summary>Descarga <c>bin/pos-invitado</c> de la versión indicada y lo ejecuta dentro de la distro. Sirve para instalar
    /// y para actualizar (el propio script llama a <c>bin/pos actualizar</c> si ya está instalado).</summary>
    public async Task InstalarPosAsync(string? refManual, CancellationToken ct = default)
    {
        Paso("Eligiendo versión");
        var referencia = await ResolverRefAsync(refManual, ct).ConfigureAwait(false);
        Escribir("Versión: " + referencia);

        Paso("Preparando el sistema");
        var previo = await ScriptAsync("root", ScriptPrevio, Escribir, ct).ConfigureAwait(false);
        if (!previo.Ok) throw new ServidorException("No se pudo preparar el sistema: " + Cola(previo.Salida));

        var script = $"""
            set -e
            curl -fsSL '{UrlScript(referencia)}' -o /tmp/pos-invitado
            bash /tmp/pos-invitado --ref '{referencia}' --puerto '{Ajustes.Puerto}' </dev/null
            """;
        var visto = new StringBuilder();
        void AlLinea(string l)
        {
            visto.AppendLine(l);
            if (ParsePaso(l) is { } p) Paso(p); else Escribir(l);
        }
        var r = await ScriptAsync(UsuarioLinux, script, AlLinea, ct).ConfigureAwait(false);
        var puerto = ParseListo(visto.ToString());
        if (!r.Ok || puerto is null)
            throw new ServidorException("La instalación no terminó: " + Cola(r.Salida, 4) + " Puedes reintentarla; lo ya hecho se salta.");
        Configurar(a => { a.Instalado = true; a.Puerto = puerto.Value; a.Version = referencia; });
        Paso("Instalado");
    }

    /// <summary>Todo el camino hasta tener el servidor instalado: crea la distro si falta y ejecuta la instalación.</summary>
    public async Task InstalarTodoAsync(string? refManual, CancellationToken ct = default)
    {
        Reservar();
        try
        {
            var inf = await ComprobarAsync(ct).ConfigureAwait(false);
            if (inf.Fase == FaseServidor.WslFalta)
                throw new ServidorException("Antes hay que instalar WSL (y reiniciar Windows).");
            if (inf.Fase == FaseServidor.SinDistro) await CrearDistroAsync(ct).ConfigureAwait(false);
            IniciarMantenimiento();
            await InstalarPosAsync(refManual, ct).ConfigureAwait(false);
            await EsperarSaludAsync(TimeSpan.FromSeconds(90), ct).ConfigureAwait(false);
        }
        finally { Liberar(); }
    }

    public async Task ActualizarAsync(string? refManual, CancellationToken ct = default)
    {
        Reservar();
        try
        {
            IniciarMantenimiento();
            await InstalarPosAsync(refManual, ct).ConfigureAwait(false);
            await EsperarSaludAsync(TimeSpan.FromSeconds(90), ct).ConfigureAwait(false);
        }
        finally { Liberar(); }
    }

    private void Reservar()
    {
        lock (_cerrojo)
        {
            if (_ocupado) throw new ServidorException("Ya hay una operación en curso.");
            _ocupado = true;
        }
    }

    private void Liberar() { lock (_cerrojo) _ocupado = false; }

    // ---------- 4. Mantenerlo vivo ----------

    /// <summary>Lanza el proceso oculto que impide que WSL apague la distro por inactividad. Sobrevive a la app: se para con
    /// <see cref="PararAsync"/>. Es idempotente: si ya hay uno, no añade otro.</summary>
    public void IniciarMantenimiento()
    {
        if (_mantenimientoLanzado) return;
        _mantenimientoLanzado = true;
        _p.IniciarSinVentana(_wsl, EnDistro(UsuarioLinux, "sleep", "infinity"));
    }

    private bool _mantenimientoLanzado;

    // ---------- 5. Gestionar ----------

    public async Task EsperarSaludAsync(TimeSpan max, CancellationToken ct = default)
    {
        var fin = DateTime.UtcNow + max;
        while (DateTime.UtcNow < fin)
        {
            if (await SaludAsync(null, ct).ConfigureAwait(false)) return;
            await Task.Delay(TimeSpan.FromSeconds(2), ct).ConfigureAwait(false);
        }
        throw new ServidorException("El servidor no responde todavía. Mira los registros: puede estar terminando de arrancar.");
    }

    public async Task ArrancarAsync(CancellationToken ct = default)
    {
        Paso("Arrancando el servidor");
        _mantenimientoLanzado = false;
        IniciarMantenimiento();
        await EsperarSaludAsync(TimeSpan.FromSeconds(150), ct).ConfigureAwait(false);
        Paso("Servidor en marcha");
    }

    public async Task PararAsync()
    {
        Paso("Parando el servidor");
        _mantenimientoLanzado = false;
        await Wsl("--terminate", NombreDistro).ConfigureAwait(false);
    }

    public async Task<string> RegistrosAsync(CancellationToken ct = default)
    {
        var r = await Linux(UsuarioLinux, new[] { "journalctl", "--user", "-u", UnidadBackend, "-n", "200", "--no-pager" }, ct: ct)
            .ConfigureAwait(false);
        return r.Salida.Trim().Length == 0 ? "(sin registros todavía)" : r.Salida;
    }

    /// <summary>Copia de seguridad de toda la distro (<c>wsl --export</c>) en la carpeta indicada. Para el servidor un momento
    /// para que la copia sea coherente y lo vuelve a arrancar si estaba en marcha.</summary>
    public async Task<string> CopiaAsync(string carpeta, CancellationToken ct = default)
    {
        Reservar();
        try
        {
            Directory.CreateDirectory(carpeta);
            var inf = await ComprobarAsync(ct).ConfigureAwait(false);
            var estabaEnMarcha = inf.Distro?.EnMarcha == true;
            var destino = Path.Combine(carpeta, $"PersonalOS-{DateTime.Now:yyyyMMdd-HHmmss}.tar");
            Paso("Parando el servidor para copiarlo");
            _mantenimientoLanzado = false;
            await Wsl("--terminate", NombreDistro).ConfigureAwait(false);
            Paso("Copiando (puede tardar varios minutos)");
            var r = await _p.EjecutarAsync(new ProcesoPeticion(_wsl, new[] { "--export", NombreDistro, destino }, Utf16: true,
                AlLinea: Escribir), ct).ConfigureAwait(false);
            if (!r.Ok) throw new ServidorException("No se pudo hacer la copia: " + Cola(r.Salida));
            Paso("Copia hecha");
            if (estabaEnMarcha) IniciarMantenimiento();
            return destino;
        }
        finally { Liberar(); }
    }

    /// <summary>Borra la distro y todo lo que hay dentro (datos incluidos). La app debe haber pedido confirmación.</summary>
    public async Task DesinstalarAsync()
    {
        Reservar();
        try
        {
            Paso("Desinstalando el servidor");
            _mantenimientoLanzado = false;
            await Wsl("--terminate", NombreDistro).ConfigureAwait(false);
            var r = await Wsl("--unregister", NombreDistro).ConfigureAwait(false);
            if (!r.Ok) throw new ServidorException("No se pudo desinstalar: " + Cola(r.Salida));
            Configurar(a => { a.Instalado = false; a.Mantener = false; a.Version = null; });
            Paso("Desinstalado");
        }
        finally { Liberar(); }
    }
}

public enum Arquitectura { X64, Arm64 }

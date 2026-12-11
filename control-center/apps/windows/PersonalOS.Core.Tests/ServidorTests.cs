using System.Net;
using System.Text;
using PersonalOS.Core.Servidor;
using Xunit;

namespace PersonalOS.Core.Tests;

public class ServidorTests
{
    private sealed class FalsoProcesos : IProcesos
    {
        public List<string> Llamadas { get; } = new();
        public Func<ProcesoPeticion, ResultadoProceso> Responder { get; set; } = _ => new ResultadoProceso(0, "");
        public int Sin { get; private set; }

        public Task<ResultadoProceso> EjecutarAsync(ProcesoPeticion p, CancellationToken ct = default)
        {
            Llamadas.Add(string.Join(' ', p.Args));
            var r = Responder(p);
            foreach (var l in r.Salida.Split('\n', StringSplitOptions.RemoveEmptyEntries)) p.AlLinea?.Invoke(l.TrimEnd('\r'));
            return Task.FromResult(r);
        }

        public Task<int> EjecutarComoAdminAsync(string exe, string argumentos, CancellationToken ct = default)
        {
            Llamadas.Add("admin " + argumentos);
            return Task.FromResult(0);
        }

        public void IniciarSinVentana(string exe, IReadOnlyList<string> args)
        {
            Sin++;
            Llamadas.Add("oculto " + string.Join(' ', args));
        }
    }

    private sealed class FalsoHttp : HttpMessageHandler
    {
        public Func<HttpRequestMessage, HttpResponseMessage> Responder { get; set; } = r => new HttpResponseMessage(HttpStatusCode.NotFound);
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(Responder(request));
    }

    private static WslServidor Crear(FalsoProcesos p, FalsoHttp h) =>
        new(p, new HttpClient(h), Path.Combine(Path.GetTempPath(), "pos-test-" + Guid.NewGuid().ToString("N")),
            arquitectura: Arquitectura.X64);

    // Lo que imprime wsl.exe: UTF-16LE con BOM. Aquí se comprueba que el decodificador de la app (Encoding.Unicode) lo lee.
    private static string Utf16(string s) => Encoding.Unicode.GetString(Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes(s)).ToArray());

    [Fact]
    public void Lee_lista_de_distros()
    {
        var salida = Utf16("  NAME            STATE           VERSION\r\n* Ubuntu          Stopped         2\r\n  PersonalOS      Running         2\r\n  docker-desktop  Stopped         2\r\n");
        var d = WslServidor.ParseDistros(salida);
        Assert.Equal(3, d.Count);
        Assert.True(d[0].Predeterminada);
        Assert.Equal("PersonalOS", d[1].Nombre);
        Assert.True(d[1].EnMarcha);
        Assert.Equal(2, d[1].Version);
        Assert.False(d[2].EnMarcha);
    }

    [Fact]
    public void Lee_lista_con_cabecera_en_otro_idioma_y_nombres_con_espacios()
    {
        var salida = "  NOMBRE      ESTADO          VERSIÓN\n* Mi Distro    En ejecución     2\n";
        // «En ejecución» son dos palabras: la versión es lo último y el estado lo penúltimo; el resto es el nombre.
        var d = WslServidor.ParseDistros(salida);
        Assert.Single(d);
        Assert.Equal("ejecución", d[0].Estado);
        Assert.Equal(2, d[0].Version);
    }

    [Fact]
    public void Lista_vacia_o_con_nulos()
    {
        Assert.Empty(WslServidor.ParseDistros(""));
        Assert.Empty(WslServidor.ParseDistros("N\0A\0\n"));
        Assert.Empty(WslServidor.ParseDistros("No hay distribuciones instaladas.\n"));
    }

    [Fact]
    public void Detecta_POS_LISTO()
    {
        Assert.Equal(8770, WslServidor.ParseListo("== uv\n== Instalación\nPOS-LISTO puerto=8770\n"));
        Assert.Equal(9000, WslServidor.ParseListo("POS-LISTO puerto=8770\nPOS-LISTO puerto=9000"));
        Assert.Null(WslServidor.ParseListo("== uv\nerror\n"));
        Assert.Equal("Node 26", WslServidor.ParsePaso("== Node 26"));
        Assert.Null(WslServidor.ParsePaso("otra cosa"));
    }

    private const string Manifiesto = """
        {"ModernDistributions":{"Ubuntu":[
          {"Name":"Ubuntu","Default":true,"Amd64Url":{"Url":"https://releases.ubuntu.com/26.04.1/a-amd64.wsl","Sha256":"AA"}},
          {"Name":"Ubuntu-26.04","Amd64Url":{"Url":"https://releases.ubuntu.com/26.04.1/u26-amd64.wsl","Sha256":"0xABCD"},"Arm64Url":{"Url":"https://cdimages.ubuntu.com/u26-arm64.wsl","Sha256":"ef01"}},
          {"Name":"Ubuntu-24.04","Amd64Url":{"Url":"https://releases.ubuntu.com/24.04.5/u24-amd64.wsl","Sha256":"bb"}}]}}
        """;

    [Fact]
    public void Elige_imagen_de_ubuntu_del_catalogo()
    {
        var x = WslServidor.ElegirImagen(Manifiesto, Arquitectura.X64);
        Assert.Equal("Ubuntu-26.04", x.Nombre);
        Assert.Equal("https://releases.ubuntu.com/26.04.1/u26-amd64.wsl", x.Url);
        Assert.Equal("abcd", x.Sha256);   // sin 0x y en minúsculas
        var a = WslServidor.ElegirImagen(Manifiesto, Arquitectura.Arm64);
        Assert.Equal("https://cdimages.ubuntu.com/u26-arm64.wsl", a.Url);
        // Sin la preferida, la LTS más nueva.
        var otra = WslServidor.ElegirImagen(Manifiesto, Arquitectura.X64, "Ubuntu-99.04");
        Assert.Equal("Ubuntu-26.04", otra.Nombre);
        Assert.Throws<ServidorException>(() => WslServidor.ElegirImagen("{}", Arquitectura.X64));
        Assert.Throws<ServidorException>(() => WslServidor.ElegirImagen(Manifiesto.Replace("https://releases", "http://releases"), Arquitectura.X64));
    }

    [Fact]
    public async Task Resuelve_la_version_a_instalar()
    {
        var p = new FalsoProcesos();
        var h = new FalsoHttp();
        var s = Crear(p, h);
        h.Responder = r => r.RequestUri!.Host == "api.github.com"
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"tag_name\":\"v0.2.0\"}") }
            : new HttpResponseMessage(HttpStatusCode.NotFound);
        Assert.Equal("v0.2.0", await s.ResolverRefAsync(null));
        Assert.Equal("rama/prueba", await s.ResolverRefAsync(" rama/prueba "));
        await Assert.ThrowsAsync<ServidorException>(() => s.ResolverRefAsync("x; rm -rf /"));
        await Assert.ThrowsAsync<ServidorException>(() => s.ResolverRefAsync("../x"));
        h.Responder = r => new HttpResponseMessage(HttpStatusCode.Forbidden);
        Assert.Equal("main", await s.ResolverRefAsync(null));
        h.Responder = r => throw new HttpRequestException("sin red");
        Assert.Equal("main", await s.ResolverRefAsync(null));
        Assert.Equal("https://raw.githubusercontent.com/badia-41v4r0/personal-os/v0.2.0/bin/pos-invitado", WslServidor.UrlScript("v0.2.0"));
    }

    [Fact]
    public async Task Estado_segun_wsl_y_salud()
    {
        var p = new FalsoProcesos();
        var h = new FalsoHttp();
        var s = Crear(p, h);

        p.Responder = _ => new ResultadoProceso(-1, "", NoEncontrado: true);
        Assert.Equal(FaseServidor.WslFalta, (await s.ComprobarAsync()).Fase);

        p.Responder = r => r.Args[0] == "--status" ? new ResultadoProceso(1, "WSL no está instalado") : new ResultadoProceso(0, "");
        Assert.Equal(FaseServidor.WslFalta, (await s.ComprobarAsync()).Fase);

        string lista = "  NAME STATE VERSION\n* Ubuntu Stopped 2\n";
        p.Responder = r => r.Args[0] == "--status" ? new ResultadoProceso(0, "ok")
            : r.Args[0] == "--list" ? new ResultadoProceso(0, lista.Contains("PersonalOS Running") ? "PersonalOS\r\n" : "")
            : new ResultadoProceso(0, lista);
        Assert.Equal(FaseServidor.SinDistro, (await s.ComprobarAsync()).Fase);

        lista = "  NAME STATE VERSION\n  PersonalOS Stopped 2\n";
        Assert.Equal(FaseServidor.SinInstalar, (await s.ComprobarAsync()).Fase);

        s.Configurar(a => a.Instalado = true);
        Assert.Equal(FaseServidor.Parado, (await s.ComprobarAsync()).Fase);

        lista = "  NAME STATE VERSION\n  PersonalOS Running 2\n";
        Assert.Equal(FaseServidor.Arrancando, (await s.ComprobarAsync()).Fase);

        h.Responder = r => r.RequestUri!.AbsolutePath == "/api/v1/health" ? new HttpResponseMessage(HttpStatusCode.OK) : new HttpResponseMessage(HttpStatusCode.NotFound);
        var inf = await s.ComprobarAsync();
        Assert.Equal(FaseServidor.EnMarcha, inf.Fase);
        Assert.Equal("http://127.0.0.1:8770/", inf.Url.ToString());
    }

    [Fact]
    public async Task Instala_pos_ejecutando_el_script_y_guarda_el_puerto()
    {
        var p = new FalsoProcesos();
        var h = new FalsoHttp
        {
            Responder = r => r.RequestUri!.Host == "api.github.com"
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"tag_name\":\"v0.1.1\"}") }
                : new HttpResponseMessage(HttpStatusCode.NotFound),
        };
        var s = Crear(p, h);
        var pasos = new List<string>();
        s.PasoCambiado += pasos.Add;
        p.Responder = r => r.Args.Contains("/tmp/pos-script.sh") && r.Args.Contains("pos")
            ? new ResultadoProceso(0, "== Paquetes del sistema\n== Instalación\nPOS-LISTO puerto=8801\n")
            : new ResultadoProceso(0, "listo");
        await s.InstalarPosAsync(null);
        Assert.Contains("Paquetes del sistema", pasos);
        Assert.Contains("Instalación", pasos);
        Assert.Equal(8801, s.Ajustes.Puerto);
        Assert.True(s.Ajustes.Instalado);
        Assert.Equal("v0.1.1", s.Ajustes.Version);
        Assert.Contains(p.Llamadas, l => l.StartsWith("-d PersonalOS -u pos -- bash /tmp/pos-script.sh"));
    }

    [Fact]
    public async Task Fallo_de_instalacion_se_nota_y_no_marca_instalado()
    {
        var p = new FalsoProcesos();
        var s = Crear(p, new FalsoHttp());
        p.Responder = r => r.Args.Contains("pos") && r.Args.Contains("/tmp/pos-script.sh")
            ? new ResultadoProceso(1, "== uv\nfallo de red\n") : new ResultadoProceso(0, "listo");
        var e = await Assert.ThrowsAsync<ServidorException>(() => s.InstalarPosAsync("main"));
        Assert.Contains("fallo de red", e.Message);
        Assert.False(s.Ajustes.Instalado);
        // Sale 0 pero sin «POS-LISTO»: tampoco vale.
        p.Responder = _ => new ResultadoProceso(0, "== uv\n");
        await Assert.ThrowsAsync<ServidorException>(() => s.InstalarPosAsync("main"));
    }

    [Fact]
    public async Task Parar_arrancar_y_desinstalar_usan_wsl()
    {
        var p = new FalsoProcesos();
        var h = new FalsoHttp { Responder = r => new HttpResponseMessage(HttpStatusCode.OK) };
        var s = Crear(p, h);
        await s.ArrancarAsync();
        Assert.Equal(1, p.Sin);
        Assert.Contains("oculto -d PersonalOS -u pos -- sleep infinity", p.Llamadas);
        await s.PararAsync();
        Assert.Contains("--terminate PersonalOS", p.Llamadas);
        s.Configurar(a => a.Instalado = true);
        await s.DesinstalarAsync();
        Assert.Contains("--unregister PersonalOS", p.Llamadas);
        Assert.False(s.Ajustes.Instalado);
    }

    [Fact]
    public async Task Ajustes_se_guardan_y_se_leen()
    {
        var p = new FalsoProcesos();
        var s = Crear(p, new FalsoHttp());
        s.Configurar(a => { a.Puerto = 9001; a.Mantener = true; });
        var otra = AjustesServidor.Leer(s.ArchivoAjustes);
        Assert.Equal(9001, otra.Puerto);
        Assert.True(otra.Mantener);
    }

    [Fact]
    public async Task Cambia_contrasena_con_la_cuenta()
    {
        string? ruta = null, cuerpo = null;
        var h = new FalsoHttp
        {
            Responder = r =>
            {
                ruta = r.RequestUri!.AbsolutePath;
                cuerpo = r.Content!.ReadAsStringAsync().Result;
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}") };
            },
        };
        var api = new ApiClient(new Uri("http://127.0.0.1:8770"), "tok", new HttpClient(h));
        await api.CambiarContrasenaAsync("admin", "nueva-clave-larga");
        Assert.Equal("/api/v1/auth/cuenta", ruta);
        Assert.Contains("\"nueva\":\"nueva-clave-larga\"", cuerpo);
        Assert.Contains("\"actual\":\"admin\"", cuerpo);
    }
}

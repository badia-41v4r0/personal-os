using System.Diagnostics;
using System.Text;

namespace PersonalOS.Core.Servidor;

/// <summary>Una orden a un programa externo. <see cref="Utf16"/> es para los comandos de gestión de <c>wsl.exe</c> (su salida
/// es UTF-16LE); lo que se ejecuta dentro de la distro sale en UTF-8.</summary>
public sealed record ProcesoPeticion(string Exe, IReadOnlyList<string> Args, bool Utf16 = false, string? Entrada = null,
    Action<string>? AlLinea = null);

/// <summary>Resultado de un proceso. <see cref="NoEncontrado"/>: el programa no existe en este equipo.</summary>
public sealed record ResultadoProceso(int Codigo, string Salida, bool NoEncontrado = false)
{
    public bool Ok => Codigo == 0 && !NoEncontrado;
}

/// <summary>Lanzador de procesos inyectable: en la app es <see cref="ProcesosReales"/>; en las pruebas, uno falso.</summary>
public interface IProcesos
{
    Task<ResultadoProceso> EjecutarAsync(ProcesoPeticion p, CancellationToken ct = default);

    /// <summary>Ejecuta con permisos de administrador (aviso UAC). Devuelve el código de salida, o -1 si el usuario canceló.</summary>
    Task<int> EjecutarComoAdminAsync(string exe, string argumentos, CancellationToken ct = default);

    /// <summary>Lanza un proceso sin ventana y sin esperar (mantiene viva la distro). No muere al cerrar la app.</summary>
    void IniciarSinVentana(string exe, IReadOnlyList<string> args);
}

public sealed class ProcesosReales : IProcesos
{
    public async Task<ResultadoProceso> EjecutarAsync(ProcesoPeticion p, CancellationToken ct = default)
    {
        var enc = p.Utf16 ? Encoding.Unicode : new UTF8Encoding(false);
        var psi = new ProcessStartInfo(p.Exe)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = enc,
            StandardErrorEncoding = enc,
            StandardInputEncoding = new UTF8Encoding(false),
        };
        foreach (var a in p.Args) psi.ArgumentList.Add(a);

        var salida = new StringBuilder();
        var cerrojo = new object();
        void Recibir(string? linea)
        {
            if (linea is null) return;
            linea = Texto.Limpiar(linea);
            lock (cerrojo)
            {
                salida.AppendLine(linea);
                p.AlLinea?.Invoke(linea);
            }
        }

        using var proc = new Process { StartInfo = psi, EnableRaisingEvents = true };
        proc.OutputDataReceived += (s, e) => Recibir(e.Data);
        proc.ErrorDataReceived += (s, e) => Recibir(e.Data);
        try
        {
            proc.Start();
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return new ResultadoProceso(-1, "", NoEncontrado: true);
        }
        proc.BeginOutputReadLine();
        proc.BeginErrorReadLine();
        try
        {
            if (p.Entrada is not null) await proc.StandardInput.WriteAsync(p.Entrada.Replace("\r\n", "\n")).ConfigureAwait(false);
            proc.StandardInput.Close();
        }
        catch (IOException) { /* el proceso terminó antes de leer todo */ }

        using var reg = ct.Register(() => { try { proc.Kill(true); } catch { } });
        await proc.WaitForExitAsync().ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        proc.WaitForExit();   // vacía las colas de salida asíncronas
        lock (cerrojo) return new ResultadoProceso(proc.ExitCode, salida.ToString());
    }

    public async Task<int> EjecutarComoAdminAsync(string exe, string argumentos, CancellationToken ct = default)
    {
        var psi = new ProcessStartInfo(exe, argumentos) { UseShellExecute = true, Verb = "runas" };
        try
        {
            using var proc = Process.Start(psi);
            if (proc is null) return -1;
            await proc.WaitForExitAsync(ct).ConfigureAwait(false);
            return proc.ExitCode;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return -1;   // el usuario rechazó el aviso de administrador
        }
    }

    public void IniciarSinVentana(string exe, IReadOnlyList<string> args)
    {
        var psi = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true };
        foreach (var a in args) psi.ArgumentList.Add(a);
        Process.Start(psi)?.Dispose();
    }
}

public static class Texto
{
    /// <summary>Quita NUL, BOM y secuencias de color ANSI de una línea de salida.</summary>
    public static string Limpiar(string s)
    {
        s = s.Replace("\0", "").Replace("﻿", "").TrimEnd('\r');
        return System.Text.RegularExpressions.Regex.Replace(s, "\u001b\\[[0-9;?]*[A-Za-z]", "");
    }
}

using Microsoft.UI.Xaml.Controls;
using PersonalOS.Core;

namespace PersonalOS.App.Views;

/// <summary>Base de las pantallas: se suscribe a los eventos del modelo mientras está en pantalla.</summary>
public abstract class PaginaBase : Page
{
    protected static AppModel M => App.Model;

    protected PaginaBase()
    {
        Background = Calma.Bg;
        Loaded += (_, _) => AlMostrar();
        Unloaded += (_, _) => AlOcultar();
    }

    protected virtual void AlMostrar() { }
    protected virtual void AlOcultar() { }

    /// <summary>Lanza una tarea desde un evento de la interfaz sin que una excepción tumbe la app.</summary>
    protected async void Lanzar(Func<Task> tarea)
    {
        try { await tarea(); }
        catch (Exception e) { M.Mensaje(e); }
    }
}

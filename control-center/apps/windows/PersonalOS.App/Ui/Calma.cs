using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace PersonalOS.App;

/// <summary>Paleta «Calma» del diseño aprobado (privado/diseno/6-fusion.html), claro y oscuro.
/// El tema se lee al arrancar la app (sigue al de Windows); los mismos valores están en App.xaml.</summary>
public static class Calma
{
    private static bool Oscuro => Application.Current.RequestedTheme == ApplicationTheme.Dark;

    private static SolidColorBrush B(uint claro, uint oscuro, byte alfaOscuro = 255)
    {
        var v = Oscuro ? oscuro : claro;
        return new SolidColorBrush(Windows.UI.Color.FromArgb(Oscuro ? alfaOscuro : (byte)255,
            (byte)((v >> 16) & 0xFF), (byte)((v >> 8) & 0xFF), (byte)(v & 0xFF)));
    }

    public static Brush Bg => B(0xF7F4EF, 0x161513);
    public static Brush Surface => B(0xFFFDFA, 0x201E1B);
    public static Brush Fill => B(0xEFEAE2, 0x2A2723);
    public static Brush Line => B(0xE6E0D6, 0x2F2B27);
    public static Brush Line2 => B(0xD8D0C4, 0x3E3A34);
    public static Brush T3 => B(0xA0978A, 0x7A7368);
    public static Brush T2 => B(0x6F675D, 0xA89F93);
    public static Brush Ink => B(0x2B2723, 0xEEE8DF);

    public static Brush Acc => B(0x557A66, 0x8FBA9F);
    public static Brush AccInk => B(0x3F6151, 0xA9CDB6);
    public static Brush AccSoft => B(0xE4ECE5, 0x8FBA9F, 36);
    public static Brush Warn => B(0xA8742A, 0xD9A65A);
    public static Brush WarnSoft => B(0xF4EAD8, 0xD9A65A, 36);
    public static Brush Info => B(0x4D7192, 0x8DB0D1);
    public static Brush InfoSoft => B(0xE2EAF1, 0x8DB0D1, 36);
    public static Brush Plum => B(0x866589, 0xC2A3C5);
    public static Brush PlumSoft => B(0xEFE6EF, 0xC2A3C5, 36);
    public static Brush Bad => B(0xB0503C, 0xE08A76);
    public static Brush BadSoft => B(0xF5E2DC, 0xE08A76, 36);

    // La portada «Periódico»: papel y rojo de cabecera.
    public static Brush Paper => B(0xF4EEE1, 0x1B1916);
    public static Brush Red => B(0xAE2418, 0xE0705F);
    public static Brush RedSoft => B(0xF5E2DC, 0xE0705F, 30);

    public static Brush Blanco => new SolidColorBrush(Microsoft.UI.Colors.White);

    public static (Brush Fondo, Brush Texto) De(Tono t) => t switch
    {
        Tono.Acc => (AccSoft, AccInk),
        Tono.Warn => (WarnSoft, Warn),
        Tono.Info => (InfoSoft, Info),
        Tono.Plum => (PlumSoft, Plum),
        Tono.Bad => (BadSoft, Bad),
        _ => (Fill, T2),
    };
}

public enum Tono { Acc, Warn, Info, Plum, Bad, Neutro }

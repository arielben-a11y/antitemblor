using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace Antitemblor.App;

/// Aspecto de la app (0.5): tarjetas blancas sobre fondo claro, un solo verde, íconos de Windows y botones grandes.
/// Todo lo que se toca mide al menos 64 px de alto y tiene aire alrededor: con temblor, errarle a un botón cuesta caro.
static class Estilo
{
    static SolidColorBrush C(uint rgb) { var b = new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb)); b.Freeze(); return b; }

    public static readonly SolidColorBrush Verde = C(0x1E6B45), VerdeOscuro = C(0x15522F), VerdeMuyOscuro = C(0x0F3D23),
        VerdeClaro = C(0xE4F3EA), VerdeMedio = C(0xC9E7D4), Fondo = C(0xF3F5F4), Tarjeta = C(0xFFFFFF), Texto = C(0x1F2A24),
        Gris = C(0x5E6B64), GrisClaro = C(0xE9EDEB), Borde = C(0xD9E1DC), Ambar = C(0xFFF1C2), AmbarBorde = C(0xC98A0B);

    /// Íconos de Windows 11 (Segoe Fluent Icons) con los de Windows 10 (Segoe MDL2 Assets) de respaldo: mismos códigos.
    public static readonly FontFamily Iconos = new("Segoe Fluent Icons, Segoe MDL2 Assets");
    public const string Check = "", Play = "", Atencion = "", Compartir = "", Ajustes = "",
        Abajo = "", Arriba = "", Derecha = "", Info = "", Apagado = "";

    public static TextBlock Icono(string glifo, double tam, Brush color) => new()
    {
        Text = glifo, FontFamily = Iconos, FontSize = tam, Foreground = color,
        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
    };

    /// Tarjeta blanca con sombra suave.
    public static Border Tarjeta_(UIElement hijo, Thickness? relleno = null) => new()
    {
        Background = Tarjeta, CornerRadius = new CornerRadius(20), Padding = relleno ?? new Thickness(28),
        Margin = new Thickness(0, 0, 0, 16), Child = hijo,
        Effect = new DropShadowEffect { BlurRadius = 24, ShadowDepth = 3, Direction = 270, Opacity = 0.10, Color = Colors.Black },
    };

    /// El logo: cuadrado verde redondeado con una flecha de mouse blanca y dos rayitas de "quieta".
    public static FrameworkElement Logo(double tam)
    {
        var fondo = new Border
        {
            Width = tam, Height = tam, CornerRadius = new CornerRadius(tam * 0.26),
            Background = new LinearGradientBrush(Color.FromRgb(0x2A, 0x8A, 0x5B), Color.FromRgb(0x15, 0x52, 0x2F), 45),
        };
        var flecha = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M 0,0 L 0,17 L 4.6,12.6 L 7.6,19.6 L 10.6,18.3 L 7.6,11.4 L 13.6,11.4 Z"),
            Fill = Brushes.White, Stretch = Stretch.Uniform, Height = tam * 0.56,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(tam * 0.08, 0, 0, 0),
        };
        var g = new Grid { Width = tam, Height = tam };
        g.Children.Add(fondo); g.Children.Add(flecha);
        return g;
    }

    /// Ícono de la ventana (barra de tareas y título): el logo en verde con la ayuda prendida, en gris con la ayuda apagada.
    /// Se dibuja en una imagen de 64 px; el .exe y el acceso directo siguen con el ícono verde de siempre.
    public static ImageSource IconoVentana(bool prendida)
    {
        const int t = 64;
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            var fondo = prendida ? new LinearGradientBrush(Color.FromRgb(0x2A, 0x8A, 0x5B), Color.FromRgb(0x15, 0x52, 0x2F), 45)
                                 : new LinearGradientBrush(Color.FromRgb(0xA3, 0xAB, 0xA7), Color.FromRgb(0x6B, 0x74, 0x70), 45);
            dc.DrawRoundedRectangle(fondo, null, new Rect(0, 0, t, t), t * 0.26, t * 0.26);
            var flecha = Geometry.Parse("M 0,0 L 0,17 L 4.6,12.6 L 7.6,19.6 L 10.6,18.3 L 7.6,11.4 L 13.6,11.4 Z").Clone();
            double k = t * 0.56 / 19.6;
            flecha.Transform = new MatrixTransform(k, 0, 0, k, (t - 13.6 * k) / 2 + t * 0.04, (t - 19.6 * k) / 2);
            dc.DrawGeometry(Brushes.White, null, flecha);
        }
        var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap(t, t, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(dv);
        bmp.Freeze();
        return bmp;
    }

    /// Marca chica para el ícono de la barra de tareas (se ve aunque la ventana esté minimizada):
    /// círculo verde con tilde si la ayuda está prendida, gris con una raya si está apagada. Dibujada, sin depender de fuentes.
    public static ImageSource MarcaBarra(bool prendida)
    {
        var g = new DrawingGroup();
        var circulo = new EllipseGeometry(new Point(8, 8), 7.2, 7.2);
        g.Children.Add(new GeometryDrawing(prendida ? Verde : C(0x7D8782), new Pen(Brushes.White, 1.4), circulo));
        var trazo = new Pen(Brushes.White, 2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        var dibujo = prendida ? Geometry.Parse("M 4.6,8.3 L 7,10.6 L 11.4,5.6") : Geometry.Parse("M 4.8,8 L 11.2,8");
        g.Children.Add(new GeometryDrawing(null, trazo, dibujo));
        var imagen = new DrawingImage(g);
        imagen.Freeze();
        return imagen;
    }

    // Plantilla de botón: un borde redondeado que toma fondo y borde del botón; al pasar el mouse cambia de color,
    // con el teclado se marca con un borde grueso, y apretado se oscurece. Una por cada combinación de colores.
    static ControlTemplate Plantilla(Brush fondoEncima, Brush bordeEncima, double radio)
    {
        var borde = new FrameworkElementFactory(typeof(Border), "borde");
        borde.SetValue(Border.CornerRadiusProperty, new CornerRadius(radio));
        borde.SetValue(Border.BorderThicknessProperty, new Thickness(2));
        borde.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        borde.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        borde.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        var contenido = new FrameworkElementFactory(typeof(ContentPresenter));
        contenido.SetBinding(FrameworkElement.HorizontalAlignmentProperty, new System.Windows.Data.Binding("HorizontalContentAlignment") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        contenido.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        borde.AppendChild(contenido);
        var t = new ControlTemplate(typeof(Button)) { VisualTree = borde };
        var encima = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        encima.Setters.Add(new Setter(Border.BackgroundProperty, fondoEncima, "borde"));
        encima.Setters.Add(new Setter(Border.BorderBrushProperty, bordeEncima, "borde"));
        var teclado = new Trigger { Property = UIElement.IsKeyboardFocusedProperty, Value = true };
        teclado.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(4), "borde"));
        teclado.Setters.Add(new Setter(Border.BorderBrushProperty, VerdeMuyOscuro, "borde"));
        var apretado = new Trigger { Property = System.Windows.Controls.Primitives.ButtonBase.IsPressedProperty, Value = true };
        apretado.Setters.Add(new Setter(UIElement.OpacityProperty, 0.85, "borde"));
        t.Triggers.Add(encima); t.Triggers.Add(teclado); t.Triggers.Add(apretado);
        return t;
    }

    static readonly ControlTemplate PlantillaPrincipal = Plantilla(VerdeOscuro, VerdeOscuro, 14);
    static readonly ControlTemplate PlantillaSecundaria = Plantilla(VerdeClaro, Verde, 14);
    static readonly ControlTemplate PlantillaFila = Plantilla(VerdeClaro, Verde, 16);

    static Button Nuevo(ControlTemplate t, object contenido, Action accion)
    {
        var b = new Button { Template = t, Content = contenido, Cursor = System.Windows.Input.Cursors.Hand, FocusVisualStyle = null };
        b.Click += (_, _) => accion();
        return b;
    }

    /// Botón grande de texto: verde lleno (lo que se espera que toque) o blanco con borde.
    public static Button Boton(string texto, Action accion, bool principal = false)
    {
        var b = Nuevo(principal ? PlantillaPrincipal : PlantillaSecundaria,
            new TextBlock { Text = texto, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, FontWeight = FontWeights.SemiBold }, accion);
        b.Padding = new Thickness(28, 18, 28, 18);
        b.MinHeight = 68;
        b.HorizontalContentAlignment = HorizontalAlignment.Center;
        Pintar(b, principal);
        return b;
    }

    public static void Pintar(Button b, bool principal)
    {
        b.Template = principal ? PlantillaPrincipal : PlantillaSecundaria;
        b.Background = principal ? Verde : Tarjeta;
        b.BorderBrush = principal ? Verde : Borde;
        b.Foreground = principal ? Brushes.White : Texto;
    }

    public static void Texto_(Button b, string texto) => ((TextBlock)b.Content).Text = texto;

    /// Fila grande con ícono, título, una línea de explicación y una flechita: la forma de las acciones de la pantalla principal.
    public sealed class Fila
    {
        public readonly Button Boton;
        public readonly TextBlock Titulo, Explicacion;
        readonly Border circulo;
        readonly TextBlock icono;

        public Fila(string glifo, string titulo, string explicacion, Action accion, double letra)
        {
            circulo = new Border { Width = 52, Height = 52, CornerRadius = new CornerRadius(26), Background = VerdeClaro, Margin = new Thickness(0, 0, 18, 0) };
            icono = Icono(glifo, 24, Verde);
            circulo.Child = icono;
            Titulo = new TextBlock { Text = titulo, FontWeight = FontWeights.SemiBold, Foreground = Texto, TextWrapping = TextWrapping.Wrap };
            Explicacion = new TextBlock { Text = explicacion, FontSize = letra * 0.7, Foreground = Gris, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) };
            var textos = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            textos.Children.Add(Titulo);
            if (explicacion.Length > 0) textos.Children.Add(Explicacion);
            var flecha = Icono(Derecha, 18, Gris);
            flecha.Margin = new Thickness(12, 0, 0, 0);
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(textos, 1); Grid.SetColumn(flecha, 2);
            g.Children.Add(circulo); g.Children.Add(textos); g.Children.Add(flecha);
            Boton = Nuevo(PlantillaFila, g, accion);
            System.Windows.Automation.AutomationProperties.SetName(Boton, titulo); // lo que dice el lector de pantalla
            Boton.Padding = new Thickness(18, 16, 22, 16);
            Boton.MinHeight = 84;
            Boton.Margin = new Thickness(0, 0, 0, 12);
            Boton.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            Resaltar(false);
        }

        /// Resaltada (amarilla): el recordatorio de mandar el archivo.
        public void Resaltar(bool si)
        {
            Boton.Background = si ? Ambar : Tarjeta;
            Boton.BorderBrush = si ? AmbarBorde : Borde;
            circulo.Background = si ? Brushes.White : VerdeClaro;
            icono.Foreground = si ? AmbarBorde : Verde;
        }

        public bool Resaltada => Boton.Background == Ambar;
    }

    /// Fila de ajuste: texto a la izquierda y "SÍ"/"NO" en una pastilla a la derecha. Tocarla cambia el valor.
    public sealed class Opcion
    {
        public readonly Button Boton;
        readonly TextBlock texto, valor;
        readonly Border pastilla;

        public Opcion(string titulo, Action accion, double letra)
        {
            texto = new TextBlock { Text = titulo, Foreground = Texto, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, FontSize = letra };
            valor = new TextBlock { FontWeight = FontWeights.Bold, FontSize = letra * 0.9, HorizontalAlignment = HorizontalAlignment.Center };
            pastilla = new Border { CornerRadius = new CornerRadius(14), Padding = new Thickness(14, 4, 14, 4), MinWidth = 64, Margin = new Thickness(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Child = valor };
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(pastilla, 1);
            g.Children.Add(texto); g.Children.Add(pastilla);
            Boton = Nuevo(PlantillaFila, g, accion);
            System.Windows.Automation.AutomationProperties.SetName(Boton, titulo); // lo que dice el lector de pantalla
            Boton.Padding = new Thickness(20, 14, 20, 14);
            Boton.MinHeight = 64;
            Boton.Margin = new Thickness(0, 0, 0, 10);
            Boton.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            Boton.Background = Tarjeta; Boton.BorderBrush = Borde;
        }

        /// null: fila de acción sin SÍ/NO (por ejemplo "Borrar mis grabaciones").
        public void Valor(bool? si)
        {
            pastilla.Visibility = si is null ? Visibility.Collapsed : Visibility.Visible;
            valor.Text = si == true ? "SÍ" : "NO";
            valor.Foreground = si == true ? Brushes.White : Gris;
            pastilla.Background = si == true ? Verde : GrisClaro;
        }

        public string ValorTexto => valor.Text;
    }
}

using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Antitemblor.Motor;

namespace Antitemblor.App;

sealed partial class VentanaPrincipal : Window
{
    // Puntos de extensión para una variante propia (compilar con -p:Familia=true). Sin implementación no hacen nada.
    partial void AgregarAcciones(StackPanel acciones, Configuracion cfg, Grabadora grabadora, Action<string> avisar, double letra);
    partial void DespuesDeEmpezar(Configuracion cfg, Grabadora grabadora);
    partial void TextoDeDatos(ref string texto);

    bool saliendo;
    readonly TextBlock titulo;

    /// Restaura y trae al frente (al abrir el programa otra vez, o para el recordatorio).
    public void Traer()
    {
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
    }

    /// Un punto de la pantalla (en píxeles) donde hacer clic no hace nada: el título. Lo usa la autoprueba.
    public Point PuntoSeguro() => titulo.PointToScreen(new Point(titulo.ActualWidth / 2, titulo.ActualHeight / 2));

    public VentanaPrincipal(Configuracion cfg, Grabadora grabadora, GanchoMouse gancho)
    {
        double letra = cfg.Interfaz.TamanoLetra, chica = letra * 0.72;
        Title = $"Antitemblor {typeof(VentanaPrincipal).Assembly.GetName().Version?.ToString(3)}"; // con la versión: una foto de la ventana dice cuál tiene
        FontSize = letra;
        FontFamily = new FontFamily("Segoe UI");
        SizeToContent = SizeToContent.WidthAndHeight;
        MaxHeight = SystemParameters.WorkArea.Height; // en pantallas chicas aparece la barra para bajar
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ResizeMode = ResizeMode.CanMinimize;
        Background = new SolidColorBrush(Color.FromRgb(0xF6, 0xF8, 0xF7));

        // La X minimiza: si se cierra, deja de ayudar. Se cierra de verdad desde "Más opciones", al apagar Windows, al desinstalar, o si todavía no tocó Empezar.
        Closing += (_, e) => { if (saliendo || Datos.PrimeraVez) return; e.Cancel = true; WindowState = WindowState.Minimized; };
        Application.Current.SessionEnding += (_, _) => saliendo = true;

        // Si la ventana crece (al abrir las opciones o con un aviso), se corre para quedar entera en la pantalla.
        SizeChanged += (_, _) =>
        {
            if (WindowState != WindowState.Normal || !IsLoaded) return;
            var area = SystemParameters.WorkArea;
            Left = Math.Max(area.Left, Math.Min(Left, area.Right - ActualWidth));
            Top = Math.Max(area.Top, Math.Min(Top, area.Bottom - ActualHeight));
        };

        double escala = 1;
        Loaded += (_, _) => escala = VisualTreeHelper.GetDpi(this).DpiScaleX;
        grabadora.Metadatos = () => Datos.Metadatos(escala);

        string version = typeof(VentanaPrincipal).Assembly.GetName().Version?.ToString(3) ?? "";
        TaskbarItemInfo = new System.Windows.Shell.TaskbarItemInfo();
        Background = Estilo.Fondo;
        Foreground = Estilo.Texto;
        const double ancho = 500; // ancho de cada columna

        // Aviso: aparece solo cuando hay algo que contar, en una franja verde clara con un ícono.
        var avisoTexto = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = chica, Foreground = Estilo.VerdeMuyOscuro, VerticalAlignment = VerticalAlignment.Center };
        var avisoFila = new DockPanel();
        var avisoIcono = Estilo.Icono(Estilo.Info, 22, Estilo.Verde);
        avisoIcono.Margin = new Thickness(0, 0, 14, 0);
        DockPanel.SetDock(avisoIcono, Dock.Left);
        avisoFila.Children.Add(avisoIcono); avisoFila.Children.Add(avisoTexto);
        var aviso = new Border { Background = Estilo.VerdeClaro, CornerRadius = new CornerRadius(14), Padding = new Thickness(18, 14, 18, 14), Margin = new Thickness(0, 0, 0, 16), Child = avisoFila, Visibility = Visibility.Collapsed };
        void Avisar(string s) { avisoTexto.Text = s; aviso.Visibility = s.Length > 0 ? Visibility.Visible : Visibility.Collapsed; }

        // Tarjeta de la ayuda: lo más importante, arriba y grande. Un círculo dice de un vistazo si está prendida.
        var estadoCirculo = new Border { Width = 64, Height = 64, CornerRadius = new CornerRadius(32), Margin = new Thickness(0, 0, 20, 0), VerticalAlignment = VerticalAlignment.Top };
        var estadoIcono = Estilo.Icono(Estilo.Check, 30, Brushes.White);
        estadoCirculo.Child = estadoIcono;
        var cartelTitulo = new TextBlock { TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.Bold, FontSize = letra * 1.05 };
        var cartelTexto = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = chica, Foreground = Estilo.Gris, Margin = new Thickness(0, 6, 0, 0) };
        var atajo = new TextBlock { FontSize = chica * 0.85, Foreground = Estilo.Gris, Margin = new Thickness(0, 12, 0, 0), HorizontalAlignment = HorizontalAlignment.Center,
                                    Text = gancho.AtajoListo ? "Atajo para prenderla o apagarla: Ctrl + Alt + A" : "" };
        var textosEstado = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        textosEstado.Children.Add(cartelTitulo); textosEstado.Children.Add(cartelTexto);
        var filaEstado = new DockPanel { Margin = new Thickness(0, 0, 0, 22) };
        DockPanel.SetDock(estadoCirculo, Dock.Left);
        filaEstado.Children.Add(estadoCirculo); filaEstado.Children.Add(textosEstado);
        Button? botonAyuda = null;
        void PintarAyuda()
        {
            bool si = gancho.Ayuda;
            cartelTitulo.Text = si ? "La ayuda está PRENDIDA" : "La ayuda está APAGADA";
            cartelTitulo.Foreground = si ? Estilo.VerdeMuyOscuro : Estilo.Texto;
            cartelTexto.Text = si ? "Cuando apuntás, la flecha se mueve más tranquila. Cuando apretás el botón, se queda quieta para que el clic caiga donde apuntaste."
                                  : "La flecha se mueve como siempre, sin ayuda.";
            estadoCirculo.Background = si ? Estilo.Verde : Estilo.GrisClaro;
            estadoIcono.Text = si ? Estilo.Check : Estilo.Apagado;
            estadoIcono.Foreground = si ? Brushes.White : Estilo.Gris;
            Estilo.Texto_(botonAyuda!, si ? "Apagar la ayuda" : "Prender la ayuda");
            Estilo.Pintar(botonAyuda!, principal: !si);
            // En la barra de tareas: marca verde o gris sobre el ícono, y el estado en el título (aparece al pasar el mouse).
            Icon = Estilo.IconoVentana(si); // el ícono entero cambia de color: verde prendida, gris apagada
            TaskbarItemInfo.Overlay = Estilo.MarcaBarra(si);
            TaskbarItemInfo.Description = si ? "Ayuda prendida" : "Ayuda apagada";
            Title = $"Antitemblor {version} · ayuda {(si ? "prendida" : "apagada")}";
        }
        void CambiarAyuda(bool si)
        {
            gancho.Ayuda = si;
            try { Datos.Ayuda = si; } catch (Exception e) { Datos.Error("guardar ayuda", e.Message); }
            Datos.Anotar(si ? "ayuda prendida" : "ayuda apagada");
            PintarAyuda();
            Avisar(si ? "Prendí la ayuda." : "Apagué la ayuda. Para volver a prenderla, tocá el botón verde.");
        }
        botonAyuda = Estilo.Boton("", () => CambiarAyuda(!gancho.Ayuda));
        gancho.CambioAyuda += () => Dispatcher.BeginInvoke(() => CambiarAyuda(gancho.Ayuda)); // el atajo ya la cambió en el gancho
        var dentroCartel = new StackPanel();
        dentroCartel.Children.Add(filaEstado); dentroCartel.Children.Add(botonAyuda); dentroCartel.Children.Add(atajo);
        var cartel = Estilo.Tarjeta_(dentroCartel);
        PintarAyuda();

        // Más opciones: lo que casi nunca hace falta, cerrado para que no se toque sin querer.
        Estilo.Opcion? observar = null, inicio = null, ajuste = null;
        void PintarOpciones()
        {
            observar!.Valor(grabadora.Observando);
            inicio!.Valor(Datos.ArrancaConWindows);
            ajuste!.Valor(Datos.AjusteWindows);
        }
        observar = new Estilo.Opcion("Aprender de mi uso", () =>
        {
            grabadora.Observando = !grabadora.Observando;
            Datos.Observando = grabadora.Observando;
            PintarOpciones();
            Avisar(grabadora.Observando ? "Ahora guardo cómo se mueve el mouse cuando hacés clic. Nunca guardo lo que escribís." : "Dejé de guardar cómo usás el mouse.");
        }, chica);
        ajuste = new Estilo.Opcion("Mouse de Windows ajustado para el temblor", () =>
        {
            try
            {
                if (Datos.AjusteWindows) Datos.SacarAjusteWindows(); else Datos.PonerAjusteWindows(cfg.ClicFirme.MargenArrastreWindowsPx);
                Avisar(Datos.AjusteWindows ? "Ajusté el mouse de Windows: sin precisión mejorada y con más margen al hacer clic." : "Dejé el mouse de Windows como estaba antes.");
            }
            catch (Exception e) { Datos.Error("ajuste de Windows", e); Avisar("No pude cambiar el ajuste del mouse de Windows."); }
            PintarOpciones();
        }, chica);
        inicio = new Estilo.Opcion("Abrir al prender la computadora", () =>
        {
            Datos.ArrancaConWindows = !Datos.ArrancaConWindows;
            PintarOpciones();
        }, chica);
        var borrar = new Estilo.Opcion("Borrar mis grabaciones", () =>
        {
            if (MessageBox.Show(this, "¿Seguro que querés borrar todas las grabaciones? No se pueden recuperar.", "Borrar",
                    MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            Datos.Borrar();
            Avisar("Borré todas las grabaciones.");
        }, chica);
        borrar.Valor(null);
        var desinstalar = new Estilo.Opcion("Desinstalar", () =>
        {
            if (MessageBox.Show(this, "¿Seguro que querés sacar Antitemblor de esta computadora? Se borra el programa y todas sus grabaciones, y el mouse vuelve a como estaba.", "Desinstalar",
                    MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            Datos.Anotar("desinstalar");
            gancho.Ayuda = false;
            Datos.Desinstalar();
            saliendo = true;
            Close();
        }, chica);
        desinstalar.Valor(null);
        var cerrar = new Estilo.Opcion("Cerrar el programa", () =>
        {
            if (MessageBox.Show(this, "¿Cerrar Antitemblor? El mouse queda sin ayuda hasta que lo vuelvas a abrir.", "Cerrar",
                    MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            saliendo = true;
            Close();
        }, chica);
        cerrar.Valor(null);
        PintarOpciones();
        var opciones = new StackPanel { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 8, 0, 0) };
        foreach (var o in new[] { observar, ajuste, inicio, borrar, cerrar, desinstalar }) opciones.Children.Add(o.Boton);
        FrameworkElement cajaOpciones = opciones;
        var mas = new Estilo.Fila(Estilo.Ajustes, "Más opciones", "", () =>
            cajaOpciones.Visibility = cajaOpciones.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible, chica);
        mas.Boton.MinHeight = 64;

        // Encabezado: logo, nombre y versión (una foto de la ventana dice qué versión tiene).
        titulo = new TextBlock { Text = "Antitemblor", FontSize = letra * 1.4, FontWeight = FontWeights.Bold, Foreground = Estilo.Texto };
        var nombre = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0) };
        nombre.Children.Add(titulo);
        nombre.Children.Add(new TextBlock { Text = $"Versión {version} · ayuda para usar el mouse", FontSize = chica * 0.85, Foreground = Estilo.Gris });
        var encabezado = new DockPanel { Margin = new Thickness(4, 0, 0, 20) };
        var logo = Estilo.Logo(56);
        DockPanel.SetDock(logo, Dock.Left);
        encabezado.Children.Add(logo); encabezado.Children.Add(nombre);

        // Si la variante agrega acciones, van en una segunda columna para que todo entre sin bajar en 1080 al 125%.
        var acciones = new StackPanel();
        acciones.Children.Add(new TextBlock { Text = "Cosas para hacer", FontSize = chica, FontWeight = FontWeights.SemiBold, Foreground = Estilo.Gris, Margin = new Thickness(6, 0, 0, 14) });
        AgregarAcciones(acciones, cfg, grabadora, Avisar, letra);
        bool hayAcciones = acciones.Children.Count > 1; // además del título
        var izquierda = new StackPanel { Width = ancho };
        izquierda.Children.Add(cartel);
        izquierda.Children.Add(aviso);
        var masYOpciones = new StackPanel();
        masYOpciones.Children.Add(mas.Boton);
        if (hayAcciones) masYOpciones.Children.Add(opciones);
        mas.Boton.Margin = new Thickness(0, 0, 0, 0);
        izquierda.Children.Add(Estilo.Tarjeta_(masYOpciones, new Thickness(16)));
        var derecha = Estilo.Tarjeta_(acciones, new Thickness(20, 22, 20, 10));
        derecha.Width = ancho;
        derecha.VerticalAlignment = VerticalAlignment.Top;
        var columnas = new Grid();
        columnas.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        columnas.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(hayAcciones ? 24 : 0) });
        columnas.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(derecha, 2);
        columnas.Children.Add(izquierda);
        if (hayAcciones) columnas.Children.Add(derecha);
        else
        {
            // Sin segunda columna, las opciones se abren al costado: abajo se irían de la pantalla.
            opciones.Visibility = Visibility.Visible;
            opciones.Margin = new Thickness(0);
            var caja = Estilo.Tarjeta_(opciones, new Thickness(16, 16, 16, 6));
            caja.Width = ancho; caja.Margin = new Thickness(24, 0, 0, 0); caja.VerticalAlignment = VerticalAlignment.Top; caja.Visibility = Visibility.Collapsed;
            Grid.SetColumn(caja, 2);
            columnas.Children.Add(caja);
            cajaOpciones = caja;
        }

        var panel = new StackPanel { Margin = new Thickness(32, 26, 32, 26) };
        panel.Children.Add(encabezado);
        panel.Children.Add(columnas);
        var principal = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = panel };
        Content = principal;

        // La autoprueba necesita la ventana principal aunque la PC sea nueva.
        if (Datos.PrimeraVez && !Environment.GetCommandLineArgs().Contains("--autoprueba"))
        {
            string datos = "Para ajustarse a tu mano, guarda cómo se mueve el mouse cuando hacés clic. Nunca guarda lo que escribís. " +
                           "Todo queda en esta computadora: el programa no se conecta a internet.\n\n" +
                           "Es una herramienta de accesibilidad gratuita y sin garantía. No es un producto médico ni reemplaza a tu médico.";
            TextoDeDatos(ref datos);
            var bienvenida = new StackPanel();
            // Todo tiene que entrar sin bajar en 1080 al 125% (unos 816 px): el botón Empezar siempre a la vista.
            var saludo = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 16) };
            saludo.Children.Add(Estilo.Logo(64));
            saludo.Children.Add(new TextBlock { Text = "Hola", FontSize = letra * 1.4, FontWeight = FontWeights.Bold, Margin = new Thickness(18, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            bienvenida.Children.Add(saludo);
            bienvenida.Children.Add(new TextBlock
            {
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 22),
                FontSize = chica,
                Foreground = Estilo.Texto,
                // Herramienta de accesibilidad: no promete efectos médicos. Dice qué hace y qué guarda.
                Text = "Este programa te ayuda a usar el mouse. Cuando apuntás, la flecha se mueve más tranquila. " +
                       "Cuando apretás el botón, queda quieta para que el clic caiga donde apuntaste.\n\n" +
                       "Al tocar Empezar se instala, se abre solo al prender la computadora y ajusta el mouse de Windows para que tolere mejor el temblor. " +
                       "Todo se puede sacar desde \"Más opciones\".\n\n" + datos,
            });
            bienvenida.Children.Add(Estilo.Boton("Empezar", () =>
            {
                Datos.Instalar();
                grabadora.Observando = true;
                Datos.AjusteWindowsUnaVez(cfg.ClicFirme.MargenArrastreWindowsPx); // recién ahora: antes de Empezar no se toca nada de Windows
                PintarOpciones();
                Content = principal;
                DespuesDeEmpezar(cfg, grabadora);
                Avisar("Listo. Ya podés usar la computadora como siempre. Podés minimizar esta ventana.");
            }, principal: true));
            var marco = new StackPanel { Margin = new Thickness(28, 24, 28, 24), Width = 760 };
            marco.Children.Add(Estilo.Tarjeta_(bienvenida, new Thickness(32)));
            Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = marco };
        }
    }
}

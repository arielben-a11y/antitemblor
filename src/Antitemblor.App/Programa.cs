using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace Antitemblor.App;

static partial class Programa
{
    [STAThread]
    static void Main(string[] args)
    {
        long inicio = Stopwatch.GetTimestamp();
        bool autoprueba = args.Contains("--autoprueba"), reinicio = args.Contains("--reinicio");
        var cfg = Datos.CargarConfig();

        // Abierto desde otro lado (por ejemplo Descargas): es una versión nueva o la primera vez.
        // Cierra la que esté andando, se copia a la carpeta instalada y se abre desde ahí. Así el arranque
        // con Windows siempre abre la última versión.
        if (!autoprueba && !string.Equals(Environment.ProcessPath, Datos.Instalado, StringComparison.OrdinalIgnoreCase))
            try
            {
                foreach (var otro in Process.GetProcessesByName("Antitemblor").Where(o => o.Id != Environment.ProcessId))
                    try { otro.Kill(); otro.WaitForExit(5000); } catch { }
                Directory.CreateDirectory(Path.GetDirectoryName(Datos.Instalado)!);
                Datos.CopiarInstalado(Environment.ProcessPath!);
                try { File.Delete(Datos.Instalado + ":Zone.Identifier"); } catch { } // marca "bajado de internet": sin ella Windows no vuelve a frenar el arranque automático
                Process.Start(Datos.Instalado, args);
                return;
            }
            catch (Exception e)
            {
                Datos.Error("actualizar", e.Message); // sigue desde acá, pero avisa: si no, al reiniciar vuelve la versión vieja sin que nadie se entere
                if (!Datos.PrimeraVez)
                    MessageBox.Show("No pude instalar la versión nueva.\n\nReiniciá la computadora y volvé a abrir el archivo nuevo.", "Antitemblor");
            }

        if (!autoprueba) Datos.BorrarViejo();

        using var mostrar = new EventWaitHandle(false, EventResetMode.AutoReset, "Antitemblor_mostrar");
        using var mutex = new Mutex(false, "Antitemblor_una_instancia");
        bool unica = autoprueba; // la autoprueba corre aparte, aunque el programa ya esté abierto
        if (!unica)
            try { unica = mutex.WaitOne(reinicio ? TimeSpan.FromSeconds(cfg.Interfaz.EsperaInstanciaSeg) : TimeSpan.Zero); } // al reiniciar, espera a que termine de morir la anterior
            catch (AbandonedMutexException) { unica = true; }
        if (!unica) { mostrar.Set(); return; } // ya estaba abierto (quizás minimizado): lo trae al frente

        string latidoAnterior = File.Exists(Datos.ArchivoLatido) ? File.ReadAllText(Datos.ArchivoLatido).Trim() : "ninguno";
        Datos.Anotar($"inicio v{typeof(Programa).Assembly.GetName().Version}{(reinicio ? " (reinicio tras una caída)" : "")}{(autoprueba ? " (autoprueba)" : "")}; último latido anterior: {latidoAnterior}");

        // Si algo falla, queda anotado y el programa sigue o se vuelve a abrir solo.
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            Datos.Error("fatal", e.ExceptionObject);
            if (!autoprueba && Stopwatch.GetElapsedTime(inicio).TotalSeconds > cfg.Interfaz.ReiniciarSiVivioSeg) // evita reabrirse en bucle si falla al arrancar
                Process.Start(Environment.ProcessPath!, "--reinicio");
        };
        TaskScheduler.UnobservedTaskException += (_, e) => { Datos.Error("tarea", e.Exception); e.SetObserved(); };

        // Dibujar sin la placa de video: una ventana con botones no la necesita, y así no se cae si el driver se reinicia.
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;

        using var grabadora = new Grabadora(cfg.Grabacion) { Observando = Datos.Observando };
        // Radio del clic firme en píxeles reales (el gancho trabaja en píxeles de pantalla, la config en mm).
        double escala = GetDpiForSystem() / 96.0;
        using var gancho = new GanchoMouse(cfg.Grabacion.VigilanteMs)
        {
            RadioPx = cfg.ClicFirme.RadioMm / (25.4 / 96 / escala),
            Ayuda = Datos.Ayuda,
        };
        gancho.Evento += grabadora.Recibir;
        double mmPorPx = 25.4 / 96 / escala;
        gancho.Freno(cfg.Apuntar, mmPorPx);
        long eventosAntes = 0;
        void Ajustar()
        {
            long ahora = gancho.Eventos;
            bool usado = ahora - eventosAntes > 100; // se usó el mouse en este minuto (el temblor solo ya manda eventos: hace falta un poco más)
            eventosAntes = ahora;
            if (!autoprueba && AjusteDiario.Revisar(cfg, mmPorPx, usado, cfg.Grabacion.LatidoSeg / 60) is { } nueva) { cfg = nueva; gancho.Freno(nueva.Apuntar, mmPorPx); }
        }
        // La autoprueba no toca la PC de quien prueba. En segundo plano: Windows avisa a todos los programas y uno colgado lo demora.
        if (!autoprueba && !Datos.PrimeraVez) Task.Run(() => Datos.AjusteWindowsUnaVez(cfg.ClicFirme.MargenArrastreWindowsPx));
        try { Datos.LimpiarViejos(cfg.Grabacion.GuardarDias); } catch (Exception e) { Datos.Error("limpiar grabaciones viejas", e.Message); }

        // Latido: si el programa muere, el próximo arranque anota cuándo fue la última vez que estaba vivo.
        using var latido = new Timer(_ =>
        {
            Ajustar(); // cuenta minutos de uso; cada ajusteCadaMinutosDeUso mide su mano y ajusta
            try { File.WriteAllText(Datos.ArchivoLatido, $"{DateTime.Now:O} eventos={gancho.Eventos} clics={grabadora.Clics} gancho_repuesto={gancho.Reinstalaciones} observando={grabadora.Observando} ayuda={gancho.Ayuda} frenados={gancho.Frenados} suavizados={gancho.Suavizados} pasados_por_oculta={gancho.PasadosPorOculta} corte_apuntar={cfg.Apuntar.Filtro.MinCorteHz:F3} correa_mm={cfg.Apuntar.RadioQuietoMm:F2}"); }
            catch (IOException) { } // otro programa lo está leyendo (antivirus, el armado del archivo): se escribe al minuto siguiente
        }, null, TimeSpan.Zero, TimeSpan.FromSeconds(cfg.Grabacion.LatidoSeg));

        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        app.DispatcherUnhandledException += (_, e) => { Datos.Error("interfaz", e.Exception); e.Handled = true; };
        app.SessionEnding += (_, e) => Datos.Anotar($"cierre porque Windows se apaga o cierra sesión ({e.ReasonSessionEnding})");
        var ventana = new VentanaPrincipal(cfg, grabadora, gancho);
        new Thread(() => { while (mostrar.WaitOne()) app.Dispatcher.BeginInvoke(ventana.Traer); }) { IsBackground = true }.Start();
        if (autoprueba) ventana.Loaded += async (_, _) => await Autoprueba.Correr(ventana, gancho, grabadora, cfg);
        app.Run(ventana);
        Datos.Anotar("cierre normal");
    }
}

static partial class Programa
{
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern uint GetDpiForSystem();
}

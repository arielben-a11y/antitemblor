using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using Antitemblor.Motor;

namespace Antitemblor.App;

/// "Antitemblor.exe --autoprueba" (o autoprueba.bat): revisa sola, en una PC con Windows, lo que no se puede
/// probar desde la Mac. Mueve la flecha de a poquito y hace un solo clic real, sobre el título de su propia ventana.
static class Autoprueba
{
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    struct Entrada { [FieldOffset(0)] public int Tipo; [FieldOffset(8)] public int Dx; [FieldOffset(12)] public int Dy; [FieldOffset(20)] public uint Flags; }
    [DllImport("user32.dll")] static extern uint SendInput(uint n, Entrada[] e, int tam);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Punto p);
    struct Punto { public int X, Y; }
    [DllImport("user32.dll")] static extern int ShowCursor(bool mostrar);

    static void Mouse(uint flags, int dx = 0, int dy = 0) =>
        SendInput(1, [new Entrada { Tipo = 0, Dx = dx, Dy = dy, Flags = flags }], Marshal.SizeOf<Entrada>());
    // Teclado: en el INPUT de teclado, la tecla cae donde está Dx y las banderas donde está Dy.
    static void Tecla(int vk, bool soltar) =>
        SendInput(1, [new Entrada { Tipo = 1, Dx = vk, Dy = soltar ? 2 : 0 }], Marshal.SizeOf<Entrada>());
    static async Task Atajo()
    {
        foreach (var k in new[] { 0x11, 0x12, 0x41 }) Tecla(k, false); // Ctrl, Alt, A
        foreach (var k in new[] { 0x41, 0x12, 0x11 }) Tecla(k, true);
        await Task.Delay(400);
    }
    static Punto Flecha() { GetCursorPos(out var p); return p; }

    static async Task Mover(int veces, bool haciaUnLado = false)
    {
        for (int i = 0; i < veces; i++)
        {
            int d = haciaUnLado || i % 2 == 0 ? 5 : -5; // 5 y no menos: con la precisión mejorada prendida, Windows achica los pasos lentos // hacia un lado: la flecha tiene que terminar en otro lugar para que el vigilante lo note
            SendInput(1, [new Entrada { Tipo = 0, Dx = d, Dy = d, Flags = 1 /* MOUSEEVENTF_MOVE */ }], Marshal.SizeOf<Entrada>());
            await Task.Delay(15);
        }
    }

    /// Manda un temblor de ida y vuelta y devuelve cuánto recorrió la mano y cuánto la flecha (en píxeles).
    static async Task<(double Mano, double Flecha)> Temblar(int veces)
    {
        double mano = 0, flecha = 0;
        var antes = Flecha();
        for (int i = 0; i < veces; i++)
        {
            int dx = i % 2 == 0 ? 5 : -5, dy = i % 2 == 0 ? 4 : -4;
            Mouse(1, dx, dy);
            await Task.Delay(8);
            var f = Flecha();
            mano += Math.Sqrt(dx * dx + dy * dy);
            flecha += Math.Sqrt((f.X - antes.X) * (f.X - antes.X) + (f.Y - antes.Y) * (f.Y - antes.Y));
            antes = f;
        }
        return (mano, flecha);
    }

    public static async Task Correr(VentanaPrincipal ventana, GanchoMouse gancho, Grabadora grabadora, Configuracion cfg)
    {
        var resultados = new List<(string Que, bool Bien)>();
        void Ver(string que, bool bien) { resultados.Add((que, bien)); Datos.Anotar($"autoprueba {(bien ? "BIEN" : "FALLA")}: {que}"); }
        try
        {
            await Task.Delay(1500); // que el gancho termine de ponerse
            ventana.WindowState = WindowState.Minimized;
            await Task.Delay(1000);

            long n = gancho.Eventos;
            await Mover(40);
            await Task.Delay(300);
            Ver("con la ventana minimizada registra el mouse", gancho.Eventos - n >= 20);

            // Clic y arrastre de 3 segundos simulados adentro de la grabadora (sin clic real): prueba que se escriban al disco.
            bool observaba = grabadora.Observando;
            grabadora.Observando = true;
            string archivo = Path.Combine(Datos.Sub("uso"), $"{DateTime.Now:yyyy-MM-dd}.csv");
            long antes = File.Exists(archivo) ? new FileInfo(archivo).Length : 0;
            long t0 = Stopwatch.GetTimestamp();
            grabadora.Recibir(new EventoMouse(t0, 100, 100, 1, 0, true));
            for (int i = 1; i <= 300; i++) { grabadora.Recibir(new EventoMouse(Stopwatch.GetTimestamp(), 100 + i, 100, 0, 0, true)); await Task.Delay(10); }
            grabadora.Recibir(new EventoMouse(Stopwatch.GetTimestamp(), 400, 100, 2, 0, true));
            await Task.Delay(TimeSpan.FromMilliseconds(cfg.Grabacion.DespuesDelClicMs + 2500));
            grabadora.Observando = observaba;
            var nuevo = File.Exists(archivo) ? File.ReadAllText(archivo)[(int)Math.Min(antes, new FileInfo(archivo).Length)..] : "";
            Ver("guarda los clics en el disco", nuevo.Contains(",100,100,1,0,1"));
            Ver("guarda el arrastre entero, hasta que suelta", nuevo.Contains(",400,100,2,0,1") && nuevo.Contains(",250,100,0,0,1"));

            // Windows saca el gancho sin avisar: el vigilante tiene que darse cuenta y volver a ponerlo.
            int repuestos = gancho.Reinstalaciones;
            gancho.SimularPerdida();
            await Task.Delay(300);
            await Mover(10, haciaUnLado: true);
            await Task.Delay(TimeSpan.FromMilliseconds(cfg.Grabacion.VigilanteMs * 2 + 500));
            n = gancho.Eventos;
            await Mover(40);
            await Task.Delay(300);
            Ver("si Windows saca el gancho, el vigilante lo vuelve a poner", gancho.Reinstalaciones > repuestos && gancho.Eventos - n >= 20);

            // Clic firme, con un clic real sobre el título de la ventana (ahí no hace nada).
            ventana.Traer();
            await Task.Delay(800);
            bool ayudaAntes = gancho.Ayuda;
            gancho.Ayuda = true;
            gancho.AceptarInyectados = true;
            var p = ventana.PuntoSeguro();
            SetCursorPos((int)p.X, (int)p.Y);
            await Task.Delay(200);
            var ancla = Flecha();
            Mouse(0x0002); // apretar izquierdo
            await Task.Delay(100);
            bool quieta = true;
            for (int i = 0; i < 20; i++)
            {
                Mouse(1, i % 2 == 0 ? 4 : -4, i % 2 == 0 ? 3 : -3); // temblor
                await Task.Delay(15);
                var f = Flecha(); quieta &= f.X == ancla.X && f.Y == ancla.Y;
            }
            Ver("con la ayuda prendida, al apretar la flecha queda quieta aunque la mano tiemble", quieta);
            await Mover(30, haciaUnLado: true); // arrastre a propósito
            await Task.Delay(100);
            var lejos = Flecha();
            Ver("al arrastrar a propósito, la flecha se suelta y sigue a la mano", Math.Abs(lejos.X - ancla.X) > 20);
            Mouse(0x0004); // soltar
            await Task.Delay(100);
            gancho.Ayuda = false;
            SetCursorPos((int)p.X, (int)p.Y);
            Mouse(0x0002); await Task.Delay(50);
            await Mover(10, haciaUnLado: true);
            Mouse(0x0004); await Task.Delay(100);
            var libre = Flecha();
            Ver("con la ayuda apagada, la flecha se mueve normal con el botón apretado", Math.Abs(libre.X - ancla.X) > 10);

            // Freno al apuntar (0.4), con el botón suelto: la flecha tiembla menos y sigue a la mano al moverse rápido.
            gancho.Freno(cfg.Apuntar with { Activo = true }, gancho.MmPorPx);
            gancho.Ayuda = true;
            SetCursorPos((int)p.X, (int)p.Y);
            await Task.Delay((int)cfg.Apuntar.ReposoMs + 200);
            var (_, conFreno) = await Temblar(20);
            var desde = Flecha();
            for (int i = 0; i < 30; i++) { Mouse(1, 10, 0); await Task.Delay(8); }
            await Task.Delay(100);
            for (int i = 0; i < 10; i++) { Mouse(1, i % 2 == 0 ? 1 : -1, 0); await Task.Delay(8); } // la mano sigue apoyada: el filtro termina de llegar
            var hasta = Flecha();
            Ver("apuntando, la flecha sigue a la mano al moverse rápido", hasta.X - desde.X >= 150);
            gancho.Ayuda = false;
            SetCursorPos((int)p.X, (int)p.Y);
            await Task.Delay((int)cfg.Apuntar.ReposoMs + 200);
            var (mano, sinFreno) = await Temblar(20);
            // Se compara contra la misma mano sin ayuda: si la PC tiene la precisión mejorada, Windows cambia los pasos chicos.
            Ver("con la ayuda apagada, apuntando la flecha se mueve normal", sinFreno >= 0.6 * mano);
            Ver("apuntando, la flecha tiembla menos que la mano", sinFreno > 0 && conFreno <= 0.5 * sinFreno);
            // Flecha escondida (como cuando Windows la oculta mientras se escribe): el freno deja pasar el movimiento real
            // para que Windows la vuelva a mostrar. Antes de la 0.4.2 la flecha podía quedar invisible.
            gancho.Ayuda = true;
            SetCursorPos((int)p.X, (int)p.Y);
            await Task.Delay((int)cfg.Apuntar.ReposoMs + 200);
            long pasadosAntes = gancho.PasadosPorOculta;
            ShowCursor(false);
            double conOculta;
            try { (_, conOculta) = await Temblar(20); }
            finally { ShowCursor(true); }
            Ver("con la flecha escondida, el movimiento pasa entero (la flecha vuelve a aparecer)", gancho.PasadosPorOculta > pasadosAntes && conOculta >= 0.6 * mano);
            gancho.Ayuda = false;
            gancho.Freno(cfg.Apuntar, gancho.MmPorPx);
            gancho.AceptarInyectados = false;
            gancho.Ayuda = ayudaAntes;

            // Atajo Ctrl+Alt+A: apaga y vuelve a prender (sin hook de teclado: es un atajo registrado).
            if (!gancho.AtajoListo) Ver("el atajo Ctrl+Alt+A quedó registrado (otro programa lo usa)", false);
            else
            {
                bool ayudaPrevia = gancho.Ayuda;
                await Atajo();
                bool cambio = gancho.Ayuda != ayudaPrevia;
                await Atajo();
                Ver("el atajo Ctrl+Alt+A prende y apaga la ayuda", cambio && gancho.Ayuda == ayudaPrevia);
            }

            // Ajuste de Windows: se pone y se deshace, y la PC de quien prueba queda como estaba.
            var mouseAntes = Datos.LeerMouse();
            bool ajusteAntes = Datos.AjusteWindows;
            Datos.PonerAjusteWindows(cfg.ClicFirme.MargenArrastreWindowsPx);
            var puesto = Datos.LeerMouse();
            if (!ajusteAntes) Datos.SacarAjusteWindows();
            var despues = Datos.LeerMouse();
            Ver("el ajuste de Windows apaga la precisión mejorada y agranda el margen", !puesto.Precision && puesto.Margen >= cfg.ClicFirme.MargenArrastreWindowsPx);
            Ver("sacar el ajuste deja el mouse como estaba", ajusteAntes || despues == mouseAntes);

            // Actualizar encima de un .exe trabado y de solo lectura (pasó en una PC real).
            string carpeta = Path.Combine(Path.GetTempPath(), "antitemblor_autoprueba_actualizar");
            Directory.CreateDirectory(carpeta);
            string destino = Path.Combine(carpeta, "ping.exe"), ping = Path.Combine(Environment.SystemDirectory, "ping.exe");
            Datos.BorrarViejo(destino);
            if (File.Exists(destino)) { File.SetAttributes(destino, FileAttributes.Normal); File.Delete(destino); }
            File.Copy(ping, destino);
            File.SetAttributes(destino, FileAttributes.ReadOnly);
            using (var corriendo = Process.Start(new ProcessStartInfo(destino, "-n 6 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false })!)
            {
                bool actualizo;
                try { Datos.CopiarInstalado(ping, destino); actualizo = File.Exists(destino) && (File.GetAttributes(destino) & FileAttributes.ReadOnly) == 0; }
                catch { actualizo = false; }
                Ver("actualiza aunque el programa viejo esté abierto y de solo lectura", actualizo);
                try { corriendo.Kill(); corriendo.WaitForExit(3000); } catch { }
            }
            try { Directory.Delete(carpeta, true); } catch { }

            Ver("escribe el latido", File.Exists(Datos.ArchivoLatido) && File.GetLastWriteTime(Datos.ArchivoLatido) > DateTime.Now.AddSeconds(-cfg.Grabacion.LatidoSeg - 5));
        }
        catch (Exception e) { Ver("sin errores inesperados: " + e.Message, false); }

        bool todo = resultados.All(r => r.Bien);
        string texto = string.Join("\n", resultados.Select(r => (r.Bien ? "BIEN   " : "FALLA  ") + r.Que));
        if (Environment.GetEnvironmentVariable("CI") == "true") Environment.Exit(todo ? 0 : 1); // en GitHub nadie toca Aceptar: el detalle está en registro.txt
        ventana.Traer();
        MessageBox.Show(ventana, (todo ? "Todo anduvo bien.\n\n" : "Algo falló. Mandale una foto de esto a quien te pasó el programa.\n\n") + texto,
            "Autoprueba de Antitemblor", MessageBoxButton.OK, todo ? MessageBoxImage.Information : MessageBoxImage.Error);
    }
}

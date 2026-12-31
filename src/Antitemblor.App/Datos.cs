using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Antitemblor.Motor;
using Microsoft.Win32;

namespace Antitemblor.App;

/// Archivos en el equipo. Nada sale de la computadora: el programa no usa la red.
static partial class Datos
{
    public static readonly string Raiz = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Antitemblor");
    public static readonly string Carpeta = Path.Combine(Raiz, "datos");
    static string ArchivoConfig => Path.Combine(Raiz, "config.json");
    static string ArchivoEstado => Path.Combine(Raiz, "observando.txt");
    static string ArchivoInstalado => Path.Combine(Raiz, "instalado.txt");
    static string ArchivoRegistro => Path.Combine(Raiz, "registro.txt");
    public static string ArchivoLatido => Path.Combine(Raiz, "latido.txt");
    static string ArchivoAyudaApagada => Path.Combine(Raiz, "ayuda_apagada.txt");
    static string ArchivoAjuste => Path.Combine(Raiz, "ajuste_windows_anterior.txt"); // existe = ajuste puesto; guarda cómo estaba antes
    static string ArchivoAjusteOfrecido => Path.Combine(Raiz, "ajuste_windows_hecho_una_vez.txt");
    public static readonly string Instalado = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Antitemblor", "Antitemblor.exe");
    public static readonly CultureInfo C = CultureInfo.InvariantCulture;

    public static string Sub(string nombre) { var d = Path.Combine(Carpeta, nombre); Directory.CreateDirectory(d); return d; }
    public static string Ahora => DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
    public static double Ms(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;

    /// Guarda la config ajustada (ajuste diario). La anterior queda en config_antes_del_ajuste.json para volver atrás a mano.
    public static void GuardarConfig(Configuracion c)
    {
        Configuracion.Validar(c);
        try { File.Copy(ArchivoConfig, Path.Combine(Raiz, "config_antes_del_ajuste.json"), true); } catch { }
        File.WriteAllText(ArchivoConfig, System.Text.Json.JsonSerializer.Serialize(c, Configuracion.Json));
    }

    /// Lee config.json del usuario; si no existe lo crea con el predeterminado. Si está roto o le faltan valores, lo reemplaza.
    public static Configuracion CargarConfig()
    {
        Directory.CreateDirectory(Raiz);
        using var s = typeof(Datos).Assembly.GetManifestResourceStream("predeterminado.json")!;
        string predeterminado = new StreamReader(s).ReadToEnd();
        if (!File.Exists(ArchivoConfig)) File.WriteAllText(ArchivoConfig, predeterminado);
        string suyo = File.ReadAllText(ArchivoConfig);
        try
        {
            var c = Configuracion.Leer(suyo);
            try
            {
                var nueva = Configuracion.RefrescarLimites(c, Configuracion.Leer(predeterminado));
                if (!ReferenceEquals(nueva, c))
                {
                    GuardarConfig(nueva);
                    Anotar($"limites del apuntar de esta version: corte {c.Apuntar.Filtro.MinCorteHz.ToString(C)}->{nueva.Apuntar.Filtro.MinCorteHz.ToString(C)} Hz, correa {c.Apuntar.RadioQuietoMm.ToString(C)}->{nueva.Apuntar.RadioQuietoMm.ToString(C)} mm, tope {nueva.Apuntar.TopeMm.ToString(C)} mm");
                    return nueva;
                }
            }
            catch (Exception e) { Error("refrescar limites (sigo con la config de antes)", e.Message); }
            return c;
        }
        catch (Exception e)
        {
            // Versión anterior: se conserva lo ajustado y se suman los valores nuevos. Solo si eso falla, predeterminado.
            try { File.Copy(ArchivoConfig, Path.Combine(Raiz, "config_viejo.json"), true); } catch { }
            try
            {
                string fusionada = Configuracion.Fusionar(predeterminado, suyo);
                var c = Configuracion.Leer(fusionada);
                File.WriteAllText(ArchivoConfig, fusionada);
                Error("config.json de una versión anterior: fusionado con el nuevo, conservando lo ajustado (copia en config_viejo.json)", e.Message);
                return c;
            }
            catch (Exception e2)
            {
                Error("config.json ilegible: lo guardo como config_viejo.json y uso el predeterminado", $"{e.Message} / {e2.Message}");
                try { File.WriteAllText(ArchivoConfig, predeterminado); } catch { }
                return Configuracion.Leer(predeterminado);
            }
        }
    }

    /// registro.txt: arranques, cierres y errores. Sirve para saber qué pasó.
    public static void Anotar(string texto)
    {
        try { Directory.CreateDirectory(Raiz); File.AppendAllText(ArchivoRegistro, $"{Ahora} {texto}\n"); }
        catch { /* si ni siquiera se puede anotar, no hay nada más que hacer */ }
    }

    public static void Error(string donde, object? error) => Anotar($"ERROR {donde}: {error}");

    public static bool Observando
    {
        get => File.Exists(ArchivoEstado);
        set { if (value) File.WriteAllText(ArchivoEstado, "1"); else File.Delete(ArchivoEstado); }
    }

    const string ClaveInicio = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public static bool ArrancaConWindows
    {
        get => Registry.CurrentUser.OpenSubKey(ClaveInicio)?.GetValue("Antitemblor") != null;
        set
        {
            using var k = Registry.CurrentUser.CreateSubKey(ClaveInicio);
            if (value) k.SetValue("Antitemblor", $"\"{Instalado}\"");
            else k.DeleteValue("Antitemblor", false);
        }
    }

    // Pone el .exe nuevo en la carpeta instalada. Windows no deja pisar un .exe que todavía está trabado
    // (recién cerrado o revisado por el antivirus), pero sí deja renombrarlo: se corre a .viejo y se copia,
    // con reintentos. Pasó en una PC real: la copia directa falló con "Access denied" y al reiniciar volvía la versión vieja.
    public static void CopiarInstalado(string nuevo, string? destino = null)
    {
        destino ??= Instalado;
        for (int intento = 1; ; intento++)
            try
            {
                BorrarViejo(destino);
                string viejo = destino + ".viejo";
                if (File.Exists(viejo)) viejo += DateTime.Now.Ticks; // quedó uno trabado de antes: se usa otro nombre
                if (File.Exists(destino))
                {
                    File.SetAttributes(destino, FileAttributes.Normal); // lo abierto desde un zip queda de solo lectura y la copia hereda la marca
                    File.Move(destino, viejo);
                }
                File.Copy(nuevo, destino, true);
                File.SetAttributes(destino, FileAttributes.Normal); // para que la próxima actualización pueda moverlo
                return;
            }
            catch when (intento < 20) { Thread.Sleep(500); } // hasta 10 s
    }

    /// Borra el .exe viejo que dejó la última actualización (si todavía está trabado, queda para la próxima).
    public static void BorrarViejo(string? destino = null)
    {
        string exe = destino ?? Instalado;
        string? carpeta = Path.GetDirectoryName(exe);
        if (carpeta == null || !Directory.Exists(carpeta)) return;
        foreach (var viejo in Directory.GetFiles(carpeta, Path.GetFileName(exe) + ".viejo*"))
            try { File.SetAttributes(viejo, FileAttributes.Normal); File.Delete(viejo); } catch { }
    }

    public static bool PrimeraVez => !File.Exists(ArchivoInstalado);

    /// Clic firme: prendido salvo que la persona lo apague.
    public static bool Ayuda
    {
        get => !File.Exists(ArchivoAyudaApagada);
        set { if (value) File.Delete(ArchivoAyudaApagada); else File.WriteAllText(ArchivoAyudaApagada, "1"); }
    }

    /// Ajuste de Windows para el temblor: apaga la precisión mejorada y agranda el margen de arrastre.
    /// Al sacarlo vuelve exactamente a como estaba antes de ponerlo.
    public static bool AjusteWindows => File.Exists(ArchivoAjuste);

    public static void PonerAjusteWindows(int margenPx)
    {
        if (!File.Exists(ArchivoAjuste))
        {
            var m = new int[3];
            SystemParametersInfo(0x0003, 0, m, 0); // SPI_GETMOUSE
            int ancho = GetSystemMetrics(68), alto = GetSystemMetrics(69); // SM_CXDRAG, SM_CYDRAG
            File.WriteAllText(ArchivoAjuste, string.Join(",", m[0], m[1], m[2], ancho, alto));
        }
        Aplicar([0, 0, 0], margenPx, margenPx);
        Anotar($"ajuste de Windows puesto (margen de arrastre {margenPx} px)");
    }

    public static void SacarAjusteWindows()
    {
        if (!File.Exists(ArchivoAjuste)) return;
        var v = File.ReadAllText(ArchivoAjuste).Split(',').Select(int.Parse).ToArray();
        Aplicar([v[0], v[1], v[2]], v[3], v[4]);
        File.Delete(ArchivoAjuste);
        Anotar("ajuste de Windows sacado");
    }

    /// La primera vez que abre una versión con el ajuste, lo pone solo. Si después lo saca, no se vuelve a poner.
    public static void AjusteWindowsUnaVez(int margenPx)
    {
        if (File.Exists(ArchivoAjusteOfrecido)) return;
        try { PonerAjusteWindows(margenPx); } catch (Exception e) { Error("ajuste de Windows", e.Message); }
        File.WriteAllText(ArchivoAjusteOfrecido, DateTime.Now.ToString("O"));
    }

    /// Cómo está ahora el mouse de Windows (para la autoprueba y los metadatos).
    public static (bool Precision, int Margen) LeerMouse()
    {
        var m = new int[3];
        SystemParametersInfo(0x0003, 0, m, 0);
        return (m[2] != 0, GetSystemMetrics(68));
    }

    static void Aplicar(int[] mouse, int ancho, int alto)
    {
        // 3 = guardar en el perfil y avisar a los programas abiertos
        if (!SystemParametersInfo(0x0004, 0, mouse, 3) | !SystemParametersInfo(0x004C, (uint)ancho, 0, 3) | !SystemParametersInfo(0x004D, (uint)alto, 0, 3))
            throw new InvalidOperationException($"SystemParametersInfo falló, código {Marshal.GetLastWin32Error()}");
    }

    /// Primer uso: se copia a una carpeta propia (sin pedir permisos), crea accesos directos,
    /// arranca con Windows y prende "observar". Nada de esto puede impedir que la app siga.
    public static void Instalar()
    {
        Paso(() =>
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Instalado)!);
            if (!string.Equals(Environment.ProcessPath, Instalado, StringComparison.OrdinalIgnoreCase))
                CopiarInstalado(Environment.ProcessPath!);
        });
        Paso(() => Acceso(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Antitemblor.lnk")));
        Paso(() => Acceso(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Antitemblor.lnk")));
        Paso(() => ArrancaConWindows = true);
        Paso(() => Observando = true);
        File.WriteAllText(ArchivoInstalado, DateTime.Now.ToString("O"));
    }

    static void Paso(Action a)
    {
        try { a(); }
        catch (Exception e) { Error("instalar", e.Message); }
    }

    static void Acceso(string lnk)
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
        dynamic a = shell.CreateShortcut(lnk);
        a.TargetPath = Instalado;
        a.Save();
    }

    [DllImport("user32.dll", SetLastError = true)] static extern bool SystemParametersInfo(uint accion, uint p, int[] v, uint f);
    [DllImport("user32.dll", SetLastError = true)] static extern bool SystemParametersInfo(uint accion, uint p, nint v, uint f);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint accion, uint p, out int v, uint f);
    [DllImport("user32.dll")] static extern uint GetDoubleClickTime();

    /// Ajustes del sistema que cambian cómo se ve el temblor: sin esto las grabaciones no se pueden comparar.
    public static string Metadatos(double escalaPantalla)
    {
        var acel = new int[3];
        SystemParametersInfo(0x0003, 0, acel, 0);           // SPI_GETMOUSE
        SystemParametersInfo(0x0070, 0, out int vel, 0);     // SPI_GETMOUSESPEED
        var sb = new StringBuilder();
        sb.AppendLine($"# fecha={DateTime.Now:O}");
        sb.AppendLine($"# version_app={typeof(Datos).Assembly.GetName().Version}");
        sb.AppendLine($"# windows={Environment.OSVersion.VersionString}");
        sb.AppendLine($"# velocidad_puntero={vel}");
        sb.AppendLine($"# precision_mejorada={(acel[2] != 0 ? 1 : 0)}");
        sb.AppendLine($"# margen_arrastre_px={GetSystemMetrics(68)}");
        sb.AppendLine($"# tiempo_doble_clic_ms={GetDoubleClickTime()}");
        sb.AppendLine($"# escala_pantalla={escalaPantalla.ToString(C)}");
        sb.AppendLine($"# pantalla_px={(int)(System.Windows.SystemParameters.PrimaryScreenWidth * escalaPantalla)}x{(int)(System.Windows.SystemParameters.PrimaryScreenHeight * escalaPantalla)}");
        return sb.ToString();
    }

    static partial void DiasMinimos(ref int dias); // una variante puede guardar más días

    /// Borra las grabaciones de uso más viejas que N días: no se acumulan gigas ni datos de salud de más.
    public static void LimpiarViejos(int dias)
    {
        DiasMinimos(ref dias);
        var uso = Path.Combine(Carpeta, "uso");
        if (!Directory.Exists(uso)) return;
        foreach (var f in Directory.EnumerateFiles(uso, "*.csv"))
            if (File.GetLastWriteTime(f) < DateTime.Now.AddDays(-dias)) File.Delete(f);
    }

    public static void Borrar() { if (Directory.Exists(Carpeta)) Directory.Delete(Carpeta, true); }

    /// Saca todo: arranque, accesos directos, programa instalado y datos. El .exe en uso se borra
    /// unos segundos después de cerrar, con un cmd oculto.
    public static void Desinstalar()
    {
        Paso(SacarAjusteWindows);
        Paso(() => ArrancaConWindows = false);
        Paso(() => File.Delete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Antitemblor.lnk")));
        Paso(() => File.Delete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Antitemblor.lnk")));
        string carpetaExe = Path.GetDirectoryName(Instalado)!;
        Paso(() => Process.Start(new ProcessStartInfo("cmd.exe", $"/c timeout /t 5 /nobreak >nul & rmdir /s /q \"{Raiz}\" & rmdir /s /q \"{carpetaExe}\"")
            { CreateNoWindow = true, UseShellExecute = false }));
    }
}

using System.Diagnostics;
using System.Runtime.InteropServices;
using Antitemblor.Motor;

namespace Antitemblor.App;

/// Tipo: 0 movimiento, 1 apretar, 2 soltar. Botón: 0 izquierdo, 1 derecho, 2 medio. Ticks de Stopwatch.
public readonly record struct EventoMouse(long Ticks, int X, int Y, byte Tipo, byte Boton, bool Inyectado);

/// Gancho de mouse de bajo nivel en un hilo propio. Graba todo y, con la ayuda prendida:
/// con un botón apretado, frena el movimiento dentro del radio del clic firme (como mucho unos milímetros);
/// con los botones sueltos (0.4), lleva la flecha a la posición filtrada de la mano (FrenoAlApuntar), nunca más lejos
/// que su tope. Solo bloquea un movimiento si pudo poner la flecha en su lugar; si no, lo deja pasar.
/// Clics, ruedita y lo inyectado por otros programas pasan siempre. Si el programa se cierra, se cuelga
/// o muere, Windows saltea o quita el gancho solo y el mouse sigue andando.
/// Windows también puede quitarlo sin avisar si una vez tarda demasiado: el vigilante lo nota
/// (la flecha se movió pero no llegó ningún evento) y lo vuelve a poner.
sealed unsafe class GanchoMouse : IDisposable
{
    public event Action<EventoMouse>? Evento; // corre en el hilo del gancho: tiene que ser rápido

    delegate nint Proc(int code, nint wParam, nint lParam);
    [StructLayout(LayoutKind.Sequential)] struct Info { public int X, Y; public uint MouseData, Flags, Time; public nint Extra; }
    [StructLayout(LayoutKind.Sequential)] struct Msg { public nint Hwnd; public uint Message; public nint W, L; public uint Time; public int X, Y; }

    [DllImport("user32.dll", SetLastError = true)] static extern nint SetWindowsHookEx(int id, Proc proc, nint mod, uint thread);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(nint h);
    [DllImport("user32.dll")] static extern nint CallNextHookEx(nint h, int code, nint w, nint l);
    [DllImport("user32.dll")] static extern int GetMessage(out Msg m, nint hwnd, uint min, uint max);
    [DllImport("user32.dll")] static extern bool PostThreadMessage(uint thread, uint msg, nint w, nint l);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("kernel32.dll")] static extern nint GetModuleHandle(string? name);
    [DllImport("user32.dll")] static extern nuint SetTimer(nint hwnd, nuint id, uint ms, nint proc);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out long punto);
    [DllImport("user32.dll")] static extern bool RegisterHotKey(nint hwnd, int id, uint mods, uint vk);
    [DllImport("user32.dll")] static extern bool MessageBeep(uint tipo);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] static extern nint SetThreadDpiAwarenessContext(nint contexto);
    [StructLayout(LayoutKind.Sequential)] struct InfoFlecha { public int Tamano, Flags; public nint Cursor; public int X, Y; }
    [DllImport("user32.dll")] static extern bool GetCursorInfo(ref InfoFlecha info);

    /// La flecha se ve. Windows la esconde mientras se escribe ("ocultar el puntero mientras escribe") y la vuelve a mostrar
    /// recién con un movimiento real del mouse. Si el freno se quedara con ese movimiento, la flecha seguiría invisible.
    static bool FlechaVisible()
    {
        var i = new InfoFlecha { Tamano = sizeof(InfoFlecha) };
        return !GetCursorInfo(ref i) || i.Flags == 1; // 1 = CURSOR_SHOWING; 0 oculta, 2 suprimida. Si no se puede saber, se asume visible
    }

    const uint WmTimer = 0x113, WmHotkey = 0x312, WmPerder = 0x8001;
    readonly Proc proc; // referencia viva para que el recolector no lo libere
    readonly uint vigilanteMs;
    nint gancho;
    uint idHilo;
    int eventosDesdeRevision;
    long ultimaPos;

    public long Eventos;          // total desde que arrancó (lo leen el latido y la autoprueba)
    public int Reinstalaciones;   // veces que el vigilante tuvo que volver a poner el gancho
    public long Frenados;         // movimientos que el clic firme dejó quietos
    public volatile bool Ayuda;   // clic firme prendido
    public volatile bool AceptarInyectados; // solo la autoprueba: frenar también lo que manda SendInput
    public bool AtajoListo;       // Ctrl+Alt+A quedó registrado
    public event Action? CambioAyuda; // por el atajo; corre en el hilo del gancho
    ClicFirme? firme;
    public double RadioPx { set => firme = new ClicFirme(value); }
    public long Suavizados;       // movimientos que el freno al apuntar llevó a la posición filtrada
    public long PasadosPorOculta; // movimientos que el freno dejó pasar porque la flecha estaba escondida
    FrenoAlApuntar? freno;
    int apretados;                // botones apretados ahora (si se pierde un "soltar", el freno queda apagado: falla hacia el mouse normal)
    /// null apaga el freno al apuntar. Se puede cambiar en marcha (ajuste diario): el gancho toma el nuevo en el próximo movimiento.
    public void Freno(ConfigApuntar? a, double mmPorPx)
    {
        MmPorPx = mmPorPx;
        freno = a is { Activo: true } ? new FrenoAlApuntar(a.Filtro, mmPorPx, a.TopeMm, a.ReposoMs, a.RadioQuietoMm) : null;
    }
    public double MmPorPx { get; private set; }
    public bool FrenoPrendido => freno != null;

    public GanchoMouse(double vigilanteMs)
    {
        this.vigilanteMs = (uint)vigilanteMs;
        proc = Callback;
        new Thread(Bucle) { IsBackground = true, Priority = ThreadPriority.Highest, Name = "gancho" }.Start();
    }

    void Poner()
    {
        gancho = SetWindowsHookEx(14 /* WH_MOUSE_LL */, proc, GetModuleHandle(null), 0);
        if (gancho == 0) Datos.Error("gancho", $"SetWindowsHookEx falló, código {Marshal.GetLastWin32Error()}");
    }

    void Bucle()
    {
        idHilo = GetCurrentThreadId();
        // Coordenadas físicas en este hilo, las mismas que trae el gancho: sin esto, con la pantalla al 125%,
        // SetCursorPos pondría la flecha en otro lugar.
        SetThreadDpiAwarenessContext(-4 /* PER_MONITOR_AWARE_V2 */);
        Poner();
        AtajoListo = RegisterHotKey(0, 1, 0x0002 | 0x0001 | 0x4000 /* Ctrl+Alt, sin repetir */, 0x41 /* A */);
        if (!AtajoListo) Datos.Error("atajo", $"no pude registrar Ctrl+Alt+A (otro programa lo usa), código {Marshal.GetLastWin32Error()}");
        SetTimer(0, 0, vigilanteMs, 0);
        GetCursorPos(out ultimaPos);
        while (GetMessage(out var m, 0, 0, 0) > 0)
        {
            if (m.Message == WmPerder) { UnhookWindowsHookEx(gancho); gancho = 0; } // solo para la autoprueba
            if (m.Message == WmHotkey)
            {
                Ayuda = !Ayuda;
                MessageBeep(Ayuda ? 0x40u : 0x10u); // un sonido distinto para prendida y apagada
                try { CambioAyuda?.Invoke(); } catch (Exception e) { Datos.Error("atajo", e); }
            }
            if (m.Message != WmTimer) continue;
            // El callback corre en este mismo hilo, así que no hay carreras con eventosDesdeRevision.
            GetCursorPos(out long pos);
            if (pos != ultimaPos && eventosDesdeRevision == 0)
            {
                if (gancho != 0) UnhookWindowsHookEx(gancho);
                Poner();
                if (++Reinstalaciones <= 5) Datos.Anotar("el gancho del mouse se había perdido, lo volví a poner");
            }
            ultimaPos = pos;
            eventosDesdeRevision = 0;
        }
        if (gancho != 0) UnhookWindowsHookEx(gancho);
    }

    /// Simula que Windows quitó el gancho (autoprueba).
    public void SimularPerdida() => PostThreadMessage(idHilo, WmPerder, 0, 0);

    nint Callback(int code, nint wParam, nint lParam)
    {
        if (code >= 0)
        {
            long t = Stopwatch.GetTimestamp(); // el campo Time de Windows salta de a ~15 ms
            eventosDesdeRevision++; Eventos++;
            try
            {
                var d = (Info*)lParam;
                (byte tipo, byte boton) = (int)wParam switch
                {
                    0x200 => ((byte)0, (byte)0),
                    0x201 => ((byte)1, (byte)0), 0x202 => ((byte)2, (byte)0),
                    0x204 => ((byte)1, (byte)1), 0x205 => ((byte)2, (byte)1),
                    0x207 => ((byte)1, (byte)2), 0x208 => ((byte)2, (byte)2),
                    _ => ((byte)255, (byte)0),
                };
                if (tipo != 255)
                {
                    bool inyectado = (d->Flags & 1) != 0;
                    bool propio = !inyectado || AceptarInyectados;
                    if (propio && tipo == 1) apretados++;
                    if (propio && tipo == 2) apretados = Math.Max(0, apretados - 1);
                    var fr = freno;
                    if (fr != null && (tipo != 0 || !Ayuda)) fr.Reiniciar();
                    else if (fr != null && tipo == 0 && !FlechaVisible()) { fr.Reiniciar(); PasadosPorOculta++; } // pasa tal cual: así Windows la vuelve a mostrar
                    else if (fr != null && tipo == 0 && propio && apretados == 0 && GetCursorPos(out long c))
                    {
                        int cx = (int)c, cy = (int)(c >> 32);
                        var (nx, ny) = fr.AlMover(t / (double)Stopwatch.Frequency, d->X, d->Y, cx, cy);
                        var (mx, my) = fr.Mano;
                        Evento?.Invoke(new EventoMouse(t, (int)Math.Round(mx), (int)Math.Round(my), 0, 0, inyectado)); // se graba la mano, no la flecha
                        if ((nx == cx && ny == cy) || SetCursorPos(nx, ny)) { Suavizados++; return 1; }
                        fr.Reiniciar(); // no pude mover la flecha (por ejemplo, una ventana de administrador): pasa el movimiento tal cual
                        return CallNextHookEx(gancho, code, wParam, lParam);
                    }
                    Evento?.Invoke(new EventoMouse(t, d->X, d->Y, tipo, boton, inyectado)); // se graba lo que hizo la mano, aunque se frene
                    var f = firme;
                    if (f != null && (!inyectado || AceptarInyectados))
                    {
                        if (!Ayuda) f.AlSoltar();
                        else if (tipo == 1 && boton < 2) f.AlApretar(d->X, d->Y);
                        else if (tipo == 2) f.AlSoltar();
                        else if (tipo == 0 && f.AlMover(d->X, d->Y)) { Frenados++; return 1; } // 1 = la flecha no se mueve
                    }
                }
            }
            catch { /* nunca romper el mouse por un error nuestro */ }
        }
        return CallNextHookEx(gancho, code, wParam, lParam);
    }

    public void Dispose() { if (idHilo != 0) PostThreadMessage(idHilo, 0x12 /* WM_QUIT */, 0, 0); }
}

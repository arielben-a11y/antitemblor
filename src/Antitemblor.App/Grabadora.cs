using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using Antitemblor.Motor;

namespace Antitemblor.App;

/// Guarda los últimos segundos de movimiento en memoria. Con "observar" prendido escribe solo
/// la ventana alrededor de cada clic y cada arrastre entero (más chico y más privado que grabar todo). Nunca teclas.
sealed class Grabadora : IDisposable
{
    readonly ConfigGrabacion c;
    readonly EventoMouse[] anillo;
    readonly object llave = new();
    readonly ConcurrentQueue<(long Desde, long Hasta)> clics = new();
    readonly Timer reloj;
    int pos, cuenta;
    long ultimoEscrito, apretado;
    public long Clics; // para el latido

    public volatile bool Observando;
    public volatile ConcurrentQueue<EventoMouse>? Captura; // la prueba guiada la usa para quedarse con todo
    public Func<string>? Metadatos;

    public Grabadora(ConfigGrabacion config)
    {
        c = config;
        anillo = new EventoMouse[(int)(c.BufferSeg * c.EventosPorSegundoMax)];
        reloj = new Timer(_ => VolcarClics(), null, 1000, 1000);
    }

    public void Recibir(EventoMouse e)
    {
        lock (llave) { anillo[pos] = e; pos = (pos + 1) % anillo.Length; if (cuenta < anillo.Length) cuenta++; }
        Captura?.Enqueue(e);
        if (!Observando || e.Tipo == 0) return;
        long antes = Ticks(c.AntesDelClicMs), despues = Ticks(c.DespuesDelClicMs);
        // Al soltar se guarda desde que apretó: así un arrastre queda entero (si dura menos que el buffer).
        if (e.Tipo == 1) { apretado = e.Ticks; Clics++; clics.Enqueue((e.Ticks - antes, e.Ticks + despues)); }
        else clics.Enqueue((Math.Min(e.Ticks - antes, apretado), e.Ticks + despues));
    }

    List<EventoMouse> Entre(long desde, long hasta)
    {
        var r = new List<EventoMouse>();
        lock (llave)
            for (int i = 0; i < cuenta; i++)
            {
                var e = anillo[(pos - cuenta + i + anillo.Length) % anillo.Length];
                if (e.Ticks >= desde && e.Ticks <= hasta) r.Add(e);
            }
        return r;
    }

    static long Ticks(double ms) => (long)(ms / 1000 * Stopwatch.Frequency);

    void VolcarClics()
    {
        try
        {
            long ahora = Stopwatch.GetTimestamp();
            while (clics.TryPeek(out var v) && ahora > v.Hasta)
            {
                clics.TryDequeue(out _);
                var ev = Entre(Math.Max(v.Desde, ultimoEscrito + 1), v.Hasta);
                if (ev.Count == 0) continue;
                ultimoEscrito = ev[^1].Ticks;
                Escribir(Path.Combine(Datos.Sub("uso"), $"{DateTime.Now:yyyy-MM-dd}.csv"), ev);
            }
        }
        catch (Exception e) { Datos.Error("grabar uso", e.Message); }
    }

    /// Botón "Esto anduvo mal".
    public string GuardarAnduvoMal()
    {
        long ahora = Stopwatch.GetTimestamp();
        var archivo = Path.Combine(Datos.Sub("anduvo_mal"), $"{Datos.Ahora}.csv");
        Escribir(archivo, Entre(ahora - Ticks(c.AnduvoMalSeg * 1000), ahora));
        return archivo;
    }

    void Escribir(string archivo, List<EventoMouse> ev)
    {
        var sb = new StringBuilder();
        if (!File.Exists(archivo)) sb.Append(Metadatos?.Invoke()).AppendLine("t_ms,x,y,tipo,boton,inyectado");
        foreach (var e in ev)
            sb.Append(Datos.Ms(e.Ticks).ToString("F2", Datos.C)).Append(',').Append(e.X).Append(',').Append(e.Y).Append(',')
              .Append(e.Tipo).Append(',').Append(e.Boton).Append(',').Append(e.Inyectado ? 1 : 0).AppendLine();
        File.AppendAllText(archivo, sb.ToString());
    }

    public void Dispose() { reloj.Dispose(); VolcarClics(); }
}

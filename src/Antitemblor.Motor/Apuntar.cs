namespace Antitemblor.Motor;

/// Un evento del mouse ya leído (de la grabación de uso): segundos, píxeles, tipo 0 mover, 1 apretar, 2 soltar.
public readonly record struct EventoUso(double T, int X, int Y, int Tipo);

/// Medidas para apuntar (0.4), con la misma definición que se usó con datos de uso real:
/// tramos de 2 s antes de cada clic, con el botón suelto; ventanas de 250 ms con la mano lenta (< 20 mm/s).
public static class MedidorApuntar
{
    public const double AntesDelClicSeg = 2, VentanaSeg = 0.25, LentoMmS = 20, RapidoMmS = 60;

    /// Tramos de apuntar: movimientos seguidos (sin huecos de más de 200 ms) en los 2 s antes de cada clic.
    public static List<EventoUso[]> Tramos(IEnumerable<EventoUso> eventos)
    {
        var tramos = new List<EventoUso[]>();
        var actual = new List<EventoUso>();
        bool apretado = false;
        foreach (var e in eventos)
        {
            if (e.Tipo == 1)
            {
                if (!apretado)
                {
                    var t = actual.Where(m => m.T >= e.T - AntesDelClicSeg).ToArray();
                    if (t.Length > 20 && e.T - t[^1].T < 0.1) tramos.Add(t);
                }
                apretado = true; actual.Clear(); continue;
            }
            if (e.Tipo == 2) { apretado = false; actual.Clear(); continue; }
            if (apretado || e.Tipo != 0) continue;
            if (actual.Count > 0 && e.T - actual[^1].T > 0.2) actual.Clear();
            actual.Add(e);
        }
        return tramos;
    }

    /// Temblor al apuntar: RMS (mm) de la posición contra su media en las ventanas lentas. NaN si no hay ninguna.
    public static double Vibracion(ReadOnlySpan<double> t, ReadOnlySpan<double> x, ReadOnlySpan<double> y)
    {
        double suma = 0; int n = 0, j = 0;
        for (int i = 0; i < t.Length; i += 10)
        {
            while (t[i] - t[j] > VentanaSeg) j++;
            if (t[i] - t[j] < 0.8 * VentanaSeg) continue;
            double v = Math.Sqrt(Sq(x[i] - x[j]) + Sq(y[i] - y[j])) / (t[i] - t[j]);
            if (v >= LentoMmS) continue;
            double mx = 0, my = 0; int k = i - j + 1;
            for (int q = j; q <= i; q++) { mx += x[q]; my += y[q]; }
            mx /= k; my /= k;
            double r = 0;
            for (int q = j; q <= i; q++) r += Sq(x[q] - mx) + Sq(y[q] - my);
            suma += Math.Sqrt(r / k); n++;
        }
        return n == 0 ? double.NaN : suma / n;
    }

    /// Lo que haría la flecha con el freno, a partir del camino de la mano (px).
    public static (int[] X, int[] Y) Simular(EventoUso[] mano, ConfigApuntar a, double mmPorPx)
    {
        var f = new FrenoAlApuntar(a.Filtro, mmPorPx, a.TopeMm, a.ReposoMs, a.RadioQuietoMm);
        var x = new int[mano.Length]; var y = new int[mano.Length];
        int cx = mano[0].X, cy = mano[0].Y;
        x[0] = cx; y[0] = cy;
        for (int i = 1; i < mano.Length; i++)
        {
            (cx, cy) = f.AlMover(mano[i].T, cx + mano[i].X - mano[i - 1].X, cy + mano[i].Y - mano[i - 1].Y, cx, cy);
            x[i] = cx; y[i] = cy;
        }
        return (x, y);
    }

    /// Métricas del día para el Recalibrador: Vibracion = temblor de la mano al apuntar (mediana de los clics);
    /// Sobrepaso = cuánto queda atrás la flecha de la mano al moverse rápido, con el freno actual (mediana, mm).
    public static MetricasDelDia DelDia(IEnumerable<EventoUso> eventos, ConfigApuntar a, double mmPorPx)
    {
        var tramos = Tramos(eventos);
        var vib = new List<double>(); var atras = new List<double>();
        foreach (var tr in tramos)
        {
            var t = tr.Select(e => e.T).ToArray();
            double v = Vibracion(t, tr.Select(e => e.X * mmPorPx).ToArray(), tr.Select(e => e.Y * mmPorPx).ToArray());
            if (double.IsFinite(v)) vib.Add(v);
            var (fx, fy) = Simular(tr, a, mmPorPx);
            int j = 0;
            for (int i = 0; i < tr.Length; i++)
            {
                while (t[i] - t[j] > VentanaSeg) j++;
                if (t[i] - t[j] < 0.8 * VentanaSeg) continue;
                if (Math.Sqrt(Sq(tr[i].X - tr[j].X) + Sq(tr[i].Y - tr[j].Y)) * mmPorPx / (t[i] - t[j]) > RapidoMmS)
                    atras.Add(Math.Sqrt(Sq(fx[i] - tr[i].X) + Sq(fy[i] - tr[i].Y)) * mmPorPx);
            }
        }
        return new MetricasDelDia(tramos.Count, Mediana(vib), atras.Count == 0 ? 0 : Mediana(atras), 0, 0);
    }

    static double Mediana(List<double> v)
    {
        if (v.Count == 0) return double.NaN;
        v.Sort();
        return v[v.Count / 2];
    }

    static double Sq(double v) => v * v;
}

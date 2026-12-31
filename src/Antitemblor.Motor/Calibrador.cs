namespace Antitemblor.Motor;

/// Una muestra con objetivo conocido (el punto a seguir o el blanco a sostener). mm y segundos.
public readonly record struct Muestra(double T, double X, double Y, double ObjX, double ObjY, bool Cuenta);

/// Residual: error RMS contra el objetivo con el mejor desfase. Retraso: ese desfase.
public readonly record struct Desempeno(double ResidualMm, double RetrasoMs);

public sealed record ResultadoCalibracion(ParametrosFiltro Parametros, Desempeno Crudo, Desempeno Filtrado, bool PorDefecto, bool Mejora = false);

/// Calibra por desempeño (cuánto temblor quita y cuánto retraso agrega), sin detectar frecuencias.
public static class Calibrador
{
    public static (double[] X, double[] Y) Aplicar(ReadOnlySpan<Muestra> m, ParametrosFiltro p)
    {
        var f = new FiltroTemblor(p);
        var x = new double[m.Length]; var y = new double[m.Length];
        for (int i = 0; i < m.Length; i++) (x[i], y[i]) = f.Filtrar(m[i].T, m[i].X, m[i].Y);
        return (x, y);
    }

    public static Desempeno Medir(ReadOnlySpan<Muestra> m, ReadOnlySpan<double> x, ReadOnlySpan<double> y,
        double busquedaMs, double pasoMs)
    {
        var mejor = new Desempeno(double.PositiveInfinity, 0);
        for (double l = 0; l <= busquedaMs; l += pasoMs)
        {
            double lag = l / 1000, suma = 0; int n = 0, j = 0;
            for (int i = 0; i < m.Length; i++)
            {
                if (!m[i].Cuenta) continue;
                double ts = m[i].T - lag;
                if (ts < m[0].T) continue;
                while (j + 1 < m.Length && m[j + 1].T <= ts) j++;
                double ox = m[j].ObjX, oy = m[j].ObjY;
                if (j + 1 < m.Length && m[j + 1].T > m[j].T)
                {
                    double u = (ts - m[j].T) / (m[j + 1].T - m[j].T);
                    ox += u * (m[j + 1].ObjX - ox); oy += u * (m[j + 1].ObjY - oy);
                }
                double dx = x[i] - ox, dy = y[i] - oy;
                suma += dx * dx + dy * dy; n++;
            }
            if (n == 0) continue;
            double rms = Math.Sqrt(suma / n);
            if (rms < mejor.ResidualMm) mejor = new Desempeno(rms, l);
        }
        return mejor;
    }

    public static Desempeno MedirCrudo(ReadOnlySpan<Muestra> m, double busquedaMs, double pasoMs)
    {
        var x = new double[m.Length]; var y = new double[m.Length];
        for (int i = 0; i < m.Length; i++) { x[i] = m[i].X; y[i] = m[i].Y; }
        return Medir(m, x, y, busquedaMs, pasoMs);
    }

    /// Plan B: si no hay datos suficientes o nada cumple el límite de retraso, devuelve el filtro fuerte por defecto.
    public static ResultadoCalibracion Elegir(Muestra[] m, ConfigCalibrador c, ParametrosFiltro porDefecto)
    {
        var nan = new Desempeno(double.NaN, double.NaN);
        if (m.Count(s => s.Cuenta) < c.MuestrasMinimas) return new(porDefecto, nan, nan, true);

        var crudo = MedirCrudo(m, c.BusquedaRetrasoMs, c.PasoRetrasoMs);
        ResultadoCalibracion? mejor = null;
        double mejorPuntaje = double.PositiveInfinity;
        foreach (var e in c.Etapas)
        foreach (var w in c.VentanaVelocidadMs)
        foreach (var mc in c.MinCorteHz)
        foreach (var b in c.Beta)
        {
            var p = new ParametrosFiltro { MinCorteHz = mc, Beta = b, CorteDerivadaHz = c.CorteDerivadaHz, VentanaVelocidadMs = w, Etapas = e };
            var (x, y) = Aplicar(m, p);
            var d = Medir(m, x, y, c.BusquedaRetrasoMs, c.PasoRetrasoMs);
            double agregado = d.RetrasoMs - crudo.RetrasoMs;
            if (agregado > c.RetrasoMaximoMs) continue;
            double puntaje = d.ResidualMm + c.PesoRetrasoMmPorS * Math.Max(0, agregado) / 1000;
            if (puntaje < mejorPuntaje) { mejorPuntaje = puntaje; mejor = new(p, crudo, d, false, puntaje < crudo.ResidualMm); } // Mejora: le gana a no filtrar, contando el retraso
        }
        return mejor ?? new(porDefecto, crudo, nan, true);
    }

    /// Calibración pensada para apuntar (0.4): prueba el freno entero (filtro + correa + tope) sobre la prueba guiada.
    /// Puntaje = cuánto se mueve la flecha al sostener (RMS contra su propia media en cada blanco: apuntar mal no es culpa
    /// del filtro) + el retraso que agrega al seguir el punto. Nunca elige algo fuera de los topes de la validación.
    public static ResultadoCalibracion ElegirApuntar(Muestra[] m, ConfigCalibrador c, ConfigApuntar a, double mmPorPx)
    {
        var nan = new Desempeno(double.NaN, double.NaN);
        // Seguir: un punto que se mueve. Sostener: blanco fijo (el objetivo no cambia de una muestra a la otra).
        var fijo = new bool[m.Length];
        for (int i = 0; i < m.Length; i++)
        {
            int k = i + 1 < m.Length ? i + 1 : i - 1;
            fijo[i] = k >= 0 && m[k].ObjX == m[i].ObjX && m[k].ObjY == m[i].ObjY;
        }
        var seguir = m.Where((s, i) => s.Cuenta && !fijo[i]).ToArray();
        var sostener = m.Where((s, i) => s.Cuenta && fijo[i]).ToArray();
        if (sostener.Length < c.MuestrasMinimas / 3 || seguir.Length < c.MuestrasMinimas / 3) return new(a.Filtro, nan, nan, true);
        var crudoSeguir = MedirCrudo(seguir, c.BusquedaRetrasoMs, c.PasoRetrasoMs);
        double crudoQuieto = Quietud(sostener, sostener.Select(s => s.X).ToArray(), sostener.Select(s => s.Y).ToArray());
        ResultadoCalibracion? mejor = null;
        double mejorPuntaje = double.PositiveInfinity;
        foreach (var mc in c.MinCorteHz.Where(x => x >= 0.3))
        foreach (var b in c.Beta)
        {
            var p = a.Filtro with { MinCorteHz = mc, Beta = b };
            var conEste = a with { Filtro = p };
            var (sx, sy) = Freno(seguir, conEste, mmPorPx);
            var d = Medir(seguir, sx, sy, c.BusquedaRetrasoMs, c.PasoRetrasoMs);
            double agregado = d.RetrasoMs - crudoSeguir.RetrasoMs;
            if (agregado > c.RetrasoMaximoMs) continue;
            var (qx, qy) = Freno(sostener, conEste, mmPorPx);
            double quieto = Quietud(sostener, qx, qy);
            double puntaje = quieto + c.PesoRetrasoMmPorS * Math.Max(0, agregado) / 1000;
            if (puntaje < mejorPuntaje)
            {
                mejorPuntaje = puntaje;
                mejor = new(p, new Desempeno(crudoQuieto, crudoSeguir.RetrasoMs), new Desempeno(quieto, d.RetrasoMs), false, puntaje < crudoQuieto);
            }
        }
        return mejor ?? new(a.Filtro, new Desempeno(crudoQuieto, crudoSeguir.RetrasoMs), nan, true);
    }

    /// La flecha con el freno, en mm, sobre muestras en mm (cada hueco de más de reposoMs empieza de nuevo, como en la PC).
    static (double[] X, double[] Y) Freno(Muestra[] m, ConfigApuntar a, double mmPorPx)
    {
        var f = new FrenoAlApuntar(a.Filtro, mmPorPx, a.TopeMm, a.ReposoMs, a.RadioQuietoMm);
        var x = new double[m.Length]; var y = new double[m.Length];
        int cx = (int)Math.Round(m[0].X / mmPorPx), cy = (int)Math.Round(m[0].Y / mmPorPx);
        for (int i = 0; i < m.Length; i++)
        {
            if (i > 0)
            {
                int dx = (int)Math.Round(m[i].X / mmPorPx) - (int)Math.Round(m[i - 1].X / mmPorPx);
                int dy = (int)Math.Round(m[i].Y / mmPorPx) - (int)Math.Round(m[i - 1].Y / mmPorPx);
                (cx, cy) = f.AlMover(m[i].T, cx + dx, cy + dy, cx, cy);
            }
            x[i] = cx * mmPorPx; y[i] = cy * mmPorPx;
        }
        return (x, y);
    }

    /// RMS contra la media de cada blanco (grupos de muestras con el mismo objetivo).
    static double Quietud(Muestra[] m, double[] x, double[] y)
    {
        double suma = 0; int n = 0;
        foreach (var g in Enumerable.Range(0, m.Length).GroupBy(i => (m[i].ObjX, m[i].ObjY)))
        {
            double mx = g.Average(i => x[i]), my = g.Average(i => y[i]);
            foreach (var i in g) { suma += (x[i] - mx) * (x[i] - mx) + (y[i] - my) * (y[i] - my); n++; }
        }
        return n == 0 ? double.NaN : Math.Sqrt(suma / n);
    }
}

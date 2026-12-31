namespace Antitemblor.Motor;

/// Filtro One Euro (Casiez, Roussel y Vogel, CHI 2012) en 2D, con dos variantes propias:
/// la velocidad puede medirse como desplazamiento en una ventana (cancela la oscilación del temblor,
/// que si no abre el filtro justo cuando el temblor es fuerte) y el pasa-bajos puede ir en cascada.
/// Unidades: segundos y milímetros.
public sealed class FiltroTemblor
{
    readonly ParametrosFiltro p;
    readonly double[] ex, ey;
    readonly Queue<(double t, double x, double y)> historia = new();
    double px, py, pt, dvx, dvy;
    bool iniciado;

    public FiltroTemblor(ParametrosFiltro parametros)
    {
        if (parametros.Etapas < 1 || parametros.MinCorteHz <= 0 || parametros.CorteDerivadaHz <= 0)
            throw new ArgumentException("Parámetros de filtro inválidos");
        p = parametros;
        ex = new double[p.Etapas];
        ey = new double[p.Etapas];
    }

    public void Reiniciar() => iniciado = false;

    static double Alfa(double corteHz, double dt) => 1 / (1 + 1 / (2 * Math.PI * corteHz * dt));

    public (double X, double Y) Filtrar(double t, double x, double y)
    {
        if (!iniciado)
        {
            Array.Fill(ex, x); Array.Fill(ey, y);
            px = x; py = y; pt = t; dvx = dvy = 0;
            historia.Clear(); historia.Enqueue((t, x, y));
            iniciado = true;
            return (x, y);
        }
        double dt = t - pt;
        if (dt <= 0) return (ex[^1], ey[^1]);

        double rapidez;
        if (p.VentanaVelocidadMs > 0)
        {
            historia.Enqueue((t, x, y));
            double w = p.VentanaVelocidadMs / 1000;
            while (historia.Count > 2 && t - historia.Peek().t > w) historia.Dequeue();
            var (t0, x0, y0) = historia.Peek();
            rapidez = t > t0 ? Math.Sqrt((x - x0) * (x - x0) + (y - y0) * (y - y0)) / (t - t0) : 0;
        }
        else
        {
            double ad = Alfa(p.CorteDerivadaHz, dt);
            dvx += ad * ((x - px) / dt - dvx);
            dvy += ad * ((y - py) / dt - dvy);
            rapidez = Math.Sqrt(dvx * dvx + dvy * dvy);
        }

        double a = Alfa(p.MinCorteHz + p.Beta * rapidez, dt);
        double ix = x, iy = y;
        for (int i = 0; i < ex.Length; i++)
        {
            ex[i] += a * (ix - ex[i]); ey[i] += a * (iy - ey[i]);
            ix = ex[i]; iy = ey[i];
        }
        px = x; py = y; pt = t;
        return (ix, iy);
    }
}

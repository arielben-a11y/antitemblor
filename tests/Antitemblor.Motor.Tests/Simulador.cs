using Antitemblor.Motor;

namespace Antitemblor.Motor.Tests;

public enum Perfil { EsencialLeve, EsencialFuerte, Parkinson, Irregular }

/// Banco de temblores simulados con imperfecciones reales: deriva de frecuencia, amplitud que varía,
/// armónico, ruido, redondeo a píxeles y jitter del sondeo del mouse. Unidades: mm y segundos.
public static class Simulador
{
    public const double MmPorPx = 25.4 / 96;

    sealed class Temblor(Perfil perfil, Random r)
    {
        double fase, faseDeriva = r.NextDouble() * 6, finRafaga = -1, finPausa = -1, fRafaga, aRafaga;

        public (double dx, double dy) Siguiente(double t, double dt, double rapidezIntencion)
        {
            double f, a;
            switch (perfil)
            {
                case Perfil.EsencialLeve: f = 10 + 1.5 * Math.Sin(0.9 * t + faseDeriva); a = 0.35; break;
                case Perfil.EsencialFuerte: f = 6.5 + 1.0 * Math.Sin(0.9 * t + faseDeriva); a = 2.5; break;
                case Perfil.Parkinson:
                    f = 5 + 0.5 * Math.Sin(0.9 * t + faseDeriva);
                    a = rapidezIntencion > 5 ? 0.35 : 1.2; // baja al moverse
                    break;
                default:
                    if (t >= finPausa && t >= finRafaga)
                    {
                        finRafaga = t + 0.3 + 1.2 * r.NextDouble();
                        finPausa = finRafaga + 0.1 + 0.7 * r.NextDouble();
                        fRafaga = 4 + 6 * r.NextDouble();
                        aRafaga = 0.5 + 2 * r.NextDouble();
                    }
                    f = fRafaga; a = t < finRafaga ? aRafaga : 0;
                    break;
            }
            fase += 2 * Math.PI * f * dt;
            double am = a * (1 + 0.3 * Math.Sin(2 * Math.PI * 0.3 * t));
            double dx = am * (Math.Sin(fase) + 0.2 * Math.Sin(2 * fase)) + 0.05 * Gauss();
            double dy = 0.6 * am * (Math.Sin(fase + 0.9) + 0.2 * Math.Sin(2 * fase + 1.7)) + 0.05 * Gauss();
            return (dx, dy);
        }

        double Gauss() => Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble());
    }

    public static Muestra[] Generar(Perfil perfil, Func<double, (double x, double y)> intencion, double duracion,
        int semilla, double hz = 125, double graciaSeg = 0)
    {
        var r = new Random(semilla);
        var temblor = new Temblor(perfil, r);
        int n = (int)(duracion * hz);
        var m = new Muestra[n];
        double tPrev = 0;
        for (int i = 0; i < n; i++)
        {
            double t = i / hz + (i > 0 ? (r.NextDouble() - 0.5) * 0.002 : 0);
            double dt = i == 0 ? 1 / hz : t - tPrev;
            var (ox, oy) = intencion(t);
            var (ax, ay) = intencion(Math.Max(0, t - 0.05));
            double rapidez = Math.Sqrt((ox - ax) * (ox - ax) + (oy - ay) * (oy - ay)) / 0.05;
            var (dx, dy) = temblor.Siguiente(t, dt, rapidez);
            m[i] = new Muestra(t, Px(ox + dx), Px(oy + dy), ox, oy, t >= graciaSeg);
            tPrev = t;
        }
        return m;
    }

    static double Px(double mm) => Math.Round(mm / MmPorPx) * MmPorPx;

    // Movimientos intencionales
    public static Func<double, (double, double)> Sostener(double x, double y) => _ => (x, y);
    public static Func<double, (double, double)> Linea(double v) => t => (v * t, 0);
    public static Func<double, (double, double)> Circulo(double v, double radio) =>
        t => (radio * Math.Cos(v / radio * t), radio * Math.Sin(v / radio * t));

    /// Ir a un botón con perfil de mínimo jerk y quedarse.
    public static Func<double, (double, double)> Alcanzar(double x1, double y1, double duracion) => t =>
    {
        double u = Math.Clamp(t / duracion, 0, 1), s = u * u * u * (10 - 15 * u + 6 * u * u);
        return (x1 * s, y1 * s);
    };

    /// Lo mismo que hace la prueba guiada: seguir un punto y después sostener.
    public static Muestra[] Calibracion(Perfil perfil, int semilla)
    {
        var seguir = Generar(perfil, Circulo(20, 50), 20, semilla, graciaSeg: 2);
        var sostener = Generar(perfil, Sostener(80, 0), 15, semilla + 1000, graciaSeg: 1);
        for (int i = 0; i < sostener.Length; i++) sostener[i] = sostener[i] with { T = sostener[i].T + 20.5 };
        return [.. seguir, .. sostener];
    }
}

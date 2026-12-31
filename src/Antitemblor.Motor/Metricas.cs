namespace Antitemblor.Motor;

public static class Metricas
{
    /// Cuánto se pasa del objetivo (mm) en la dirección del movimiento desde (x0,y0) hasta (x1,y1).
    public static double Sobrepaso(ReadOnlySpan<double> x, ReadOnlySpan<double> y, double x0, double y0, double x1, double y1)
    {
        double dx = x1 - x0, dy = y1 - y0, largo = Math.Sqrt(dx * dx + dy * dy);
        if (largo == 0) return 0;
        dx /= largo; dy /= largo;
        double max = 0;
        for (int i = 0; i < x.Length; i++) max = Math.Max(max, (x[i] - x1) * dx + (y[i] - y1) * dy);
        return max;
    }

    /// Vibración: distancia RMS a la posición media (mm). Sirve para medir el temblor al sostener o antes de un clic.
    public static double Vibracion(ReadOnlySpan<double> x, ReadOnlySpan<double> y)
    {
        if (x.Length == 0) return 0;
        double mx = 0, my = 0;
        for (int i = 0; i < x.Length; i++) { mx += x[i]; my += y[i]; }
        mx /= x.Length; my /= y.Length;
        double s = 0;
        for (int i = 0; i < x.Length; i++) s += (x[i] - mx) * (x[i] - mx) + (y[i] - my) * (y[i] - my);
        return Math.Sqrt(s / x.Length);
    }
}

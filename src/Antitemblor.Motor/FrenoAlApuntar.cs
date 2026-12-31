namespace Antitemblor.Motor;

/// Freno al apuntar: con el botón suelto, la flecha va a la posición filtrada de la mano en vez de a la cruda.
/// Windows calcula cada movimiento desde donde está la flecha, así que la mano se reconstruye sumando
/// lo que Windows quería mover (igual que el clic firme). La flecha nunca queda más lejos de la mano que el tope.
/// Si no llegan movimientos por un rato (el mouse está quieto de verdad), la flecha queda donde la persona la ve
/// y ese punto pasa a ser la mano: no hay corrimientos escondidos. Después del filtro va una correa:
/// la flecha no se mueve mientras la mano filtrada no se aleje más que el radio (como el clic firme, pero sin botón). Trabaja en píxeles; el filtro, en mm.
public sealed class FrenoAlApuntar
{
    readonly FiltroTemblor filtro;
    readonly double mmPorPx, topePx, reposoSeg, radioPx;
    double hx, hy, ox, oy, ultimoT;
    int lx, ly; // donde dejó la flecha la última vez
    bool iniciado;

    public FrenoAlApuntar(ParametrosFiltro filtro, double mmPorPx, double topeMm, double reposoMs, double radioQuietoMm)
    {
        if (!(mmPorPx > 0) || !(topeMm > 0) || !(reposoMs > 0) || !(radioQuietoMm >= 0) || radioQuietoMm > topeMm) throw new ArgumentException("Parámetros del freno inválidos");
        this.filtro = new FiltroTemblor(filtro);
        this.mmPorPx = mmPorPx;
        topePx = topeMm / mmPorPx;
        reposoSeg = reposoMs / 1000;
        radioPx = radioQuietoMm / mmPorPx;
    }

    /// Dónde está la mano (px), para grabar lo que hizo la mano y no la flecha.
    public (double X, double Y) Mano => (hx, hy);

    public void Reiniciar() => iniciado = false;

    /// t en segundos; (x, y) adonde Windows llevaría la flecha; (cx, cy) donde está ahora. Devuelve adónde ponerla.
    public (int X, int Y) AlMover(double t, int x, int y, int cx, int cy)
    {
        // También empieza de nuevo si la flecha no está donde la dejó (la movió otro programa): nunca la devuelve.
        if (!iniciado || t - ultimoT > reposoSeg || t < ultimoT || cx != lx || cy != ly)
        {
            filtro.Reiniciar();
            hx = ox = cx; hy = oy = cy;
            filtro.Filtrar(t, cx * mmPorPx, cy * mmPorPx);
            iniciado = true;
        }
        hx += x - cx; hy += y - cy;
        ultimoT = t;
        var (fx, fy) = filtro.Filtrar(t, hx * mmPorPx, hy * mmPorPx);
        fx /= mmPorPx; fy /= mmPorPx;
        double dx = fx - hx, dy = fy - hy, d = Math.Sqrt(dx * dx + dy * dy);
        if (!double.IsFinite(d)) { iniciado = false; return (x, y); } // nunca debería pasar: si pasa, la flecha va con la mano
        // Correa: mientras lo filtrado no se aleja de la flecha más que el radio, la flecha queda quieta.
        double ex = fx - ox, ey = fy - oy, e = Math.Sqrt(ex * ex + ey * ey);
        if (e > radioPx) { ox = fx - ex * radioPx / e; oy = fy - ey * radioPx / e; }
        dx = ox - hx; dy = oy - hy; d = Math.Sqrt(dx * dx + dy * dy);
        if (d > topePx) { ox = hx + dx * topePx / d; oy = hy + dy * topePx / d; } // tope: nunca más lejos de la mano
        lx = (int)Math.Round(ox); ly = (int)Math.Round(oy);
        return (lx, ly);
    }
}

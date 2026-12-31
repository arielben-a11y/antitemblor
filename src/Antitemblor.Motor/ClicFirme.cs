namespace Antitemblor.Motor;

/// Clic firme: mientras el botón está apretado, la flecha queda quieta en el punto donde apretó,
/// hasta que la mano se aleja más que el radio (entonces es un arrastre a propósito y la flecha se suelta).
/// Mientras la flecha está frenada, Windows calcula cada movimiento desde el punto frenado,
/// así que el desplazamiento real de la mano es la suma de todos los movimientos frenados.
public sealed class ClicFirme(double radioPx)
{
    bool frenando;
    double ax, ay, sx, sy; // ancla y desplazamiento acumulado

    public void AlApretar(double x, double y) { frenando = true; ax = x; ay = y; sx = sy = 0; }
    public void AlSoltar() => frenando = false;

    /// true: bloquear este movimiento (la flecha no se mueve).
    public bool AlMover(double x, double y)
    {
        if (!frenando) return false;
        sx += x - ax; sy += y - ay;
        if (sx * sx + sy * sy <= radioPx * radioPx) return true;
        frenando = false; // shortcut: se pierden los primeros píxeles del arrastre (como mucho el radio); si molesta, mover la flecha a ancla+suma
        return false;
    }
}

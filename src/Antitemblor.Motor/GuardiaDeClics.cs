namespace Antitemblor.Motor;

/// Decide si cada apretón o soltada de botón pasa. Botón: 0 izquierdo, 1 derecho, 2 medio. Tiempo en segundos.
/// shortcut: el soltado que pasa no se demora, así que un arrastre cortado por el temblor no se recupera; se agrega en la Etapa 1d.
public sealed class GuardiaDeClics
{
    readonly ParametrosGuardia p;
    readonly double[] ultimoSoltar = [double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity];
    readonly double[] ultimoBloqueo = [double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity];
    readonly bool[] bloqueandoActual = new bool[3];

    public int Pasados { get; private set; }
    public int Bloqueados { get; private set; }
    /// Un clic que llega poco después de uno bloqueado: probablemente bloqueamos un clic real.
    public int Dudosos { get; private set; }

    public GuardiaDeClics(ParametrosGuardia parametros) => p = parametros;

    public bool AlApretar(int boton, double t)
    {
        if (t - ultimoSoltar[boton] < p.ReboteMs / 1000)
        {
            bloqueandoActual[boton] = true;
            ultimoBloqueo[boton] = t;
            Bloqueados++;
            return false;
        }
        if (t - ultimoBloqueo[boton] < p.VentanaRepeticionMs / 1000) Dudosos++;
        Pasados++;
        return true;
    }

    public bool AlSoltar(int boton, double t)
    {
        if (bloqueandoActual[boton]) { bloqueandoActual[boton] = false; return false; }
        ultimoSoltar[boton] = t;
        return true;
    }
}

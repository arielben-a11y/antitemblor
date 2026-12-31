namespace Antitemblor.Motor;

/// Métricas de un día de uso, medidas sobre el movimiento crudo alrededor de cada clic.
public sealed record MetricasDelDia(int Clics, double VibracionMm, double SobrepasoMm, int Bloqueados, int Dudosos);

public sealed record Ajuste(ParametrosFiltro Filtro, ParametrosGuardia Guardia, IReadOnlyList<string> Mensajes);

/// Reglas simples, pasos chicos, límites fijos. Vibración alta = más firme; baja (mano tranquila) o pasarse = más ágil.
/// Nunca sale de [MinCorteHzMin, MinCorteHzMax], que Configuracion.Validar limita. La interfaz guarda el ajuste anterior para "Deshacer".
public static class Recalibrador
{
    public static Ajuste Proponer(ParametrosFiltro f, ParametrosGuardia g, MetricasDelDia m, ConfigRecalibracion c)
    {
        var mensajes = new List<string>();
        if (m.Clics < c.ClicsMinimos) return new(f, g, mensajes);

        double corte = f.MinCorteHz;
        if (m.VibracionMm > c.UmbralVibracionMm)
        {
            corte *= 1 - c.CambioMaximo;
            mensajes.Add("Ajusté la estabilidad: ahora el cursor está un poco más firme.");
        }
        else if (m.VibracionMm < c.UmbralCalmaMm)
        {
            corte *= 1 + c.CambioMaximo;
            mensajes.Add("Ajusté la estabilidad: la mano anduvo más tranquila, el cursor responde un poco más rápido.");
        }
        else if (m.SobrepasoMm > c.UmbralSobrepasoMm)
        {
            corte *= 1 + c.CambioMaximo;
            mensajes.Add("Ajusté la estabilidad: ahora el cursor responde un poco más rápido.");
        }

        double rebote = g.ReboteMs;
        if ((double)m.Dudosos / m.Clics > c.UmbralDudosos)
        {
            rebote *= 1 - c.CambioMaximo;
            mensajes.Add("Ajusté los clics: ahora bloqueo menos clics.");
        }
        else if ((double)m.Bloqueados / m.Clics > c.UmbralBloqueos)
        {
            rebote *= 1 + c.CambioMaximo;
            mensajes.Add("Ajusté los clics: ahora bloqueo más clics dobles sin querer.");
        }

        return new(
            f with { MinCorteHz = Math.Clamp(corte, c.MinCorteHzMin, c.MinCorteHzMax) },
            g with { ReboteMs = Math.Clamp(rebote, c.ReboteMsMin, c.ReboteMsMax) },
            mensajes);
    }

    /// Freno al apuntar: el mismo paso para el filtro y la correa, en la misma dirección. Mano con más temblor:
    /// filtro más firme y correa más grande (la flecha se queda más quieta). Mano tranquila: las dos cosas más ágiles.
    /// Siempre dentro de los topes; los mensajes son para registro.txt.
    public static (ConfigApuntar Apuntar, IReadOnlyList<string> Mensajes) ProponerApuntar(ConfigApuntar a, ParametrosGuardia g, MetricasDelDia m, ConfigRecalibracion c)
    {
        var r = Proponer(a.Filtro, g, m, c);
        double cambio = r.Filtro.MinCorteHz / a.Filtro.MinCorteHz;   // < 1 más firme, > 1 más ágil
        double radio = a.RadioQuietoMm;
        if (cambio < 1) radio *= 1 + c.CambioMaximo;
        else if (cambio > 1) radio *= 1 - c.CambioMaximo;
        radio = Math.Clamp(radio, a.RadioQuietoMinMm, a.RadioQuietoMaxMm);
        return (a with { Filtro = r.Filtro, RadioQuietoMm = radio }, r.Mensajes);
    }
}

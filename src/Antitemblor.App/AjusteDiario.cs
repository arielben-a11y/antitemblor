using System.Text;
using Antitemblor.Motor;

namespace Antitemblor.App;

/// Ajuste solo, según el día y las horas de uso: cada `apuntar.ajusteCadaMinutosDeUso` minutos de uso real
/// (minutos en los que se movió el mouse) mide cómo anduvo su mano en ese rato (lo grabado hoy desde el último ajuste)
/// y mueve filtro y correa un paso chico (5%) hacia más firme o más ágil, siempre dentro de los topes.
/// Así sigue a la mano a lo largo del día. Todo queda en registro.txt. Si algo falla, no cambia nada.
static class AjusteDiario
{
    static string ArchivoEstado => Path.Combine(Datos.Raiz, "ajuste_uso.txt"); // "fecha byte_leido minutos_de_uso"
    static int corriendo;

    /// Lo llama el latido. `usado`: se movió el mouse desde el latido anterior. Devuelve la config nueva si cambió algo.
    public static Configuracion? Revisar(Configuracion cfg, double mmPorPx, bool usado, double minutosPorLatido)
    {
        if (cfg.Apuntar.AjusteCadaMinutosDeUso <= 0) return null;
        if (Interlocked.Exchange(ref corriendo, 1) == 1) return null;
        try
        {
            string hoy = DateTime.Now.ToString("yyyy-MM-dd");
            var partes = File.Exists(ArchivoEstado) ? File.ReadAllText(ArchivoEstado).Split(' ') : [];
            bool mismoDia = partes.Length == 3 && partes[0] == hoy;
            long leido = mismoDia && long.TryParse(partes[1], out long l) ? l : 0;
            double minutos = mismoDia && double.TryParse(partes[2], System.Globalization.NumberStyles.Float, Datos.C, out double m) ? m : 0;
            if (usado) minutos += minutosPorLatido;
            Configuracion? nueva = null;

            string archivo = Path.Combine(Datos.Sub("uso"), hoy + ".csv");
            if (minutos >= cfg.Apuntar.AjusteCadaMinutosDeUso && File.Exists(archivo))
            {
                var (eventos, hasta) = Leer(archivo, leido);
                var med = MedidorApuntar.DelDia(eventos, cfg.Apuntar, mmPorPx);
                if (med.Clics >= cfg.RecalibracionApuntar.ClicsMinimos) // si no, sigue juntando
                {
                    var (ap, mensajes) = Recalibrador.ProponerApuntar(cfg.Apuntar, cfg.Guardia, med, cfg.RecalibracionApuntar);
                    Datos.Anotar($"ajuste por uso ({minutos:F0} min de uso, {med.Clics} clics): temblor_al_apuntar_mm={med.VibracionMm:F2} flecha_atras_mm={med.SobrepasoMm:F2} " +
                                 $"corte {cfg.Apuntar.Filtro.MinCorteHz:F3}->{ap.Filtro.MinCorteHz:F3} Hz correa {cfg.Apuntar.RadioQuietoMm:F2}->{ap.RadioQuietoMm:F2} mm {string.Join(" ", mensajes)}");
                    if (ap != cfg.Apuntar)
                    {
                        nueva = cfg with { Apuntar = ap };
                        Datos.GuardarConfig(nueva); // valida antes de guardar: nunca fuera de los topes
                    }
                    leido = hasta; minutos = 0;
                }
            }
            File.WriteAllText(ArchivoEstado, string.Create(Datos.C, $"{hoy} {leido} {minutos:F2}"));
            return nueva;
        }
        catch (Exception e) { Datos.Error("ajuste por uso", e.Message); return null; }
        finally { Volatile.Write(ref corriendo, 0); }
    }

    /// Lee lo grabado desde el byte `desde` hasta la última línea completa. Devuelve los eventos y dónde terminó.
    static (List<EventoUso> Eventos, long Hasta) Leer(string archivo, long desde)
    {
        using var f = new FileStream(archivo, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (desde > f.Length) desde = 0; // el archivo es otro (lo borraron): empieza de nuevo
        f.Position = desde;
        var bytes = new byte[f.Length - desde];
        f.ReadExactly(bytes);
        int fin = Array.LastIndexOf(bytes, (byte)'\n') + 1;
        var eventos = new List<EventoUso>();
        foreach (var l in Encoding.UTF8.GetString(bytes, 0, fin).Split('\n'))
        {
            if (l.Length == 0 || !char.IsDigit(l[0])) continue; // metadatos (#) y encabezados
            var p = l.TrimEnd('\r').Split(',');
            if (p.Length < 6 || p[5] == "1") continue;          // inyectados: no los hizo la mano
            if (double.TryParse(p[0], System.Globalization.NumberStyles.Float, Datos.C, out double t) &&
                int.TryParse(p[1], out int x) && int.TryParse(p[2], out int y) && int.TryParse(p[3], out int tipo))
                eventos.Add(new EventoUso(t / 1000, x, y, tipo));
        }
        return (eventos, desde + fin);
    }
}

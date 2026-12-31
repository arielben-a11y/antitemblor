using System.Text.Json;
using System.Text.Json.Serialization;

namespace Antitemblor.Motor;

// Todos los valores ajustables viven en config/predeterminado.json. `required` hace que falte uno = error claro.
public sealed record ParametrosFiltro
{
    public required double MinCorteHz { get; init; }
    public required double Beta { get; init; }
    public required double CorteDerivadaHz { get; init; }
    public required double VentanaVelocidadMs { get; init; }
    public required int Etapas { get; init; }
}

public sealed record ConfigCalibrador
{
    public required double[] MinCorteHz { get; init; }
    public required double[] Beta { get; init; }
    public required double[] VentanaVelocidadMs { get; init; }
    public required int[] Etapas { get; init; }
    public required double CorteDerivadaHz { get; init; }
    public required double RetrasoMaximoMs { get; init; }
    public required double PesoRetrasoMmPorS { get; init; }
    public required int MuestrasMinimas { get; init; }
    public required double BusquedaRetrasoMs { get; init; }
    public required double PasoRetrasoMs { get; init; }
}

public sealed record ParametrosGuardia
{
    public required double ReboteMs { get; init; }
    public required double VentanaRepeticionMs { get; init; }
}

public sealed record ConfigRecalibracion
{
    public required int ClicsMinimos { get; init; }
    public required double CambioMaximo { get; init; }
    public required double UmbralVibracionMm { get; init; }
    public required double UmbralCalmaMm { get; init; }
    public required double UmbralSobrepasoMm { get; init; }
    public required double UmbralBloqueos { get; init; }
    public required double UmbralDudosos { get; init; }
    public required double MinCorteHzMin { get; init; }
    public required double MinCorteHzMax { get; init; }
    public required double ReboteMsMin { get; init; }
    public required double ReboteMsMax { get; init; }
}

public sealed record ConfigPrueba
{
    public required double ReposoSeg { get; init; }
    public required double SeguirSeg { get; init; }
    public required double VelocidadPuntoMmS { get; init; }
    public required double RadioRecorridoMm { get; init; }
    public required double GraciaSeguirMs { get; init; }
    public required int SostenerBlancos { get; init; }
    public required double SostenerSeg { get; init; }
    public required double GraciaSostenerMs { get; init; }
    public required int ClicBlancos { get; init; }
    public required double ClicTiempoMaxSeg { get; init; }
    public required double RadioBlancoMm { get; init; }
    public required double RadioPuntoMm { get; init; }
    public required double EstadoTiempoMaxSeg { get; init; }
}

public sealed record ConfigGrabacion
{
    public required double BufferSeg { get; init; }
    public required int EventosPorSegundoMax { get; init; }
    public required double AntesDelClicMs { get; init; }
    public required double DespuesDelClicMs { get; init; }
    public required double AnduvoMalSeg { get; init; }
    public required double VigilanteMs { get; init; }
    public required double LatidoSeg { get; init; }
    public required int GuardarDias { get; init; }   // las grabaciones de uso más viejas se borran solas
}

public sealed record ConfigInterfaz
{
    public required double TamanoLetra { get; init; }
    public required double ReiniciarSiVivioSeg { get; init; }
    public required double EsperaInstanciaSeg { get; init; }
}

public sealed record ConfigClicFirme
{
    public required double RadioMm { get; init; }
    public required int MargenArrastreWindowsPx { get; init; }
}

/// Freno al apuntar (0.4): con el botón suelto, la flecha sigue a la mano filtrada y con correa.
public sealed record ConfigApuntar
{
    public required bool Activo { get; init; }
    public required ParametrosFiltro Filtro { get; init; }
    public required double RadioQuietoMm { get; init; }  // correa: la flecha no se mueve mientras la mano no se aleje más que esto
    public required double TopeMm { get; init; }         // la flecha nunca queda más lejos de la mano que esto
    public required double ReposoMs { get; init; }       // sin movimientos este tiempo: la flecha queda donde está y ahí empieza de nuevo
    public required double AjusteCadaMinutosDeUso { get; init; } // cada tanto uso real se mide su mano y se ajusta (0 = no ajusta solo)
    public required double RadioQuietoMinMm { get; init; }  // límites del ajuste automático de la correa
    public required double RadioQuietoMaxMm { get; init; }
}

public sealed record Configuracion
{
    public required ParametrosFiltro Filtro { get; init; }
    public required ParametrosFiltro FiltroFuertePorDefecto { get; init; }
    public required ConfigCalibrador Calibrador { get; init; }
    public required ParametrosGuardia Guardia { get; init; }
    public required ConfigRecalibracion Recalibracion { get; init; }
    public required ConfigPrueba Prueba { get; init; }
    public required ConfigGrabacion Grabacion { get; init; }
    public required ConfigInterfaz Interfaz { get; init; }
    public required ConfigClicFirme ClicFirme { get; init; }
    public required ConfigApuntar Apuntar { get; init; }
    public required ConfigRecalibracion RecalibracionApuntar { get; init; } // clave nueva en 0.4: no hereda los valores viejos de "recalibracion"

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };

    public static Configuracion Leer(string json)
    {
        var c = JsonSerializer.Deserialize<Configuracion>(json, Json) ?? throw new InvalidDataException("Configuración vacía");
        Validar(c);
        return c;
    }

    /// Un config.json editado a mano puede traer valores que rompen la app sin aviso (bufferSeg negativo = no arranca).
    /// Todo número tiene que ser finito y no negativo, y lo que divide o dimensiona, mayor que cero.
    /// Si falla, CargarConfig cae al predeterminado y lo anota.
    public static void Validar(Configuracion c)
    {
        foreach (var seccion in typeof(Configuracion).GetProperties())
        {
            var obj = seccion.GetValue(c);
            if (obj is null) continue;
            foreach (var p in obj.GetType().GetProperties())
            {
                var valores = p.GetValue(obj) switch
                {
                    double d => new[] { d },
                    int i => new double[] { i },
                    double[] ds => ds,
                    int[] xs => xs.Select(x => (double)x).ToArray(),
                    _ => Array.Empty<double>(),
                };
                foreach (var x in valores)
                    if (!double.IsFinite(x) || x < 0)
                        throw new InvalidDataException($"{seccion.Name}.{p.Name} = {x}: tiene que ser un número finito y no negativo");
            }
        }
        void Positivo(string nombre, double x) { if (x <= 0) throw new InvalidDataException($"{nombre} = {x}: tiene que ser mayor que cero"); }
        Positivo("grabacion.bufferSeg", c.Grabacion.BufferSeg);
        Positivo("grabacion.eventosPorSegundoMax", c.Grabacion.EventosPorSegundoMax);
        Positivo("grabacion.vigilanteMs", c.Grabacion.VigilanteMs);
        Positivo("grabacion.latidoSeg", c.Grabacion.LatidoSeg);
        Positivo("filtro.etapas", c.Filtro.Etapas);
        Positivo("filtroFuertePorDefecto.etapas", c.FiltroFuertePorDefecto.Etapas);
        Positivo("interfaz.tamanoLetra", c.Interfaz.TamanoLetra);
        Positivo("grabacion.guardarDias", c.Grabacion.GuardarDias);
        // El mouse tiene que andar siempre: un radio enorme frenaría los arrastres, un margen enorme los anularía.
        void Hasta(string nombre, double x, double max) { if (x > max) throw new InvalidDataException($"{nombre} = {x}: como mucho {max}"); }
        Hasta("clicFirme.radioMm", c.ClicFirme.RadioMm, 8);
        Hasta("clicFirme.margenArrastreWindowsPx", c.ClicFirme.MargenArrastreWindowsPx, 40);
        // Freno al apuntar: mueve la flecha siempre, así que los topes son más estrictos. Un corte muy bajo o una correa
        // grande harían que la flecha no llegue adonde va la mano.
        void Entre(string nombre, double x, double min, double max) { if (x < min || x > max) throw new InvalidDataException($"{nombre} = {x}: tiene que estar entre {min} y {max}"); }
        var a = c.Apuntar;
        Entre("apuntar.filtro.minCorteHz", a.Filtro.MinCorteHz, 0.2, 10);   // el tope asegura que la flecha siga a la mano
        Entre("apuntar.filtro.beta", a.Filtro.Beta, 0, 1);
        Entre("apuntar.filtro.corteDerivadaHz", a.Filtro.CorteDerivadaHz, 0.1, 10);
        Entre("apuntar.filtro.ventanaVelocidadMs", a.Filtro.VentanaVelocidadMs, 0, 500);
        Entre("apuntar.filtro.etapas", a.Filtro.Etapas, 1, 3);
        Entre("apuntar.radioQuietoMm", a.RadioQuietoMm, 0, 3);
        Entre("apuntar.topeMm", a.TopeMm, Math.Max(0.5, a.RadioQuietoMm), 8);
        Entre("apuntar.reposoMs", a.ReposoMs, 50, 2000);
        if (a.AjusteCadaMinutosDeUso != 0) Entre("apuntar.ajusteCadaMinutosDeUso", a.AjusteCadaMinutosDeUso, 10, 1440);
        Entre("apuntar.radioQuietoMaxMm", a.RadioQuietoMaxMm, a.RadioQuietoMinMm, Math.Min(3, a.TopeMm));
        Entre("apuntar.radioQuietoMm", a.RadioQuietoMm, a.RadioQuietoMinMm, a.RadioQuietoMaxMm);
        var r = c.RecalibracionApuntar;
        Entre("recalibracionApuntar.minCorteHzMin", r.MinCorteHzMin, 0.2, 10);
        Entre("recalibracionApuntar.minCorteHzMax", r.MinCorteHzMax, r.MinCorteHzMin, 10);
        Hasta("recalibracionApuntar.cambioMaximo", r.CambioMaximo, 0.2);
    }

    /// Los límites del ajuste al apuntar los decide la versión, no el ajuste: se toman siempre del predeterminado
    /// (si no, una versión nueva nunca llega a una PC que ya tiene config.json). Lo ajustado se conserva dentro
    /// de los límites nuevos. Si estaba clavado en el límite firme viejo, da un salto de dos pasos hacia lo firme
    /// (no hasta el límite nuevo: desde ahí sigue el ajuste por uso, que sube solo mientras su mano lo pida).
    public static Configuracion RefrescarLimites(Configuracion suya, Configuracion pred)
    {
        var a = suya.Apuntar; var pa = pred.Apuntar;
        var r = suya.RecalibracionApuntar; var pr = pred.RecalibracionApuntar;
        if (a.TopeMm == pa.TopeMm && a.RadioQuietoMinMm == pa.RadioQuietoMinMm && a.RadioQuietoMaxMm == pa.RadioQuietoMaxMm
            && a.AjusteCadaMinutosDeUso == pa.AjusteCadaMinutosDeUso && r == pr) return suya;
        double salto = 2 * pr.CambioMaximo;
        double corte = a.Filtro.MinCorteHz <= r.MinCorteHzMin + 1e-6 ? a.Filtro.MinCorteHz * (1 - salto) : a.Filtro.MinCorteHz;
        double radio = a.RadioQuietoMm >= a.RadioQuietoMaxMm - 0.05 ? a.RadioQuietoMm * (1 + salto) : a.RadioQuietoMm;
        var nueva = suya with
        {
            Apuntar = a with
            {
                TopeMm = pa.TopeMm, RadioQuietoMinMm = pa.RadioQuietoMinMm, RadioQuietoMaxMm = pa.RadioQuietoMaxMm,
                AjusteCadaMinutosDeUso = pa.AjusteCadaMinutosDeUso,
                RadioQuietoMm = Math.Clamp(radio, pa.RadioQuietoMinMm, pa.RadioQuietoMaxMm),
                Filtro = a.Filtro with { MinCorteHz = Math.Clamp(corte, pr.MinCorteHzMin, pr.MinCorteHzMax) },
            },
            RecalibracionApuntar = pr,
        };
        Validar(nueva);
        return nueva;
    }

    /// Config de una versión anterior: parte del predeterminado nuevo y le pone encima los valores del usuario
    /// que siguen existiendo, así una actualización suma valores nuevos sin borrar lo ajustado para esa persona.
    /// Lo que ya no existe en el predeterminado se descarta. Lanza si el JSON del usuario no se puede leer.
    public static string Fusionar(string predeterminado, string usuario)
    {
        var docOpt = new System.Text.Json.Nodes.JsonNodeOptions { PropertyNameCaseInsensitive = true };
        var leer = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
        var baseNodo = System.Text.Json.Nodes.JsonNode.Parse(predeterminado, docOpt, leer)!.AsObject();
        var suyo = System.Text.Json.Nodes.JsonNode.Parse(usuario, docOpt, leer) as System.Text.Json.Nodes.JsonObject
                   ?? throw new InvalidDataException("La config del usuario no es un objeto");
        Encima(baseNodo, suyo);
        return baseNodo.ToJsonString(Json);
    }

    static void Encima(System.Text.Json.Nodes.JsonObject destino, System.Text.Json.Nodes.JsonObject origen)
    {
        foreach (var (clave, valorNuevo) in destino.ToList())
        {
            if (!origen.TryGetPropertyValue(clave, out var suyo) || suyo is null) continue;
            if (valorNuevo is System.Text.Json.Nodes.JsonObject d && suyo is System.Text.Json.Nodes.JsonObject o) Encima(d, o);
            else if (valorNuevo?.GetValueKind() == suyo.GetValueKind()) destino[clave] = suyo.DeepClone();  // mismo tipo: gana el usuario
        }
    }
}

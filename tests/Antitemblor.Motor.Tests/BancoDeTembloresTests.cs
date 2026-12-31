using Antitemblor.Motor;

namespace Antitemblor.Motor.Tests;

/// Cada cambio al filtro o a la calibración tiene que pasar este banco.
public class BancoDeTembloresTests
{
    static readonly Configuracion Cfg = Configuracion.Leer(File.ReadAllText("predeterminado.json"));
    const double RadioBotonMm = 4; // un botón chico de Windows mide unos 15 px

    // Reducción mínima de temblor exigida por perfil: al sostener y al moverse.
    // Parkinson baja al moverse y queda cerca de 1 píxel, por eso se le pide menos en movimiento (al arrastrar rápido el filtro se abre a propósito).
    public static TheoryData<Perfil, double, double> Perfiles => new()
    {
        { Perfil.EsencialLeve, 0.30, 0.30 },
        { Perfil.EsencialFuerte, 0.70, 0.70 },
        { Perfil.Parkinson, 0.70, 0.20 },
        { Perfil.Irregular, 0.50, 0.50 },
    };

    static ResultadoCalibracion Calibrar(Perfil p) =>
        Calibrador.Elegir(Simulador.Calibracion(p, 1), Cfg.Calibrador, Cfg.FiltroFuertePorDefecto);

    [Theory, MemberData(nameof(Perfiles))]
    public void Sostener_ReduceElTemblor(Perfil perfil, double reduccionMinima, double _)
    {
        var p = Calibrar(perfil).Parametros;
        for (int s = 10; s < 15; s++)
        {
            var m = Simulador.Generar(perfil, Simulador.Sostener(0, 0), 3, s);
            var (fx, fy) = Calibrador.Aplicar(m, p);
            int desde = m.Length / 6;
            double crudo = Metricas.Vibracion(m.Select(x => x.X).ToArray().AsSpan(desde), m.Select(x => x.Y).ToArray().AsSpan(desde));
            double filtrado = Metricas.Vibracion(fx.AsSpan(desde), fy.AsSpan(desde));
            Assert.True(filtrado <= (1 - reduccionMinima) * crudo, $"{perfil} semilla {s}: crudo {crudo:F2} mm, filtrado {filtrado:F2} mm");
        }
    }

    [Theory, MemberData(nameof(Perfiles))]
    public void SeguirYArrastrar_ReduceSinDemasiadoRetraso(Perfil perfil, double _, double reduccionMinima)
    {
        var p = Calibrar(perfil).Parametros;
        foreach (var v in new[] { 20.0, 60.0 }) // seguir una línea despacio y arrastrar
        {
            var m = Simulador.Generar(perfil, Simulador.Linea(v), 4, 20 + (int)v, graciaSeg: 0.5);
            var crudo = Calibrador.MedirCrudo(m, Cfg.Calibrador.BusquedaRetrasoMs, Cfg.Calibrador.PasoRetrasoMs);
            var (fx, fy) = Calibrador.Aplicar(m, p);
            var filt = Calibrador.Medir(m, fx, fy, Cfg.Calibrador.BusquedaRetrasoMs, Cfg.Calibrador.PasoRetrasoMs);
            Assert.True(filt.ResidualMm <= (1 - reduccionMinima) * crudo.ResidualMm,
                $"{perfil} {v} mm/s: crudo {crudo.ResidualMm:F2}, filtrado {filt.ResidualMm:F2}");
            Assert.True(filt.RetrasoMs - crudo.RetrasoMs <= Cfg.Calibrador.RetrasoMaximoMs,
                $"{perfil} {v} mm/s: retraso agregado {filt.RetrasoMs - crudo.RetrasoMs} ms");
        }
    }

    [Theory, MemberData(nameof(Perfiles))]
    public void IrAUnBoton_MenosClicsFueraYSinPasarse(Perfil perfil, double _, double __)
    {
        var p = Calibrar(perfil).Parametros;
        int fueraCrudo = 0, fueraFiltrado = 0;
        double sobreCrudo = 0, sobreFiltrado = 0;
        const int intentos = 20;
        for (int s = 0; s < intentos; s++)
        {
            var m = Simulador.Generar(perfil, Simulador.Alcanzar(120, 40, 0.9), 2.2, 100 + s);
            var (fx, fy) = Calibrador.Aplicar(m, p);
            int clic = m.Length - 1; // hace clic al final, después de apuntar
            if (Math.Sqrt(Sq(m[clic].X - 120) + Sq(m[clic].Y - 40)) > RadioBotonMm) fueraCrudo++;
            if (Math.Sqrt(Sq(fx[clic] - 120) + Sq(fy[clic] - 40)) > RadioBotonMm) fueraFiltrado++;
            sobreCrudo += Metricas.Sobrepaso(m.Select(x => x.X).ToArray(), m.Select(x => x.Y).ToArray(), 0, 0, 120, 40);
            sobreFiltrado += Metricas.Sobrepaso(fx, fy, 0, 0, 120, 40);
        }
        Assert.True(fueraFiltrado <= fueraCrudo, $"{perfil}: clics fuera crudo {fueraCrudo}, filtrado {fueraFiltrado}");
        Assert.True(sobreFiltrado <= sobreCrudo + 0.5 * intentos, $"{perfil}: sobrepaso crudo {sobreCrudo / intentos:F2}, filtrado {sobreFiltrado / intentos:F2}");
    }

    static double Sq(double v) => v * v;

    [Fact]
    public void VelocidadPorVentana_SuperaAlOneEuroClasico_ConTemblorFuerte()
    {
        var m = Simulador.Calibracion(Perfil.EsencialFuerte, 7);
        var c = Cfg.Calibrador;
        var clasico = Calibrador.Elegir(m, c with { VentanaVelocidadMs = [0], Etapas = [1] }, Cfg.FiltroFuertePorDefecto);
        var ventana = Calibrador.Elegir(m, c with { VentanaVelocidadMs = [.. c.VentanaVelocidadMs.Where(w => w > 0)] }, Cfg.FiltroFuertePorDefecto);
        Assert.True(ventana.Filtrado.ResidualMm < clasico.Filtrado.ResidualMm,
            $"ventana {ventana.Filtrado.ResidualMm:F2} mm, clásico {clasico.Filtrado.ResidualMm:F2} mm");
    }

    [Fact]
    public void Calibracion_SinDatosSuficientes_UsaElFiltroFuerte()
    {
        var m = Simulador.Generar(Perfil.EsencialFuerte, Simulador.Sostener(0, 0), 1, 1);
        var r = Calibrador.Elegir(m, Cfg.Calibrador, Cfg.FiltroFuertePorDefecto);
        Assert.True(r.PorDefecto);
        Assert.Equal(Cfg.FiltroFuertePorDefecto, r.Parametros);
    }

    [Fact]
    public void Calibracion_SinTemblor_AvisaQueNoMejora()
    {
        var m = Enumerable.Range(0, 2000).Select(i => { double t = i / 125.0, x = 20 * Math.Cos(t), y = 20 * Math.Sin(t); return new Muestra(t, x, y, x, y, true); }).ToArray();
        Assert.False(Calibrador.Elegir(m, Cfg.Calibrador, Cfg.FiltroFuertePorDefecto).Mejora);
    }

    [Fact]
    public void Calibracion_ConTemblorFuerte_Mejora() => Assert.True(Calibrar(Perfil.EsencialFuerte).Mejora);
}

using Antitemblor.Motor;

namespace Antitemblor.Motor.Tests;

/// 0.4: freno al apuntar (botón suelto). Mueve la flecha siempre, así que lo central es que nunca se aleje de la mano.
public class ApuntarTests
{
    static readonly Configuracion Cfg = Configuracion.Leer(File.ReadAllText("predeterminado.json"));
    static readonly ConfigApuntar A = Cfg.Apuntar;
    const double Mm = Simulador.MmPorPx;

    /// Pasa una mano simulada (mm) por el freno como lo hace el gancho: Windows suma el movimiento a la flecha.
    static (double[] Fx, double[] Fy, double[] Hx, double[] Hy) Correr(Muestra[] m, ConfigApuntar a)
    {
        var f = new FrenoAlApuntar(a.Filtro, Mm, a.TopeMm, a.ReposoMs, a.RadioQuietoMm);
        int cx = Px(m[0].X), cy = Px(m[0].Y);
        var r = (new double[m.Length], new double[m.Length], new double[m.Length], new double[m.Length]);
        for (int i = 0; i < m.Length; i++)
        {
            if (i > 0) (cx, cy) = f.AlMover(m[i].T, cx + Px(m[i].X) - Px(m[i - 1].X), cy + Px(m[i].Y) - Px(m[i - 1].Y), cx, cy);
            r.Item1[i] = cx * Mm; r.Item2[i] = cy * Mm;
            r.Item3[i] = f.Mano.X * Mm; r.Item4[i] = f.Mano.Y * Mm;
        }
        return r;
    }

    static int Px(double mm) => (int)Math.Round(mm / Mm);
    static double Dist(double ax, double ay, double bx, double by) => Math.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by));

    [Theory]
    [InlineData(Perfil.EsencialFuerte, 0.5)]
    [InlineData(Perfil.Irregular, 0.4)]
    [InlineData(Perfil.Parkinson, 0.5)]
    public void Apuntando_LaFlechaTiemblaMenosQueLaMano(Perfil perfil, double reduccionMinima)
    {
        for (int s = 0; s < 5; s++)
        {
            var m = Simulador.Generar(perfil, Simulador.Sostener(0, 0), 3, 300 + s);
            var (fx, fy, hx, hy) = Correr(m, A);
            int desde = m.Length / 6;
            double mano = Metricas.Vibracion(hx.AsSpan(desde), hy.AsSpan(desde)), flecha = Metricas.Vibracion(fx.AsSpan(desde), fy.AsSpan(desde));
            Assert.True(flecha <= (1 - reduccionMinima) * mano, $"{perfil} semilla {s}: mano {mano:F2} mm, flecha {flecha:F2} mm");
        }
    }

    [Theory]
    [InlineData(Perfil.EsencialFuerte, 100)]
    [InlineData(Perfil.EsencialLeve, 300)]
    [InlineData(Perfil.Irregular, 600)]
    public void MoviendoRapido_LaFlechaNuncaQuedaMasLejosQueElTope(Perfil perfil, double velocidad)
    {
        var m = Simulador.Generar(perfil, Simulador.Linea(velocidad), 2, 7);
        var (fx, fy, hx, hy) = Correr(m, A);
        for (int i = 0; i < m.Length; i++)
            Assert.True(Dist(fx[i], fy[i], hx[i], hy[i]) <= A.TopeMm + Mm, $"muestra {i}: {Dist(fx[i], fy[i], hx[i], hy[i]):F2} mm");
        Assert.True(fx[^1] > 0.9 * velocidad * 2 - A.TopeMm, "la flecha llega casi hasta donde fue la mano");
    }

    [Fact]
    public void SinTemblor_LlegaAdondeVaLaMano()
    {
        // 1 s a 20 mm/s y después quieta (el mouse sigue mandando eventos sin moverse, como el sondeo real).
        var m = Enumerable.Range(0, 250).Select(i => { double t = i / 125.0, x = Math.Min(t, 1) * 20; return new Muestra(t, x, 0, x, 0, true); }).ToArray();
        var (fx, fy, hx, hy) = Correr(m, A);
        Assert.True(Dist(fx[^1], fy[^1], hx[^1], hy[^1]) <= A.RadioQuietoMm + Mm, $"quedó a {Dist(fx[^1], fy[^1], hx[^1], hy[^1]):F2} mm");
    }

    [Fact]
    public void TrasUnRato_QuietoEmpiezaDeNuevoDondeEstaLaFlecha_SinSaltos()
    {
        var f = new FrenoAlApuntar(A.Filtro, Mm, A.TopeMm, A.ReposoMs, A.RadioQuietoMm);
        int cx = 500, cy = 500;
        for (int i = 0; i < 100; i++) (cx, cy) = f.AlMover(i / 125.0, cx + 3, cy, cx, cy); // se mueve rápido
        // pasa más que reposoMs sin eventos; la flecha la movió otro programa a (100, 100)
        var (x, y) = f.AlMover(100 / 125.0 + A.ReposoMs / 1000 + 0.1, 101, 100, 100, 100);
        Assert.True(Dist(x, y, 100, 100) <= 2, $"saltó a ({x}, {y})");
        Assert.Equal((101.0, 100.0), f.Mano);
    }

    [Fact]
    public void OtroProgramaMueveLaFlecha_NoLaDevuelve()
    {
        var f = new FrenoAlApuntar(A.Filtro, Mm, A.TopeMm, A.ReposoMs, A.RadioQuietoMm);
        int cx = 500, cy = 500;
        for (int i = 0; i < 50; i++) (cx, cy) = f.AlMover(i / 125.0, cx + (i % 2 == 0 ? 4 : -4), cy, cx, cy);
        var (x, y) = f.AlMover(50 / 125.0, 1201, 800, 1200, 800); // sin pausa: la flecha apareció en (1200, 800)
        Assert.True(Dist(x, y, 1200, 800) <= 2, $"la devolvió a ({x}, {y})");
    }

    [Fact]
    public void EntradasRaras_NuncaSeAlejaDeLaMano()
    {
        var f = new FrenoAlApuntar(A.Filtro, Mm, A.TopeMm, A.ReposoMs, A.RadioQuietoMm);
        double topePx = A.TopeMm / Mm + 1;
        int cx = 0, cy = 0;
        (double t, int dx, int dy)[] casos = [(0, 0, 0), (0.01, 5000, -3000), (0.01, 1, 1), (0.005, -7000, 9000), (0.02, int.MaxValue / 4, 0), (1e9, 3, 3)];
        foreach (var (t, dx, dy) in casos)
        {
            (cx, cy) = f.AlMover(t, cx + dx, cy + dy, cx, cy);
            Assert.True(Dist(cx, cy, f.Mano.X, f.Mano.Y) <= topePx, $"t={t}: flecha ({cx}, {cy}), mano {f.Mano}");
        }
    }

    [Theory]
    [InlineData("\"radioQuietoMm\": 1.0", "\"radioQuietoMm\": 5")]
    [InlineData("\"topeMm\": 6", "\"topeMm\": 20")]
    [InlineData("\"topeMm\": 6", "\"topeMm\": 0.5")]           // menor que la correa: la flecha no podría seguir a la mano
    [InlineData("\"reposoMs\": 300", "\"reposoMs\": 5000")]
    [InlineData("\"minCorteHz\": 1.0, \"beta\": 0.05", "\"minCorteHz\": 0.05, \"beta\": 0.05")]
    [InlineData("\"minCorteHz\": 1.0, \"beta\": 0.05", "\"minCorteHz\": 1.0, \"beta\": 5")]
    [InlineData("\"minCorteHzMin\": 0.25", "\"minCorteHzMin\": 0.1")]
    [InlineData("\"minCorteHzMax\": 2,\n    \"reboteMsMin\": 40,\n    \"reboteMsMax\": 200\n  }\n}", "\"minCorteHzMax\": 0.2,\n    \"reboteMsMin\": 40,\n    \"reboteMsMax\": 200\n  }\n}")]
    public void Config_ValoresDelFrenoQueTrabanLaFlecha_SeRechazan(string bien, string mal)
    {
        var json = File.ReadAllText("predeterminado.json").ReplaceLineEndings("\n");
        Assert.Contains(bien, json);
        Assert.Throws<InvalidDataException>(() => Configuracion.Leer(json.Replace(bien, mal)));
    }

    [Fact]
    public void ConfigDeLa03_SeFusiona_YElFrenoArrancaConLosValoresNuevos()
    {
        var pred = File.ReadAllText("predeterminado.json");
        // la de la 0.3: sin "apuntar" ni "recalibracionApuntar", con la recalibración vieja (minCorteHzMin 0.1)
        var nodo = System.Text.Json.Nodes.JsonNode.Parse(pred, documentOptions: new() { CommentHandling = System.Text.Json.JsonCommentHandling.Skip })!.AsObject();
        nodo.Remove("apuntar"); nodo.Remove("recalibracionApuntar");
        var c = Configuracion.Leer(Configuracion.Fusionar(pred, nodo.ToJsonString()));
        Assert.Equal(Cfg.Apuntar, c.Apuntar with { Filtro = c.Apuntar.Filtro });
        Assert.Equal(Cfg.Apuntar.Filtro, c.Apuntar.Filtro);
        Assert.Equal(Cfg.RecalibracionApuntar.MinCorteHzMin, c.RecalibracionApuntar.MinCorteHzMin);
    }

    [Fact]
    public void AjusteDiario_PasosChicos_YNuncaSaleDeLosTopes()
    {
        var r = Cfg.RecalibracionApuntar;
        var f = A.Filtro;
        var mal = new MetricasDelDia(100, r.UmbralVibracionMm + 0.5, 1, 0, 0);
        var bien = new MetricasDelDia(100, r.UmbralCalmaMm - 0.2, 1, 0, 0);
        Assert.Equal(f.MinCorteHz * (1 - r.CambioMaximo), Recalibrador.Proponer(f, Cfg.Guardia, mal, r).Filtro.MinCorteHz, 9);
        Assert.Equal(f.MinCorteHz * (1 + r.CambioMaximo), Recalibrador.Proponer(f, Cfg.Guardia, bien, r).Filtro.MinCorteHz, 9);
        Assert.Equal(f, Recalibrador.Proponer(f, Cfg.Guardia, mal with { Clics = r.ClicsMinimos - 1 }, r).Filtro);
        Assert.Equal(f, Recalibrador.Proponer(f, Cfg.Guardia, mal with { VibracionMm = double.NaN, SobrepasoMm = double.NaN }, r).Filtro);
        var g = f;
        for (int d = 0; d < 200; d++) g = Recalibrador.Proponer(g, Cfg.Guardia, mal, r).Filtro;
        Assert.Equal(r.MinCorteHzMin, g.MinCorteHz);
        for (int d = 0; d < 200; d++) g = Recalibrador.Proponer(g, Cfg.Guardia, bien, r).Filtro;
        Assert.Equal(r.MinCorteHzMax, g.MinCorteHz);
        // lo que sale del ajuste diario siempre pasa la validación
        Configuracion.Validar(Cfg with { Apuntar = A with { Filtro = g } });
    }

    [Fact]
    public void AjustePorUso_ManoMal_FiltroMasFirmeYCorreaMasGrande_YAlReves_SinSalirDeLosTopes()
    {
        var r = Cfg.RecalibracionApuntar;
        var mal = new MetricasDelDia(100, r.UmbralVibracionMm + 0.5, 1, 0, 0);
        var bien = new MetricasDelDia(100, r.UmbralCalmaMm - 0.2, 1, 0, 0);
        var (firme, _) = Recalibrador.ProponerApuntar(A, Cfg.Guardia, mal, r);
        Assert.True(firme.Filtro.MinCorteHz < A.Filtro.MinCorteHz && firme.RadioQuietoMm > A.RadioQuietoMm);
        var (agil, _) = Recalibrador.ProponerApuntar(A, Cfg.Guardia, bien, r);
        Assert.True(agil.Filtro.MinCorteHz > A.Filtro.MinCorteHz && agil.RadioQuietoMm < A.RadioQuietoMm);
        Assert.Equal(A, Recalibrador.ProponerApuntar(A, Cfg.Guardia, mal with { Clics = r.ClicsMinimos - 1 }, r).Apuntar);
        var a = A;
        for (int h = 0; h < 300; h++)
        {
            a = Recalibrador.ProponerApuntar(a, Cfg.Guardia, h < 150 ? mal : bien, r).Apuntar;
            Configuracion.Validar(Cfg with { Apuntar = a }); // cada hora de ajuste sigue siendo una config válida
        }
        Assert.Equal(A.RadioQuietoMinMm, a.RadioQuietoMm, 9);
    }

    [Fact]
    public void AjustePorUso_Cada25Minutos_ConVentanasDeAlMenos100Clics()
    {
        // Con datos de uso real: con 1 hora tardaba demasiado; con 25 min y 100 clics por revisión sigue a la mano
        // sin saltar por ratos cortos. Menos de 25 min no mejora: llega al mismo lugar con más idas y vueltas.
        Assert.Equal(25, Cfg.Apuntar.AjusteCadaMinutosDeUso);
        Assert.True(Cfg.RecalibracionApuntar.ClicsMinimos >= 100);
        Assert.True(Cfg.RecalibracionApuntar.UmbralCalmaMm < Cfg.RecalibracionApuntar.UmbralVibracionMm);
        var r = Cfg.RecalibracionApuntar;
        var malCorto = new MetricasDelDia(r.ClicsMinimos - 1, r.UmbralVibracionMm + 0.5, 1, 0, 0);
        Assert.Equal(A, Recalibrador.ProponerApuntar(A, Cfg.Guardia, malCorto, r).Apuntar); // un rato con pocos clics no cambia nada
    }

    [Theory]
    [InlineData("\"ajusteCadaMinutosDeUso\": 25", "\"ajusteCadaMinutosDeUso\": 2")]
    [InlineData("\"radioQuietoMaxMm\": 3", "\"radioQuietoMaxMm\": 6")]
    [InlineData("\"radioQuietoMinMm\": 0.6", "\"radioQuietoMinMm\": 1.5")] // la correa actual (1) quedaría fuera
    public void Config_AjustePorUsoFueraDeRango_SeRechaza(string bien, string mal)
    {
        var json = File.ReadAllText("predeterminado.json");
        Assert.Contains(bien, json);
        Assert.Throws<InvalidDataException>(() => Configuracion.Leer(json.Replace(bien, mal)));
    }

    [Fact]
    public void MedidorDelDia_DistingueUnDiaMaloDeUnoBueno()
    {
        static IEnumerable<EventoUso> Dia(Perfil p)
        {
            double t0 = 0;
            for (int c = 0; c < 40; c++)
            {
                var m = Simulador.Generar(p, Simulador.Alcanzar(60, 20, 0.8), 2.2, 500 + c);
                foreach (var s in m) yield return new EventoUso(t0 + s.T, Px(s.X), Px(s.Y), 0);
                t0 += m[^1].T;
                yield return new EventoUso(t0 + 0.005, Px(m[^1].X), Px(m[^1].Y), 1);
                yield return new EventoUso(t0 + 0.1, Px(m[^1].X), Px(m[^1].Y), 2);
                t0 += 1;
            }
        }
        var malo = MedidorApuntar.DelDia(Dia(Perfil.EsencialFuerte), A, Mm);
        var bueno = MedidorApuntar.DelDia(Dia(Perfil.EsencialLeve), A, Mm);
        Assert.Equal(40, malo.Clics);
        Assert.True(malo.VibracionMm > 2 * bueno.VibracionMm, $"malo {malo.VibracionMm:F2}, bueno {bueno.VibracionMm:F2}");
        Assert.True(malo.SobrepasoMm <= A.TopeMm + Mm);
    }

    [Fact]
    public void CalibracionParaApuntar_ConTemblorFuerte_MejoraYQuedaDentroDeLosTopes()
    {
        var r = Calibrador.ElegirApuntar(Simulador.Calibracion(Perfil.EsencialFuerte, 1), Cfg.Calibrador, A, Mm);
        Assert.False(r.PorDefecto);
        Assert.True(r.Mejora, $"quieto crudo {r.Crudo.ResidualMm:F2}, con freno {r.Filtrado.ResidualMm:F2}");
        Configuracion.Validar(Cfg with { Apuntar = A with { Filtro = r.Parametros } });
    }

    [Fact]
    public void CalibracionParaApuntar_SinDatos_DejaLoQueHabia()
    {
        var m = Simulador.Generar(Perfil.EsencialFuerte, Simulador.Sostener(0, 0), 1, 1);
        var r = Calibrador.ElegirApuntar(m, Cfg.Calibrador, A, Mm);
        Assert.True(r.PorDefecto);
        Assert.Equal(A.Filtro, r.Parametros);
    }

    [Fact]
    public void RefrescarLimites_ClavadaEnElTopeViejo_PasaAlTopeNuevo()
    {
        // Config de la 0.5.1 después de semanas de uso: ajuste al máximo de firmeza de entonces (corte 0.5, correa 1.98 de 2, tope 4).
        var vieja = Cfg with
        {
            Apuntar = Cfg.Apuntar with { TopeMm = 4, RadioQuietoMaxMm = 2, RadioQuietoMm = 1.98, Filtro = Cfg.Apuntar.Filtro with { MinCorteHz = 0.5 } },
            RecalibracionApuntar = Cfg.RecalibracionApuntar with { MinCorteHzMin = 0.5 },
        };
        var n = Configuracion.RefrescarLimites(vieja, Cfg);
        Assert.Equal(Cfg.Apuntar.TopeMm, n.Apuntar.TopeMm);
        Assert.Equal(Cfg.Apuntar.RadioQuietoMaxMm, n.Apuntar.RadioQuietoMaxMm);
        Assert.Equal(0.5 * (1 - 2 * Cfg.RecalibracionApuntar.CambioMaximo), n.Apuntar.Filtro.MinCorteHz, 6);
        Assert.Equal(1.98 * (1 + 2 * Cfg.RecalibracionApuntar.CambioMaximo), n.Apuntar.RadioQuietoMm, 6);
        Assert.True(n.Apuntar.Filtro.MinCorteHz < 0.5 && n.Apuntar.RadioQuietoMm > 2, "tiene que quedar más firme que antes");
        Assert.True(n.Apuntar.Filtro.MinCorteHz > n.RecalibracionApuntar.MinCorteHzMin, "y con lugar para que el ajuste por uso siga subiendo");

        // En el medio del rango: lo ajustado se conserva.
        var medio = vieja with { Apuntar = vieja.Apuntar with { RadioQuietoMm = 1.3, Filtro = vieja.Apuntar.Filtro with { MinCorteHz = 0.8 } } };
        var m = Configuracion.RefrescarLimites(medio, Cfg);
        Assert.Equal(1.3, m.Apuntar.RadioQuietoMm);
        Assert.Equal(0.8, m.Apuntar.Filtro.MinCorteHz);

        // Ya con los límites de esta versión: no cambia nada (no reescribe config.json en cada arranque).
        Assert.Same(n, Configuracion.RefrescarLimites(n, Cfg));
    }
}

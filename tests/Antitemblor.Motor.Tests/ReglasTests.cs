using Antitemblor.Motor;

namespace Antitemblor.Motor.Tests;

public class ReglasTests
{
    static readonly Configuracion Cfg = Configuracion.Leer(File.ReadAllText("predeterminado.json"));

    [Fact]
    public void Config_DeVersionAnterior_SinValoresNuevos_SeRechaza()
    {
        // La 0.1 no tenía latidoSeg: tiene que fallar para que la app la reemplace por la nueva.
        var vieja = File.ReadAllText("predeterminado.json").Replace("\"latidoSeg\": 60", "");
        Assert.ThrowsAny<System.Text.Json.JsonException>(() => Configuracion.Leer(vieja));
    }

    [Fact]
    public void Config_DeVersionAnterior_SeFusiona_SinPerderLoAjustado()
    {
        // La usuaria tenía su filtro ajustado y le falta latidoSeg (valor nuevo): conserva su ajuste y suma el nuevo.
        string pred = File.ReadAllText("predeterminado.json");
        var vieja = System.Text.Json.Nodes.JsonNode.Parse(pred)!.AsObject();
        vieja["filtro"]!["minCorteHz"] = 1.6;
        vieja["grabacion"]!.AsObject().Remove("latidoSeg");
        vieja["valorQueYaNoExiste"] = 3;
        vieja["guardia"]!["reboteMs"] = "texto roto";  // tipo equivocado: queda el predeterminado
        var c = Configuracion.Leer(Configuracion.Fusionar(pred, vieja.ToJsonString()));
        Assert.Equal(1.6, c.Filtro.MinCorteHz);
        Assert.Equal(Cfg.Grabacion.LatidoSeg, c.Grabacion.LatidoSeg);
        Assert.Equal(Cfg.Guardia.ReboteMs, c.Guardia.ReboteMs);
        Assert.ThrowsAny<Exception>(() => Configuracion.Fusionar(pred, "{ esto no es json"));
    }

    [Theory]
    [InlineData("\"bufferSeg\": 30", "\"bufferSeg\": -5")]
    [InlineData("\"bufferSeg\": 30", "\"bufferSeg\": 0")]
    [InlineData("\"minCorteHz\": 0.5", "\"minCorteHz\": \"NaN\"")]
    [InlineData("\"latidoSeg\": 60", "\"latidoSeg\": \"Infinity\"")]
    public void Config_ConValoresAbsurdos_SeRechaza(string original, string roto)
    {
        string pred = File.ReadAllText("predeterminado.json");
        Assert.Contains(original, pred);  // si cambia el predeterminado, el test tiene que acompañar
        Assert.ThrowsAny<InvalidDataException>(() => Configuracion.Leer(pred.Replace(original, roto)));
    }

    [Fact]
    public void Filtro_EntradaQuieta_SalidaQuieta_YConvergeAlSalto()
    {
        var f = new FiltroTemblor(Cfg.Filtro);
        for (int i = 0; i < 100; i++) Assert.Equal((5.0, 5.0), f.Filtrar(i * 0.008, 5, 5));
        (double x, double y) r = default;
        for (int i = 100; i < 600; i++) r = f.Filtrar(i * 0.008, 50, 5);
        Assert.InRange(r.x, 49.9, 50.1);
    }

    [Fact]
    public void Guardia_BloqueaRebote_DejaPasarClicNormal_YCuentaDudosos()
    {
        var g = new GuardiaDeClics(Cfg.Guardia);
        Assert.True(g.AlApretar(0, 0.000));
        Assert.True(g.AlSoltar(0, 0.100));
        Assert.False(g.AlApretar(0, 0.150)); // rebote del temblor
        Assert.False(g.AlSoltar(0, 0.170));
        Assert.True(g.AlApretar(0, 0.600));  // vuelve a hacer clic: lo bloqueado quizás era real
        Assert.Equal(1, g.Bloqueados);
        Assert.Equal(1, g.Dudosos);
        Assert.True(g.AlSoltar(0, 0.700));
        Assert.True(g.AlApretar(1, 0.710)); // otro botón no se ve afectado
    }

    [Fact]
    public void Recalibrador_PasosDe5PorCiento_ConLimites_YNadaConPocosClics()
    {
        var r = Cfg.Recalibracion;
        var vibra = new MetricasDelDia(100, r.UmbralVibracionMm * 2, 0, 0, 0);
        var a = Recalibrador.Proponer(Cfg.Filtro, Cfg.Guardia, vibra, r);
        Assert.Equal(Cfg.Filtro.MinCorteHz * (1 - r.CambioMaximo), a.Filtro.MinCorteHz, 9);
        Assert.Single(a.Mensajes);

        var enElMinimo = Cfg.Filtro with { MinCorteHz = r.MinCorteHzMin };
        Assert.Equal(r.MinCorteHzMin, Recalibrador.Proponer(enElMinimo, Cfg.Guardia, vibra, r).Filtro.MinCorteHz);

        var pocos = Recalibrador.Proponer(Cfg.Filtro, Cfg.Guardia, vibra with { Clics = r.ClicsMinimos - 1 }, r);
        Assert.Equal(Cfg.Filtro, pocos.Filtro);
        Assert.Empty(pocos.Mensajes);

        var dudosos = Recalibrador.Proponer(Cfg.Filtro, Cfg.Guardia, new MetricasDelDia(100, 0, 0, 20, 10), r);
        Assert.True(dudosos.Guardia.ReboteMs < Cfg.Guardia.ReboteMs);
    }

    [Theory]
    [InlineData("\"radioMm\": 3", "\"radioMm\": 50")]
    [InlineData("\"margenArrastreWindowsPx\": 10", "\"margenArrastreWindowsPx\": 500")]
    [InlineData("\"guardarDias\": 2", "\"guardarDias\": 0")]
    public void Config_ValoresQuePuedenTrabarElMouse_SeRechazan(string bien, string mal)
    {
        var json = File.ReadAllText("predeterminado.json");
        Assert.Contains(bien, json);
        Assert.Throws<InvalidDataException>(() => Configuracion.Leer(json.Replace(bien, mal)));
    }

    [Fact]
    public void ClicFirme_FrenaElTemblorAlApretar_YSueltaAlArrastrar()
    {
        var f = new ClicFirme(14);
        Assert.False(f.AlMover(105, 100)); // sin apretar nunca frena
        f.AlApretar(100, 100);
        // Temblor: la mano oscila ±8 px a 6 Hz. Con la flecha frenada, cada evento llega como ancla + paso de la mano.
        double Mano(int i) => 8 * Math.Sin(2 * Math.PI * 6 * i / 125.0);
        for (int i = 1; i < 500; i++) Assert.True(f.AlMover(100 + Mano(i) - Mano(i - 1), 100)); // queda quieta
        f.AlApretar(100, 100);
        int frenados = 0;
        while (f.AlMover(101, 100)) frenados++; // arrastre lento a propósito: se suelta al pasar el radio
        Assert.Equal(14, frenados);
        Assert.False(f.AlMover(101, 100));
        f.AlApretar(100, 100); f.AlSoltar();
        Assert.False(f.AlMover(101, 100)); // al soltar deja de frenar
    }
}

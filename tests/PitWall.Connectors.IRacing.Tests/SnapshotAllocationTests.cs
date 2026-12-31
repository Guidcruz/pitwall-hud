using Microsoft.Extensions.Logging.Abstractions;
using PitWall.Connectors.IRacing.Sdk;
using PitWall.Connectors.IRacing.Session;
using PitWall.Core.Model;
using PitWall.Core.Tests;
using PitWall.Core.Tracking;
using Xunit.Abstractions;

namespace PitWall.Connectors.IRacing.Tests;

/// <summary>
/// Orçamento de alocação por quadro (regra 6, docs/01 §Desempenho). O snapshot é imutável e novo a cada quadro de
/// propósito; este teste mede quanto isso custa e falha se o custo crescer além do teto.
/// </summary>
public class SnapshotAllocationTests(ITestOutputHelper output)
{
    /// <summary>
    /// Teto em KB por quadro com 32 carros, decidido pelo Guilherme em 2026-11-14 (L.2, docs/decisoes.md): o medido,
    /// 5,383 KB (5.512 bytes, igual em Debug e Release; ~323 KB/s a 60 Hz), × 1,5, arredondado. Uma grade de 60 carros
    /// dá 9,5 KB; fica registrada no docs/01 §Desempenho, fora deste teste.
    /// </summary>
    private const double MaxKbPerFrame = 8;

    private const int Cars = 32;
    private const int PlayerCarIdx = 7;
    private const int WarmupFrames = 120;
    private const int MeasuredFrames = 600;

    [Fact]
    public void Connector_frame_with_32_cars_stays_within_allocation_budget()
    {
        // O contador cru só é exato sem a coleta concorrente (decisão 31 da auditoria de 27/11).
        AllocationProbe.EnsureExactCounter();
        var mem = new FakeSdkMemory(FakeSdkMemory.StandardVars(), SampleSessionInfo.Grid(Cars, PlayerCarIdx));
        mem.Set("PlayerCarIdx", PlayerCarIdx).Set("SessionState", 4).Set("SessionTime", 600).Set("SessionTimeRemain", 2100)
            .Set("FuelLevel", 61.4).Set("FuelLevelPct", 0.614).Set("FuelUsePerHour", 75).Set("Throttle", 0.8)
            .Set("Gear", 4).Set("Speed", 50).Set("Lap", 5).Set("LapCompleted", 4).Set("LapDistPct", 0.4)
            .Set("LapLastLapTime", 137.5).Set("LapBestLapTime", 136.9).Set("LapDeltaToBestLap", -0.2)
            .Set("LapDeltaToBestLap_OK", 1).Set("IsOnTrack", 1).Set("IsOnTrackCar", 1).Set("PitSvFlags", 0x1F)
            .Set("PitSvFuel", 40).Set("dcTractionControl", 3);
        for (var i = 1; i <= Cars; i++)
        {
            mem.Set("CarIdxPosition", i, i).Set("CarIdxClassPosition", i, i).Set("CarIdxLap", 5, i)
                .Set("CarIdxLapCompleted", 4, i).Set("CarIdxLapDistPct", 0.9 - i * 0.02, i).Set("CarIdxF2Time", i * 1.5, i)
                .Set("CarIdxEstTime", 60, i).Set("CarIdxLastLapTime", 137 + i * 0.1, i)
                .Set("CarIdxBestLapTime", 136 + i * 0.1, i).Set("CarIdxTrackSurface", 3, i).Set("CarIdxTireCompound", 0, i);
        }

        // O mesmo caminho do IRacingConnector.Run por quadro (sem o relógio e sem publicar).
        var reader = new SdkReader(mem);
        var cache = new SessionInfoCache(NullLogger.Instance);
        var builder = new SnapshotBuilder();
        var capturedAt = new DateTime(2026, 11, 14, 0, 0, 0, DateTimeKind.Utc);
        var tick = 0;
        RaceSnapshot? last = null;
        void Frame()
        {
            mem.Commit(++tick);
            reader.TryReadFrame();
            var session = cache.Get(reader, builder.ReadSessionNum(reader));
            last = builder.Build(reader, session, tick, capturedAt);
        }

        // Aquece: o primeiro quadro lê as variáveis, o YAML, monta a sessão e os pilotos; o resto acerta o JIT.
        for (var i = 0; i < WarmupFrames; i++)
            Frame();
        // Sem os carros o orçamento passaria de graça: confere antes e depois do trecho medido, fora dele.
        last!.Cars.Should().HaveCount(Cars, "a grade tem 32 carros fora o pace car");

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < MeasuredFrames; i++)
            Frame();
        var kbPerFrame = (GC.GetAllocatedBytesForCurrentThread() - before) / 1024.0 / MeasuredFrames;
        last!.Cars.Should().HaveCount(Cars);
        last!.Sequence.Should().Be(WarmupFrames + MeasuredFrames, "todo quadro medido montou um snapshot novo");

        output.WriteLine($"{kbPerFrame:0.000} KB por quadro ({Cars} carros, {MeasuredFrames} quadros); teto {MaxKbPerFrame} KB");
        kbPerFrame.Should().BeLessThanOrEqualTo(MaxKbPerFrame,
            $"o quadro alocou {kbPerFrame:0.00} KB e o teto é {MaxKbPerFrame} KB (regra 6, docs/01 §Desempenho)");
    }

    /// <summary>Volta de 30 s a 60 Hz: os 32 carros andam, cruzam os setores e a linha; o jogador grava o traçado.</summary>
    private const double LapSeconds = 30;

    private const double FrameSeconds = 1 / 60.0;

    /// <summary>
    /// O resto do quadro (L.29, decisão 5 da auditoria de 23/11): os acompanhamentos que o TelemetryService.OnSnapshot
    /// atualiza a cada snapshot, juntos no <see cref="SnapshotTrackers"/>, com os carros andando de verdade.
    /// </summary>
    [Fact]
    public void Trackers_on_every_frame_with_32_cars_stay_within_allocation_budget()
    {
        AllocationProbe.EnsureExactCounter();
        var mem = new FakeSdkMemory(FakeSdkMemory.StandardVars(), SampleSessionInfo.Grid(Cars, PlayerCarIdx));
        mem.Set("PlayerCarIdx", PlayerCarIdx).Set("SessionState", 4).Set("SessionTimeRemain", 2100)
            .Set("FuelLevel", 61.4).Set("FuelLevelPct", 0.614).Set("FuelUsePerHour", 75).Set("Throttle", 0.8)
            .Set("Gear", 4).Set("Speed", 50).Set("IsOnTrack", 1).Set("IsOnTrackCar", 1).Set("TrackTempCrew", 38)
            .Set("PitSvFlags", 0x1F).Set("PitSvFuel", 40);
        for (var i = 1; i <= Cars; i++)
            mem.Set("CarIdxPosition", i, i).Set("CarIdxClassPosition", i, i).Set("CarIdxTrackSurface", 3, i)
                .Set("CarIdxEstTime", 60, i).Set("CarIdxTireCompound", 0, i);

        var reader = new SdkReader(mem);
        var cache = new SessionInfoCache(NullLogger.Instance);
        var builder = new SnapshotBuilder();
        var capturedAt = new DateTime(2026, 11, 24, 0, 0, 0, DateTimeKind.Utc);
        var failures = new List<string>();
        var trackers = new SnapshotTrackers((name, ex) => failures.Add(name + ": " + ex.Message));
        // O mesmo, um acompanhamento por vez, só para o relatório de quem aloca.
        var each = new SnapshotTrackers();
        var eachBytes = new long[7];
        void UpdateEach(RaceSnapshot s, bool measure)
        {
            for (var k = 0; k < eachBytes.Length; k++)
            {
                var b = GC.GetAllocatedBytesForCurrentThread();
                switch (k)
                {
                    case 0: each.Race.Update(s); break;
                    case 1: each.Laps.Update(s); break;
                    case 2: each.Fuel.Update(s, each.Laps.Current); break;
                    case 3: each.Temp.Update(s); break;
                    case 4: each.Delta.Update(s); break;
                    case 5: each.Map.Update(s); break;
                    default: each.Sectors.Update(s); break;
                }
                if (measure)
                    eachBytes[k] += GC.GetAllocatedBytesForCurrentThread() - b;
            }
        }
        var tick = 0;
        RaceSnapshot Frame()
        {
            tick++;
            var time = 600 + tick * FrameSeconds;
            mem.Set("SessionTime", time);
            for (var i = 1; i <= Cars; i++)
            {
                // Cada carro 0,02 da volta atrás do anterior, todos no mesmo ritmo.
                var distance = time / LapSeconds - i * 0.02;
                var lap = (int)Math.Floor(distance);
                var pct = distance - lap;
                mem.Set("CarIdxLapDistPct", pct, i).Set("CarIdxLap", lap + 1, i).Set("CarIdxLapCompleted", lap, i)
                    .Set("CarIdxLastLapTime", LapSeconds, i).Set("CarIdxBestLapTime", LapSeconds, i)
                    .Set("CarIdxF2Time", i * LapSeconds * 0.02, i);
                if (i == PlayerCarIdx)
                {
                    // Uma volta em círculo de 1.500 m: a direção gira junto com a posição na volta.
                    mem.Set("LapDistPct", pct).Set("Lap", lap + 1).Set("LapCompleted", lap)
                        .Set("YawNorth", pct * 2 * Math.PI).Set("LapCurrentLapTime", pct * LapSeconds)
                        .Set("LapLastLapTime", LapSeconds).Set("LapBestLapTime", LapSeconds);
                }
            }
            mem.Commit(tick);
            reader.TryReadFrame();
            var session = cache.Get(reader, builder.ReadSessionNum(reader));
            return builder.Build(reader, session, tick, capturedAt);
        }

        // Aquece por duas voltas: o traçado fica pronto, os setores e as voltas já fecharam uma vez e o JIT acertou.
        var lapFrames = (int)(LapSeconds / FrameSeconds);
        for (var i = 0; i < 2 * lapFrames; i++)
        {
            var s = Frame();
            trackers.Update(s);
            UpdateEach(s, measure: false);
        }
        trackers.Map.Current.Should().NotBeNull("a primeira volta inteira do jogador grava o traçado");
        trackers.Sectors.Current.Last.Should().OnlyContain(v => v != null, "o jogador fechou os três setores");

        // Mede só os acompanhamentos (o snapshot tem o teste acima), numa volta inteira: as passagens nos setores e na
        // linha entram na conta.
        long trackerBytes = 0;
        for (var i = 0; i < lapFrames; i++)
        {
            var snapshot = Frame();
            var before = GC.GetAllocatedBytesForCurrentThread();
            trackers.Update(snapshot);
            trackerBytes += GC.GetAllocatedBytesForCurrentThread() - before;
            UpdateEach(snapshot, measure: true);
        }
        string[] names = ["Race", "Laps", "Fuel", "Temp", "Delta", "Map", "Sectors"];
        var perFrame = eachBytes.Select(b => b / (double)lapFrames).ToArray();
        for (var k = 0; k < names.Length; k++)
            output.WriteLine($"{names[k]}: {perFrame[k]:0.0} B por quadro");
        var bytesPerFrame = trackerBytes / (double)lapFrames;
        failures.Should().BeEmpty();

        output.WriteLine($"{bytesPerFrame:0.0} B por quadro nos acompanhamentos ({Cars} carros, {lapFrames} quadros); teto {MaxTrackerBytesPerFrame} B");
        bytesPerFrame.Should().BeLessThanOrEqualTo(MaxTrackerBytesPerFrame,
            $"os acompanhamentos alocaram {bytesPerFrame:0.0} B por quadro e o teto é {MaxTrackerBytesPerFrame} B (regra 6, docs/01 §Desempenho)");
        // Os dois da auditoria de 23/11 (C3): o traçado já gravado não aloca nada; os setores, só quando um fecha.
        perFrame[5].Should().Be(0, "o TrackMapTracker montava a chave da pista a cada quadro (616 B)");
        perFrame[6].Should().BeLessThanOrEqualTo(MaxSectorBytesPerFrame,
            "o SectorTimesTracker montava \"pista|configuração\" e um enumerador a cada quadro (113 B)");
    }

    /// <summary>
    /// Teto dos acompanhamentos por quadro (L.29, 2026-11-24): o medido nesta volta, 831,7 B (quase tudo a foto do
    /// RaceTracker, ~5 KB a 10 Hz, imutável de propósito), × 1,5, arredondado.
    /// </summary>
    private const double MaxTrackerBytesPerFrame = 1250;

    /// <summary>Setores: 0,8 B medido (a foto nova só quando um setor do jogador fecha ou um melhor cai), com folga.</summary>
    private const double MaxSectorBytesPerFrame = 8;
}

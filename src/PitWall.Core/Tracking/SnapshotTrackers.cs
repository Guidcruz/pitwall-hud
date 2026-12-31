using PitWall.Core.Calc;
using PitWall.Core.Model;

namespace PitWall.Core.Tracking;

/// <summary>
/// Os acompanhamentos que precisam ver todos os quadros da telemetria (OFF > 0,5 s, entradas no pit, passagens nos
/// setores), atualizados juntos a cada snapshot, na thread da telemetria. Um erro num deles não para os outros (o de
/// combustível segue mesmo se o do mapa falhar). Fora a corrida que termina, o traçado e um setor que fecha, nada aqui
/// aloca por quadro (regra 6; o teto está no SnapshotAllocationTests).
/// </summary>
public sealed class SnapshotTrackers
{
    private readonly Action<string, Exception> _failed;

    /// <param name="failed">Chamado com o nome do acompanhamento que falhou e o erro (a 60 Hz, se o erro se repetir).</param>
    public SnapshotTrackers(Action<string, Exception>? failed = null)
    {
        _failed = failed ?? ((_, _) => { });
    }

    /// <summary>Paradas, stint, pneus, status e posições ganhas de cada carro.</summary>
    public RaceTracker Race { get; } = new();

    /// <summary>Consumo e tempo de cada volta do jogador.</summary>
    public PlayerLapTracker Laps { get; } = new();

    /// <summary>Percebe o fim de cada corrida para o consumo salvo do planejador.</summary>
    public RaceFuelRecorder Fuel { get; } = new();

    /// <summary>Temperatura da pista a cada 30 s durante a sessão.</summary>
    public TrackTempTrendTracker Temp { get; } = new();

    /// <summary>Referências e setores do Delta.</summary>
    public LapDeltaTracker Delta { get; } = new();

    /// <summary>Traçado da pista: lido de data/track-maps ou gerado na primeira volta.</summary>
    public TrackMapTracker Map { get; } = new();

    public SectorTimesTracker Sectors { get; } = new();

    /// <summary>Atualiza todos com um quadro. Devolve a corrida que acabou de terminar (uma vez por corrida), ou nulo.</summary>
    public FinishedRace? Update(RaceSnapshot snapshot)
    {
        FinishedRace? finished = null;
        try { Race.Update(snapshot); } catch (Exception ex) { _failed(nameof(RaceTracker), ex); }
        try { Laps.Update(snapshot); } catch (Exception ex) { _failed(nameof(PlayerLapTracker), ex); }
        try { finished = Fuel.Update(snapshot, Laps.Current); } catch (Exception ex) { _failed(nameof(RaceFuelRecorder), ex); }
        try { Temp.Update(snapshot); } catch (Exception ex) { _failed(nameof(TrackTempTrendTracker), ex); }
        try { Delta.Update(snapshot); } catch (Exception ex) { _failed(nameof(LapDeltaTracker), ex); }
        try { Map.Update(snapshot); } catch (Exception ex) { _failed(nameof(TrackMapTracker), ex); }
        try { Sectors.Update(snapshot); } catch (Exception ex) { _failed(nameof(SectorTimesTracker), ex); }
        return finished;
    }
}

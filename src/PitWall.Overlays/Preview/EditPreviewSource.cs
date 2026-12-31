using PitWall.Core.Abstractions;
using PitWall.Core.Tracking;

namespace PitWall.Overlays.Preview;

/// <summary>
/// Fonte de um overlay sobre o jogo: os dados do jogo e, no modo edição, a cena de exemplo do overlay (a mesma da
/// prévia da tela de configuração), mesmo com o jogo aberto. Assim cada overlay aparece no tamanho que terá numa
/// corrida: no treino, o Combustível ao vivo é menor e parecia caber em cima do Relative (corrida de 2026-10-09).
/// Uma por overlay; lida na thread da interface.
/// </summary>
public sealed class EditPreviewSource(ITelemetrySource live, Func<bool> isEditMode, Func<PreviewScene> scene) : ITelemetrySource
{
    private PreviewSource? _preview;

    private ITelemetrySource Active
    {
        get
        {
            if (!isEditMode())
            {
                _preview = null;
                return live;
            }
            // Cena nova a cada vez que o modo edição abre (com o seu nome atual da introdução).
            return _preview ??= new PreviewSource(scene());
        }
    }

    public ITelemetryConnector Current => Active.Current;
    public TrackingSnapshot Tracking => Active.Tracking;
    public LapHistory PlayerLaps => Active.PlayerLaps;
    public TempTrend? TrackTempTrend => Active.TrackTempTrend;
    public double? FuelPerLapEstimate => Active.FuelPerLapEstimate;
    public DeltaReferenceTimes DeltaReferenceTimes => Active.DeltaReferenceTimes;
    public DeltaSectors DeltaSectors => Active.DeltaSectors;
    public TrackMap? TrackMap => Active.TrackMap;
    public SectorTimes SectorTimes => Active.SectorTimes;
}

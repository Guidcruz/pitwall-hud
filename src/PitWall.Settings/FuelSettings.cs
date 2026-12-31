using PitWall.Core.Calc;

namespace PitWall.Settings;

public enum FuelLayout { Full, Compact }

/// <summary>Onde a estratégia aparece em relação ao overlay.</summary>
public enum StrategyPlacement { Side, Below }

/// <summary>
/// Itens exibidos (docs/04 §3 · Opções). Padrão (decisão de 2026-11-15, PAD-FUEL-1): a grade
/// fica com 4 blocos (voltas no tanque, média, última volta, voltas restantes); "Paradas" já está na linha da janela e
/// "Esticar o stint" nasce desligado. Perfil salvo mantém os seus itens.
/// </summary>
public sealed record FuelItems
{
    public bool Bar { get; init; } = true;
    public bool LapsInTank { get; init; } = true;
    public bool Average { get; init; } = true;
    public bool LastLap { get; init; } = true;
    public bool LapsRemaining { get; init; } = true;
    public bool Stops { get; init; }
    public bool Add { get; init; } = true;
    public bool Window { get; init; } = true;
    public bool PositionAfterPit { get; init; } = true;

    /// <summary>
    /// "Mostrar a conta" da posição após o pit: o selo "cruzado com o Standings" e as linhas da perda (pit lane +
    /// combustível + pneus) e sem pneus. Desligado no padrão (decisão de 2026-11-16, PAD-FUEL-2: a caixa fica com "Volta
    /// em P9 (−3) da classe"); ligado no Completo e, pela migração da versão 4, num perfil salvo antes da opção, que já
    /// mostrava a conta.
    /// </summary>
    public bool PitMath { get; init; }
    public bool Stretch { get; init; }
    public bool Strategy { get; init; } = true;
}

/// <summary>Configuração do Combustível (docs/04 §3), guardada no perfil. Padrões do mockup Fuel.dc.html.</summary>
public sealed record FuelSettings
{
    public FuelItems Items { get; init; } = new();

    // Cálculo
    /// <summary>Média das últimas N voltas válidas (3, 5, 10; 0 = corrida toda).</summary>
    public int AverageLaps { get; init; } = 5;
    /// <summary>Margem de segurança em voltas (½, 1, 2).</summary>
    public double MarginLaps { get; init; } = 1;
    public PitServiceMode ServiceMode { get; init; } = PitServiceMode.Sequential;
    /// <summary>Parada obrigatória por série (id da série → ligada).</summary>
    public Dictionary<long, bool> MandatoryStopBySeries { get; init; } = new();
    public bool IgnoreAtypicalLaps { get; init; } = true;

    // Estratégia
    /// <summary>Some em corridas que dão sem parada (volta com parada obrigatória ou se o consumo subir).</summary>
    public bool HideStrategyWithoutStop { get; init; } = true;
    public bool StrategyEarly { get; init; } = true;
    public bool StrategyLate { get; init; } = true;
    public bool StrategySave { get; init; } = true;
    /// <summary>
    /// Abaixo por padrão: ao lado, o overlay fica 260 px mais largo e, na posição padrão (ao lado do Relative), cobre o
    /// Relative numa tela 1080p.
    /// </summary>
    public StrategyPlacement StrategyPlacement { get; init; } = StrategyPlacement.Below;
    /// <summary>Quanto poupar na comparação, em L/v (0,10, 0,15, 0,20).</summary>
    public double SaveLitersPerLap { get; init; } = 0.15;

    // Alertas
    /// <summary>Aviso quando sobram até tantas voltas no tanque (2, 3, 5).</summary>
    public int WarnLapsInTank { get; init; } = 3;
    public bool RedBar { get; init; } = true;
    public bool BoxBanner { get; init; } = true;
    public bool Sound { get; init; }

    // Aparência
    public FuelLayout Layout { get; init; } = FuelLayout.Full;
    public int RefreshHz { get; init; } = 5;

    // Planejador pré-corrida
    /// <summary>Ao fim de cada corrida, atualiza o consumo salvo daquela combinação de carro e pista.</summary>
    public bool SaveConsumption { get; init; } = true;
    /// <summary>Mostra o planejador no grid e na volta de apresentação.</summary>
    public bool ShowPlanner { get; init; } = true;

    public bool MandatoryStopFor(long seriesId) =>
        MandatoryStopBySeries.TryGetValue(seriesId, out var on) && on;
}

namespace PitWall.Settings;

public enum SessionLayout { Vertical, Horizontal }

/// <summary>Para onde a seta do vento aponta: em relação ao seu carro ou ao norte (docs/05 §5.14).</summary>
public enum WindReference { Car, North }

/// <summary>
/// Itens do Sessão e clima (docs/04 §5). Padrão (decisão de 2026-11-15, PAD-SES-1): o Sessão responde "como está a
/// pista": pista no cabeçalho, temperaturas com a tendência, vento e condição. O tipo de sessão e o SOF ficam no
/// Standings, o tempo restante no Relative. Perfil salvo mantém os seus itens.
/// </summary>
public sealed record SessionItems
{
    public bool Track { get; init; } = true;
    public bool SessionType { get; init; }
    public bool TimeRemaining { get; init; }
    public bool LapsRemaining { get; init; }
    public bool Temperatures { get; init; } = true;
    public bool Trend { get; init; } = true;
    public bool Wind { get; init; } = true;
    public bool Wetness { get; init; } = true;
    public bool Humidity { get; init; }
    public bool Sof { get; init; }
    public bool TimeOfDay { get; init; }
}

/// <summary>Configuração do Sessão e clima, guardada no perfil.</summary>
public sealed record SessionSettings
{
    public SessionItems Items { get; init; } = new();
    public SessionLayout Layout { get; init; } = SessionLayout.Vertical;
    public WindReference Wind { get; init; } = WindReference.Car;
}

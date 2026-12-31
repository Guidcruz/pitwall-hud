namespace PitWall.Settings;

public enum InputsLayout { Both, Bars, Trace }

/// <summary>Formato do volante: o do carro (pelo nome) ou um fixo.</summary>
public enum WheelStyle { Auto, Round, Formula, Prototype }

public enum WheelSize { Small, Large }

public enum LineThickness { Thin, Normal, Thick }

/// <summary>Itens do Inputs (docs/04 §4). Padrões do mockup Inputs.dc.html.</summary>
public sealed record InputsItems
{
    public bool Throttle { get; init; } = true;
    public bool Brake { get; init; } = true;
    public bool Clutch { get; init; }
    public bool Steering { get; init; } = true;
    public bool Trace { get; init; } = true;
    public bool Gear { get; init; } = true;
    public bool Speed { get; init; } = true;

    /// <summary>
    /// Pílulas de ABS (acende quando age) e do nível de TC (a regulagem, não a atuação, que o jogo não informa:
    /// "TC 3" em cor neutra, ou apagado com um X sem TC ou com ele desligado).
    /// </summary>
    public bool Abs { get; init; } = true;

    /// <summary>Ângulo do volante em graus, embaixo do desenho.</summary>
    public bool SteeringDegrees { get; init; }

    /// <summary>
    /// Barra fina de RPM acima da marcha, que muda de cor perto da troca (docs/04 §4). Ligada no padrão (decisão de
    /// 2026-11-15): só aparece quando o jogo informa as luzes de troca do carro. Perfil salvo sem o campo abre ligado.
    /// </summary>
    public bool RpmBar { get; init; } = true;
}

/// <summary>Configuração do Inputs, guardada no perfil.</summary>
public sealed record InputsSettings
{
    public InputsItems Items { get; init; } = new();
    public InputsLayout Layout { get; init; } = InputsLayout.Both;

    /// <summary>Segundos no gráfico de histórico (3, 5, 10).</summary>
    public int TraceSeconds { get; init; } = 5;

    public LineThickness Line { get; init; } = LineThickness.Normal;
    /// <summary>
    /// % nas barras: desligado no padrão (decisão de 2026-11-15, PAD-INP-1), menos texto mudando a 60 Hz; a barra já diz
    /// quanto. Perfil salvo mantém o que tem.
    /// </summary>
    public bool ShowPercent { get; init; }

    /// <summary>Atualização da tela: 30 ou 60 Hz.</summary>
    public int RefreshHz { get; init; } = 60;

    /// <summary>Formato do volante (Automático = pelo carro, docs/04 §4).</summary>
    public WheelStyle Wheel { get; init; } = WheelStyle.Auto;

    public WheelSize WheelSize { get; init; } = WheelSize.Small;

    /// <summary>
    /// Separados: gráfico, pedais e volante (com marcha, velocidade, ABS e TC) viram janelas que se posicionam uma a
    /// uma no modo edição (<see cref="OverlayIds.InputsParts"/>).
    /// </summary>
    public bool Separate { get; init; }

    private bool AnyPedal() => Items.Throttle || Items.Brake || Items.Clutch;

    /// <summary>O gráfico de histórico aparece (métodos, não propriedades: não vão para o JSON).</summary>
    public bool ShowsTrace() => Layout != InputsLayout.Bars && Items.Trace && AnyPedal();

    public bool ShowsBars() => Layout != InputsLayout.Trace && AnyPedal();

    /// <summary>A coluna do volante, barra de RPM, marcha, velocidade, ABS e TC.</summary>
    public bool ShowsWheelColumn() => Items.Steering || Items.RpmBar || Items.Gear || Items.Speed || Items.Abs;

    /// <summary>A parte tem algo para mostrar (sem nada, a janela dela não aparece nem no modo edição).</summary>
    public bool ShowsPart(string partId) => partId switch
    {
        OverlayIds.InputsTrace => ShowsTrace(),
        OverlayIds.InputsPedals => ShowsBars(),
        OverlayIds.InputsWheel => ShowsWheelColumn(),
        _ => false,
    };
}

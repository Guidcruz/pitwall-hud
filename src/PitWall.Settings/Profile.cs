using System.Text.Json.Serialization;
using PitWall.Core.Rules;

namespace PitWall.Settings;

/// <summary>Identificadores dos 9 overlays (docs/00).</summary>
public static class OverlayIds
{
    public const string Standings = "standings";
    public const string Relative = "relative";
    public const string Inputs = "inputs";
    public const string Fuel = "fuel";
    public const string Session = "session";
    public const string Delta = "delta";
    public const string Radar = "radar";
    public const string Map = "map";
    public const string Sectors = "sectors";

    /// <summary>Na ordem dos atalhos Ctrl+Shift+1…9.</summary>
    public static readonly IReadOnlyList<string> All = [Standings, Relative, Inputs, Fuel, Session, Delta, Radar, Map, Sectors];

    public const string InputsTrace = "inputs.trace";
    public const string InputsPedals = "inputs.pedals";
    public const string InputsWheel = "inputs.wheel";

    /// <summary>
    /// Partes do Inputs separado (docs/04 §4): cada uma é uma janela com posição e escala próprias no perfil; ligam,
    /// desligam e seguem o "Mostrar em" do Inputs. Não têm cartão nem atalho.
    /// </summary>
    public static readonly IReadOnlyList<string> InputsParts = [InputsTrace, InputsPedals, InputsWheel];

    /// <summary>Tudo que tem posição no perfil: os 9 overlays e as partes do Inputs.</summary>
    public static readonly IReadOnlyList<string> WithParts = [.. All, .. InputsParts];
}

/// <summary>
/// Perfil (profiles\&lt;nome&gt;.json, docs/01 §Persistência): layout e configuração de cada overlay, regras
/// automáticas e atalhos.
/// </summary>
public sealed record Profile
{
    public const int CurrentSchemaVersion = 5;
    public const string DefaultName = "Padrão";

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;
    public string Name { get; init; } = DefaultName;
    public Dictionary<string, OverlayConfig> Overlays { get; init; } = new();

    /// <summary>Regras automáticas de visibilidade (Overlays › Regras automáticas).</summary>
    [JsonConverter(typeof(VisibilitySettingsJsonConverter))]
    public VisibilitySettings Rules { get; init; } = new();

    public HotkeySettings Hotkeys { get; init; } = new();

    /// <summary>Última vez que o perfil foi ativado (para "usado há 3 dias").</summary>
    public DateTime? LastUsedUtc { get; init; }

    /// <summary>Troca automática por carro (Etapa 9): modelos de carro que ativam este perfil.</summary>
    public IReadOnlyList<string> AutoSwitchCars { get; init; } = [];

    /// <summary>
    /// Conjunto com que o perfil nasceu (introdução, L.16): diz para onde o "Restaurar padrão" volta
    /// (<see cref="PackDefaults"/>). Nulo num perfil salvo antes da L.16 ou criado sem a introdução: os padrões de
    /// fábrica, como o Mínimo e o Essencial. Um perfil novo do "+ Novo perfil" copia o do ativo.
    /// </summary>
    public OverlayPack? Pack { get; init; }

    /// <summary>Quantos overlays estão ligados.</summary>
    public int EnabledCount => OverlayIds.All.Count(id => Overlay(id).Enabled);

    /// <summary>Configuração própria do Standings (colunas, formatos, informações).</summary>
    public StandingsSettings Standings { get; init; } = new();

    /// <summary>Configuração própria do Relative (iR/Lic seguem o Standings).</summary>
    public RelativeSettings Relative { get; init; } = new();

    /// <summary>Configuração própria do Combustível.</summary>
    public FuelSettings Fuel { get; init; } = new();

    public InputsSettings Inputs { get; init; } = new();

    public SessionSettings Session { get; init; } = new();

    public DeltaSettings Delta { get; init; } = new();

    public RadarSettings Radar { get; init; } = new();

    public TrackMapSettings Map { get; init; } = new();

    /// <summary>Configuração própria do Setores (docs/04 §9).</summary>
    public SectorsSettings Sectors { get; init; } = new();

    /// <summary>Configuração do overlay, criando a padrão se ainda não existir.</summary>
    public OverlayConfig Overlay(string id) =>
        Overlays.TryGetValue(id, out var config) ? config : OverlayConfig.Default(id);

    public Profile With(string id, OverlayConfig config)
    {
        var overlays = new Dictionary<string, OverlayConfig>(Overlays) { [id] = config };
        return this with { Overlays = overlays };
    }

    /// <summary>Primeiro uso: só o Standings ligado (a introdução da Etapa 8 escolhe o conjunto).</summary>
    /// <param name="scale">
    /// Escala com que os overlays e as partes do Inputs nascem: a do monitor principal num perfil criado do zero
    /// (<see cref="Core.Calc.InitialOverlayScale"/>, docs/05 §5.23); 1,0 quando não se sabe o monitor.
    /// </param>
    public static Profile CreateDefault(string name = DefaultName, double scale = 1.0) => new()
    {
        Name = name,
        // As partes do Inputs só entram com outra escala: sem elas, uma parte nasce com o padrão (100 %).
        Overlays = (scale == 1.0 ? OverlayIds.All : OverlayIds.WithParts)
            .ToDictionary(id => id, id => OverlayConfig.Default(id) with { Scale = scale }),
    };

    /// <summary>
    /// A escala inicial trocada num perfil que acabou de nascer (a introdução da primeira abertura, quando a pessoa
    /// escolhe outra tela dos overlays, L.20): todos os overlays e as partes do Inputs separado na escala nova, como o
    /// <see cref="CreateDefault"/> faria. O resto do perfil fica como está.
    /// </summary>
    public Profile WithInitialScale(double scale)
    {
        var overlays = new Dictionary<string, OverlayConfig>(Overlays);
        foreach (var id in OverlayIds.WithParts)
        {
            if (overlays.TryGetValue(id, out var config))
                overlays[id] = config with { Scale = scale };
            else if (scale != 1.0)
                overlays[id] = OverlayConfig.Default(id) with { Scale = scale };
        }
        return this with { Overlays = overlays };
    }
}

/// <param name="ShowIn">
/// "Mostrar em": as sessões marcadas, gravadas pelos nomes ("Practice, Qualify, Race"); os valores de antes da versão 5
/// são lidos pelo <see cref="ShowInJsonConverter"/>.
/// </param>
/// <param name="OpacityOverride">Opacidade própria ("Ajustar só neste overlay"); nulo = usa a geral.</param>
/// <param name="Placement">Onde fica na tela; nulo = posição padrão.</param>
public sealed record OverlayConfig(
    bool Enabled,
    [property: JsonConverter(typeof(ShowInJsonConverter))] ShowIn ShowIn,
    double Scale,
    double? OpacityOverride,
    OverlayPlacement? Placement)
{
    /// <summary>
    /// Padrão de perfil novo: só o Standings ligado; o "Mostrar em" com as três marcações nos 9 overlays desde a L.19
    /// (decisão de 2026-11-17; o Standings era "Quali e corrida"). O "Aparecer" do Radar fica no
    /// <see cref="RadarSettings.Appear"/>. Perfil salvo mantém o que tem (convertido pelo <see cref="SettingsMigrator"/>).
    /// </summary>
    public static OverlayConfig Default(string id) =>
        new(id == OverlayIds.Standings, ShowIn.All, 1.0, null, null);
}

/// <summary>
/// Posição relativa ao monitor (docs/11 §Monitores): nome e retângulo do monitor + fração da área útil, e o
/// identificador estável do monitor (caminho do dispositivo), que não muda quando o Windows renumera os monitores. Se
/// o monitor sumir, vai para o principal na mesma posição relativa.
/// </summary>
/// <param name="MonitorId">Nulo nos perfis gravados antes de 2026-10-23 e quando o Windows não informa.</param>
public sealed record OverlayPlacement(
    string MonitorDevice,
    int MonitorX,
    int MonitorY,
    int MonitorWidth,
    int MonitorHeight,
    double RelX,
    double RelY,
    string? MonitorId = null);

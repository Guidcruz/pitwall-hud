using System.Text.Json.Serialization;
using PitWall.Core.Rules;

namespace PitWall.Settings;

public enum RadarStyle { TopView, SideBars }

public enum RadarSize { Small, Medium, Large }

/// <summary>
/// Configuração do Radar (docs/04 §7), guardada no perfil. O "Aparecer" (<see cref="Appear"/>) vale dentro das sessões
/// marcadas no "Mostrar em" do overlay; o padrão de perfil novo é "com carro chegando" (L.16).
/// </summary>
public sealed record RadarSettings
{
    /// <summary>"Distância" padrão do "com carro chegando": 3 carros (15 m).</summary>
    public const int DefaultApproachCars = 3;

    /// <summary>As escolhas da "Distância": 2, 3 ou 5 carros (10, 15 e 25 m, docs/05 §5.16).</summary>
    public static readonly IReadOnlyList<int> ApproachCarChoices = [2, 3, 5];

    public RadarStyle Style { get; init; } = RadarStyle.TopView;

    /// <summary>
    /// "Aparecer": sempre, com carro ao lado ou com carro chegando, nas sessões marcadas no "Mostrar em" (L.19). Até a
    /// versão 4 do perfil era o próprio "Mostrar em" do Radar; o <see cref="SettingsMigrator"/> traz o modo para cá.
    /// </summary>
    public RadarAppear Appear { get; init; } = RadarAppear.CarsApproaching;

    /// <summary>
    /// "Com carro chegando": a quantos carros de distância (2, 3 ou 5) o radar aparece. Perfil salvo sem o campo abre
    /// com 3 e continua no "Aparecer" que tinha.
    /// </summary>
    public int ApproachCars { get; init; } = DefaultApproachCars;

    /// <summary>Um valor fora das escolhas (arquivo editado à mão) vale como o padrão.</summary>
    [JsonIgnore]
    public int ApproachCarsOrDefault => ApproachCarChoices.Contains(ApproachCars) ? ApproachCars : DefaultApproachCars;
    public RadarSize Size { get; init; } = RadarSize.Medium;
    /// <summary>Visão de cima: faixas nas laterais que acendem com carro ao lado.</summary>
    public bool SideZones { get; init; } = true;

    // Desligados no padrão (decisão de 2026-11-15, PAD-RAD-1/2/3): o radar responde só "tem carro ao lado?", e as
    // zonas laterais já dizem de que lado. Perfil salvo mantém o que tem.
    public bool WarningText { get; init; }
    public bool ClassColors { get; init; }
    public bool FasterCarBehind { get; init; }

    public bool Sound { get; init; }
}

using PitWall.Core.Calc;
using PitWall.Settings;

namespace PitWall.Overlays.Radar;

/// <summary>
/// Medidas do Radar "redondo esfumado" (docs/04 §7; prévia aprovada pelo Guilherme em 2026-11-15), numa caixa de
/// 132×132 unidades com o círculo de raio 66 no centro: você fixo no centro, os carros ao lado nas colunas a 22
/// unidades para cada lado e os que chegam na sua coluna. Do centro à borda cabem <see cref="Core.Calc.Radar.ViewMeters"/>
/// (cerca de 14 m); quem está além fica preso na borda.
/// </summary>
public static class RadarLayout
{
    /// <summary>Lado da caixa, em unidades do desenho.</summary>
    public const double Box = 132;

    public const double Radius = Box / 2;
    public const double Center = Box / 2;

    /// <summary>A forma de carro: largura e comprimento (a frente afilada passa 1 unidade do comprimento).</summary>
    public const double CarWidth = 10;
    public const double CarLength = 19;

    /// <summary>Distância entre a sua coluna e a do carro ao lado.</summary>
    public const double Lane = 22;

    /// <summary>Unidades do desenho por metro de pista: o raio vale <see cref="Core.Calc.Radar.ViewMeters"/>.</summary>
    public const double UnitsPerMeter = Radius / Core.Calc.Radar.ViewMeters;

    /// <summary>
    /// Até onde vai o centro de um carro chegando: a ponta (metade do comprimento, mais 1 da frente afilada e 1 do
    /// contorno) encosta na borda por dentro, para ele aparecer inteiro.
    /// </summary>
    public const double ApproachLimit = Radius - CarLength / 2 - 2;

    /// <summary>Diâmetro do círculo, em pixels a 100 %: P 128, M 160, G 200 (a janela tem o tamanho dele).</summary>
    public static double Diameter(RadarSize size) => size switch
    {
        RadarSize.Small => 128,
        RadarSize.Large => 200,
        _ => 160,
    };

    /// <summary>Centro da coluna do carro: a sua (nenhum lado) ou a do lado.</summary>
    public static double LaneX(RadarSide side) => side switch
    {
        RadarSide.Left => Center - Lane,
        RadarSide.Right => Center + Lane,
        _ => Center,
    };

    /// <summary>
    /// Centro do carro na vertical (à frente para cima). O carro ao lado desliza até a borda e é cortado pelo círculo;
    /// o que chega para em <see cref="ApproachLimit"/>, inteiro.
    /// </summary>
    public static double CarY(double offsetMeters, RadarSide side)
    {
        var limit = side == RadarSide.None ? ApproachLimit : Radius;
        return Center - Math.Clamp(offsetMeters * UnitsPerMeter, -limit, limit);
    }
}

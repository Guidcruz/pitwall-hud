namespace PitWall.Settings;

/// <summary>De quem é o tempo roxo: o melhor da sua classe ou o da sessão inteira.</summary>
public enum SectorsCompare { Class, Session }

/// <summary>O que as linhas mostram: o tempo de cada setor ou a diferença para o roxo.</summary>
public enum SectorsValues { Times, Differences }

/// <summary>Vertical (como no jogo): um setor por linha e uma coluna por volta. Horizontal: um setor por coluna.</summary>
public enum SectorsLayout { Vertical, Horizontal }

/// <summary>Linhas e itens do Setores (docs/04 §9).</summary>
public sealed record SectorsItems
{
    /// <summary>Volta atual: setores já fechados e o tempo do setor em curso.</summary>
    public bool Current { get; init; } = true;

    public bool Last { get; init; } = true;

    /// <summary>O seu melhor de cada setor na sessão.</summary>
    public bool Best { get; init; } = true;

    /// <summary>O melhor de cada setor na classe (ou na sessão), de qualquer piloto.</summary>
    public bool Fastest { get; init; } = true;

    /// <summary>Coluna com o tempo da volta inteira.</summary>
    public bool LapColumn { get; init; } = true;

    /// <summary>Volta ideal: a soma dos seus melhores setores.</summary>
    public bool Ideal { get; init; } = true;
}

/// <summary>Configuração do Setores, guardada no perfil.</summary>
public sealed record SectorsSettings
{
    public SectorsItems Items { get; init; } = new();
    public SectorsCompare Compare { get; init; } = SectorsCompare.Class;
    public SectorsValues Values { get; init; } = SectorsValues.Times;
    public SectorsLayout Layout { get; init; } = SectorsLayout.Vertical;
}

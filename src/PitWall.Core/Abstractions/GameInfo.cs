namespace PitWall.Core.Abstractions;

/// <summary>Um jogo suportado, para a introdução (docs/03 §7, passo 3): nome e se parece instalado neste PC.</summary>
public sealed record GameInfo(string GameId, string Name, bool Installed);

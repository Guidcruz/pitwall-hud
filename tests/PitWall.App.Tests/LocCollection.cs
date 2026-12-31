namespace PitWall.App.Tests;

/// <summary>
/// O idioma do app é um só (<c>Loc.Instance</c>): os testes que trocam o idioma ou leem textos ficam nesta coleção e não
/// rodam ao mesmo tempo.
/// </summary>
[CollectionDefinition("Loc")]
public class LocCollection
{
}

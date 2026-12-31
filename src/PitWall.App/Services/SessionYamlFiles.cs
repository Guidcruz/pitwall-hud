using System.IO;
using PitWall.Core.Model;

namespace PitWall.App.Services;

/// <summary>
/// Decide quando gravar o YAML da sessão ao lado de uma gravação (<c>.sessionN.yaml</c>): a cada
/// <see cref="SessionInfo"/> novo, comparado por referência. O conector mantém a mesma instância enquanto o que o app
/// usa do YAML não muda e dá uma nova quando muda o conteúdo ou a sessão (treino → quali → corrida). Pela
/// <see cref="SessionInfo.Version"/> não dá: ela é a do YAML que deu a sessão, e numa troca de sessão sem mudança no
/// recorte ela fica a mesma (docs/01 §Desempenho).
/// </summary>
public sealed class SessionYamlFiles
{
    private SessionInfo? _saved;

    /// <summary>Gravação nova: a primeira sessão que chegar é gravada.</summary>
    public void Reset() => _saved = null;

    /// <summary>O arquivo a gravar para <paramref name="session"/>, ou nulo se essa sessão já foi gravada.</summary>
    public string? PathFor(string recordingPath, SessionInfo session)
    {
        if (ReferenceEquals(session, _saved))
            return null;
        _saved = session;
        return Path.ChangeExtension(recordingPath, null) + $".session{session.SessionNum}.yaml";
    }
}

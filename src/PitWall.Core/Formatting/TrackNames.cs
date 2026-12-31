using PitWall.Core.Model;

namespace PitWall.Core.Formatting;

/// <summary>
/// O nome da pista com a configuração, num lugar só (auditoria de 2026-11-23, C13; antes, a mesma junção estava em sete
/// lugares, uns com <see cref="string.IsNullOrEmpty"/> e outros com <see cref="string.IsNullOrWhiteSpace"/>). Sem
/// configuração (nula, vazia ou só espaços), só o nome da pista.
/// </summary>
public static class TrackNames
{
    /// <summary>Para mostrar: "Interlagos · Grand Prix" (barra de informações, Sessão, Mapa e diagnóstico).</summary>
    public static string Display(SessionInfo session) =>
        HasConfig(session) ? $"{session.TrackName} · {session.TrackConfig}" : session.TrackName;

    /// <summary>
    /// O nome inteiro, com espaço: "Interlagos Grand Prix". É a base da chave do traçado (<see cref="Tracking.TrackMap.KeyFor"/>,
    /// e por ela a do consumo salvo) e o nome da pista na lista "Consumo salvo" e no cartão do planejador.
    /// </summary>
    public static string Full(SessionInfo session) =>
        HasConfig(session) ? session.TrackName + " " + session.TrackConfig : session.TrackName;

    private static bool HasConfig(SessionInfo session) => !string.IsNullOrWhiteSpace(session.TrackConfig);
}

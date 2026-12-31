using PitWall.Core.Model;

namespace PitWall.Core.Calc;

/// <summary>
/// O que as tabelas (Standings e Relative) mostram conforme a sessão, por cima das colunas que a pessoa ligou
/// (docs/04 §1 e §2, docs/11 §Tipos de sessão). Não muda as configurações salvas: só o que aparece, e volta sozinho
/// quando a sessão muda (da classificação para a corrida, por exemplo). Quase tudo tira colunas; a melhor volta
/// (<see cref="BestLap"/>) é a que põe.
/// </summary>
/// <param name="RaceSession">
/// Corrida (ou sessão ainda desconhecida): posições ganhas, ±iR, intervalo, pit/paradas e as cores por volta do
/// Relative valem. Em treino, classificação e warmup, não.
/// </param>
/// <param name="HasRating">Alguém na sessão tem iRating ou licença (contra a IA, ninguém tem).</param>
public readonly record struct TableSessionRules(bool RaceSession, bool HasRating)
{
    /// <summary>Tudo o que a pessoa ligou aparece (corrida com rating; prévias e testes).</summary>
    public static TableSessionRules All => new(true, true);

    /// <summary>Posições ganhas (▲2): só em corrida.</summary>
    public bool ShowPositionsGained => RaceSession;

    /// <summary>Intervalo para o carro da frente: só em corrida.</summary>
    public bool ShowInterval => RaceSession;

    /// <summary>Pit / paradas: só em corrida.</summary>
    public bool ShowPitStops => RaceSession;

    /// <summary>Bloco Lic · iR · ±iR: some quando ninguém tem rating.</summary>
    public bool ShowRating => HasRating;

    /// <summary>±iR (coluna própria ou o selo da pílula): só em corrida e com rating.</summary>
    public bool ShowIRatingDelta => RaceSession && HasRating;

    /// <summary>Cores por volta do Relative (vermelho voltas à frente, azul voltas atrás): só em corrida.</summary>
    public bool LapColors => RaceSession;

    /// <summary>
    /// Melhor volta do Standings: a regra que <b>põe</b> uma coluna (decisão do Guilherme de 2026-11-16, L.18). Em
    /// treino, classificação e warmup a tabela ordena pela melhor volta, e ela aparece sozinha no lugar das colunas de
    /// corrida que saem; na corrida (e em sessão desconhecida) fica a escolha da pessoa. Só liga: a escolha salva não muda.
    /// </summary>
    /// <param name="chosen">A coluna "Melhor volta" ligada na configuração.</param>
    /// <param name="outsideRace">A opção "Mostrar a melhor volta em treino e quali" (ligada no padrão).</param>
    public bool BestLap(bool chosen, bool outsideRace) => chosen || (outsideRace && !RaceSession);

    /// <summary>Regras da sessão. Percorre os pilotos sem alocar; quem chama guarda o resultado por SessionInfo.</summary>
    public static TableSessionRules For(SessionInfo session) => new(IsRace(session.Kind), AnyRated(session.Drivers));

    /// <summary>Treino, classificação e warmup não são corrida; desconhecida conta como corrida (mostra tudo).</summary>
    public static bool IsRace(SessionKind kind) => kind is not (SessionKind.Practice or SessionKind.Qualify or SessionKind.Warmup);

    /// <summary>
    /// Alguém tem iRating ou licença. Sem pilotos (sessão ainda não lida), conta como sim: nada some antes de saber.
    /// O conector já deixa nulos o iRating e a licença de preenchimento do jogo (IA e sessão de teste).
    /// </summary>
    public static bool AnyRated(IReadOnlyList<Driver> drivers)
    {
        if (drivers.Count == 0)
            return true;
        for (var i = 0; i < drivers.Count; i++)
        {
            if (drivers[i].IRating is not null || drivers[i].License is not null)
                return true;
        }
        return false;
    }
}

/// <summary>
/// As <see cref="TableSessionRules"/> da sessão atual, refeitas só quando o SessionInfo muda (o conector reaproveita a
/// mesma instância até o jogo mudar alguma coisa). Standings e Relative chamam a cada atualização da tabela; o layout
/// só é refeito quando <see cref="Current"/> muda (regra 6).
/// </summary>
public sealed class TableSessionRulesCache
{
    private SessionInfo? _session;

    public TableSessionRules Current { get; private set; } = TableSessionRules.All;

    /// <summary>Sem snapshot (nulo), fica com as regras de antes.</summary>
    public TableSessionRules Update(SessionInfo? session)
    {
        if (session is not null && !ReferenceEquals(session, _session))
        {
            _session = session;
            Current = TableSessionRules.For(session);
        }
        return Current;
    }
}

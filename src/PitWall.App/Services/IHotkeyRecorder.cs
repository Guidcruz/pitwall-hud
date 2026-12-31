namespace PitWall.App.Services;

/// <summary>
/// O que a lista de "Atalhos globais" usa dos atalhos do app: suspender enquanto uma tecla é regravada e saber quais
/// atalhos outro programa já usa. O <see cref="HotkeyBinder"/> registra os atalhos de verdade; nos testes, um falso.
/// </summary>
public interface IHotkeyRecorder
{
    /// <summary>Ações cujo atalho outro programa já usa (docs/11 §Atalhos).</summary>
    IReadOnlySet<string> Failed { get; }

    event EventHandler? Changed;

    void Suspend();

    void Resume();
}

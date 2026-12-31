using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PitWall.App.Services;

namespace PitWall.App;

/// <summary>
/// As faixas de gravação no topo da janela principal (L.29, docs/03 §Estrutura geral), sem caixa modal: "não deu para
/// salvar" (some sozinha na próxima gravação que der certo) e "configurações de uma versão mais nova" (com os nomes dos
/// arquivos; fechada, volta só se aparecer um arquivo que ainda não estava nela).
/// </summary>
public sealed partial class StorageNoticesViewModel : ObservableObject
{
    private readonly SettingsService _settings;
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private readonly HashSet<string> _dismissedNewer = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Uma gravação falhou desde o último <see cref="Refresh"/>: a faixa de gravação, mesmo fechada, volta.</summary>
    private bool _newFailure;

    [ObservableProperty] private bool _showNewerVersionNotice;

    /// <summary>Os arquivos da faixa da versão mais nova, pelo nome ("settings.json, GT3.json").</summary>
    [ObservableProperty] private string _newerVersionFiles = "";

    [ObservableProperty] private bool _showSaveFailedNotice;

    public StorageNoticesViewModel(SettingsService settings)
    {
        _settings = settings;
        settings.SaveFailed += (_, _) => OnUi(() => _newFailure = true);
        settings.StorageIssuesChanged += (_, _) => OnUi(Refresh);
        _newFailure = settings.SaveFailing;
        Refresh();
    }

    private void OnUi(Action action)
    {
        if (_dispatcher.CheckAccess())
            action();
        else
            _dispatcher.InvokeAsync(action);
    }

    /// <summary>Pelo estado do <see cref="SettingsService"/>; na thread da interface.</summary>
    private void Refresh()
    {
        var files = _settings.NewerVersionFiles;
        NewerVersionFiles = string.Join(", ", files);
        // Pelos nomes, não pela contagem (revisão 1 da L.29): um arquivo que saiu e outro que entrou contam igual.
        ShowNewerVersionNotice = files.Any(f => !_dismissedNewer.Contains(f));
        // Fechada, a faixa de gravação só volta com uma falha nova, e não com outro aviso (um arquivo mais novo achado,
        // uma gravação que voltou a dar certo); some sozinha quando não falta gravar nada.
        ShowSaveFailedNotice = _settings.SaveFailing && (ShowSaveFailedNotice || _newFailure);
        _newFailure = false;
    }

    [RelayCommand]
    private void DismissNewerVersionNotice()
    {
        _dismissedNewer.UnionWith(_settings.NewerVersionFiles);
        ShowNewerVersionNotice = false;
    }

    [RelayCommand]
    private void DismissSaveFailedNotice() => ShowSaveFailedNotice = false;
}

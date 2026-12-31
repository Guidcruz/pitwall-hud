using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PitWall.App.Services;
using PitWall.Settings;
using PitWall.UI.Localization;

namespace PitWall.App.Pages;

/// <summary>Um perfil na lista do menu do seletor: o nome e o "último uso"; clicar troca para ele.</summary>
public sealed partial class ProfileMenuItem(string name, string lastUsed, bool isActive, Action<string> select) : ObservableObject
{
    public string Name { get; } = name;
    public string LastUsed { get; } = lastUsed;
    public bool IsActive { get; } = isActive;

    [RelayCommand]
    private void Select() => select(Name);
}

/// <summary>
/// O seletor de perfil da barra de cima (docs/03 §Estrutura geral, decisão de 2026-11-18; docs/11 §Perfis). O menu
/// reúne o que a lista "Gerenciar" fazia: a lista com o "último uso", Novo perfil (cópia do ativo), Duplicar, Renomear,
/// "Editar perfil…" (os carros da troca automática) e Excluir com confirmação; no rodapé, o contador e a mensagem de
/// erro. As ações valem para o perfil ativo. As regras (sem limite, o último não sai) são as do
/// <see cref="ProfileManager"/>; aqui só a tela.
/// </summary>
public sealed partial class ProfileMenuViewModel : ObservableObject
{
    private readonly SettingsService _settings;
    private readonly Func<string?> _currentCar;
    private readonly Func<DateTime> _now;
    private string? _error;

    public ProfileMenuViewModel(SettingsService settings, Func<string?> currentCar, Func<DateTime>? now = null)
    {
        _settings = settings;
        _currentCar = currentCar;
        _now = now ?? (() => DateTime.Now);
        settings.Changed += (_, _) => OnOutsideChange();
        Loc.Instance.PropertyChanged += (_, _) => OnOutsideChange();
        Refresh();
    }

    public ObservableCollection<ProfileMenuItem> Profiles { get; } = new();

    /// <summary>O nome no botão do seletor.</summary>
    [ObservableProperty] private string _activeName = "";

    /// <summary>O nome do seletor para o leitor de tela: "Perfil: GT3 Sprint".</summary>
    [ObservableProperty] private string _selectorName = "";

    [ObservableProperty] private bool _isOpen;

    /// <summary>"Perfis: 7": sem limite (GR-020).</summary>
    [ObservableProperty] private string _countText = "";

    /// <summary>A mensagem do rodapé (um nome repetido, um nome inválido…); vazia quando não há.</summary>
    [ObservableProperty] private string _message = "";

    [ObservableProperty] private bool _isRenaming;
    [ObservableProperty] private string _editName = "";
    [ObservableProperty] private bool _isConfirmingDelete;

    /// <summary>"Editar perfil…": a janelinha com os carros da troca automática do perfil ativo.</summary>
    public event Action<ProfileCarsViewModel>? EditRequested;

    /// <summary>Há mais de um perfil: o ativo pode sair (o último, nunca; docs/11 §Perfis).</summary>
    public bool CanDelete => Profiles.Count > 1;

    partial void OnIsOpenChanged(bool value)
    {
        if (value)
        {
            // A lista é lida dos arquivos só ao abrir (e depois de cada ação do menu), não a cada mudança do perfil.
            Refresh();
            return;
        }
        // Fechou: o que estava pela metade (renomear, confirmar a exclusão, a mensagem) não volta na próxima abertura.
        IsRenaming = false;
        IsConfirmingDelete = false;
        _error = null;
        Message = "";
    }

    /// <summary>
    /// Mudou o perfil, uma opção ou o idioma fora do menu (atalho, troca por carro, outra tela): o seletor acompanha na
    /// hora; a lista, só se o menu estiver aberto (fechado, ela é lida de novo ao abrir).
    /// </summary>
    private void OnOutsideChange()
    {
        if (IsOpen)
            Refresh();
        else
            RefreshName();
    }

    private void RefreshName()
    {
        ActiveName = _settings.Profile.Name;
        SelectorName = Loc.Instance.Format("Profiles.SelectorName", ActiveName);
    }

    [RelayCommand]
    private void Toggle() => IsOpen = !IsOpen;

    private void Select(string name)
    {
        _error = null;
        _settings.SwitchProfile(name);
        IsOpen = false;
    }

    /// <summary>Novo perfil, cópia do ativo; num erro, o menu fica aberto com a mensagem (sem pop-up).</summary>
    [RelayCommand]
    private void NewProfile()
    {
        var (created, error) = _settings.Profiles.Create(_settings.Profile, Loc.Instance["Profiles.NewBaseName"]);
        if (created is null)
        {
            ShowError(error);
            return;
        }
        _error = null;
        _settings.SwitchProfile(created.Name);
        Refresh();
    }

    [RelayCommand]
    private void Duplicate()
    {
        var (_, error) = _settings.Profiles.Duplicate(_settings.Profile.Name, Loc.Instance["Profiles.CopySuffix"]);
        if (error != ProfileError.None)
        {
            ShowError(error);
            return;
        }
        _error = null;
        Refresh();
    }

    [RelayCommand]
    private void StartRename()
    {
        IsConfirmingDelete = false;
        EditName = _settings.Profile.Name;
        IsRenaming = true;
    }

    [RelayCommand]
    private void ConfirmRename()
    {
        var error = _settings.RenameProfile(_settings.Profile.Name, EditName);
        if (error != ProfileError.None)
        {
            ShowError(error);
            return;
        }
        IsRenaming = false;
        _error = null;
        Refresh();
    }

    [RelayCommand]
    private void CancelRename() => IsRenaming = false;

    [RelayCommand]
    private void Edit()
    {
        IsOpen = false;
        EditRequested?.Invoke(new ProfileCarsViewModel(_settings, _settings.Profile.Name, _currentCar));
    }

    /// <summary>Primeiro clique pede a confirmação; o segundo exclui o perfil ativo (e o primeiro que sobrou fica ativo).</summary>
    [RelayCommand(CanExecute = nameof(CanDelete))]
    private void Delete()
    {
        // O último perfil não sai (docs/11 §Perfis); o Execute do comando não confere o CanExecute.
        if (!CanDelete)
        {
            ShowError(ProfileError.LastProfile);
            return;
        }
        if (!IsConfirmingDelete)
        {
            IsRenaming = false;
            IsConfirmingDelete = true;
            return;
        }
        IsConfirmingDelete = false;
        var error = _settings.DeleteProfile(_settings.Profile.Name);
        if (error != ProfileError.None)
            ShowError(error);
        else
            _error = null;
        Refresh();
    }

    [RelayCommand]
    private void CancelDelete() => IsConfirmingDelete = false;

    private void ShowError(ProfileError error)
    {
        _error = error switch
        {
            ProfileError.NameTaken => Loc.Instance["Profiles.NameTaken"],
            ProfileError.InvalidName => Loc.Instance.Format("Profiles.InvalidName", ProfileManager.MaxNameLength),
            ProfileError.LastProfile => Loc.Instance["Profiles.LastProfile"],
            ProfileError.NewerVersion => Loc.Instance["Profiles.NewerVersion"],
            ProfileError.NotSaved => Loc.Instance["Profiles.NotSaved"],
            _ => null,
        };
        Refresh();
    }

    private void Refresh()
    {
        var loc = Loc.Instance;
        var active = _settings.Profile;
        var all = _settings.Profiles.All();
        RefreshName();
        Profiles.Clear();
        foreach (var p in all)
            Profiles.Add(new ProfileMenuItem(p.Name, LastUsed(p.LastUsedUtc, _now()), SameName(p.Name, active.Name), Select));
        CountText = loc.Format("Profiles.Count", all.Count);
        Message = _error ?? "";
        OnPropertyChanged(nameof(CanDelete));
        DeleteCommand.NotifyCanExecuteChanged();
    }

    /// <summary>"usado hoje", "ontem", "há 3 dias", "há 2 semanas" ou "nunca usado", pelo dia do calendário local.</summary>
    public static string LastUsed(DateTime? utc, DateTime now)
    {
        var loc = Loc.Instance;
        if (utc is not { } when)
            return loc["Profiles.NeverUsed"];
        var days = (now.Date - when.ToLocalTime().Date).Days;
        return days switch
        {
            <= 0 => loc["Profiles.UsedToday"],
            1 => loc["Profiles.UsedYesterday"],
            < 14 => loc.Format("Profiles.UsedDaysAgo", days),
            _ => loc.Format("Profiles.UsedWeeksAgo", days / 7),
        };
    }

    internal static bool SameName(string a, string b) => string.Equals(a, b, StringComparison.CurrentCultureIgnoreCase);
}

/// <summary>
/// "Editar perfil…": a janelinha só com os carros da troca automática (docs/11 §Perfis). O nome fica com o
/// Renomear do menu. "+ Carro atual" põe o carro do jogo neste perfil e o tira de qualquer outro.
/// </summary>
public sealed partial class ProfileCarsViewModel : ObservableObject
{
    private readonly SettingsService _settings;
    private readonly Func<string?> _currentCar;

    public ProfileCarsViewModel(SettingsService settings, string profileName, Func<string?> currentCar)
    {
        _settings = settings;
        _currentCar = currentCar;
        ProfileName = profileName;
        settings.Changed += OnChanged;
        Refresh();
    }

    public string ProfileName { get; }

    [ObservableProperty] private string _cars = "";
    [ObservableProperty] private bool _hasCars;

    /// <summary>Há um carro no jogo agora que ainda não está neste perfil.</summary>
    [ObservableProperty] private bool _canAddCar;

    [RelayCommand]
    private void AddCar()
    {
        if (_currentCar() is not { } car)
            return;
        _settings.SaveProfiles(AutoProfileSwitch.AssignCar(_settings.Profiles.All(), ProfileName, car));
    }

    [RelayCommand]
    private void ClearCars()
    {
        if (Find() is { } profile)
            _settings.SaveProfiles([profile with { AutoSwitchCars = [] }]);
    }

    /// <summary>A janela fechou: para de acompanhar as mudanças.</summary>
    public void Detach() => _settings.Changed -= OnChanged;

    private void OnChanged(object? sender, EventArgs e) => Refresh();

    private Profile? Find() =>
        _settings.Profiles.All().FirstOrDefault(p => ProfileMenuViewModel.SameName(p.Name, ProfileName));

    private void Refresh()
    {
        var cars = Find()?.AutoSwitchCars ?? [];
        Cars = cars.Count > 0 ? string.Join(", ", cars) : "—";
        HasCars = cars.Count > 0;
        var car = _currentCar();
        CanAddCar = car is not null
                    && !cars.Any(c => string.Equals(c, car, StringComparison.OrdinalIgnoreCase));
    }
}

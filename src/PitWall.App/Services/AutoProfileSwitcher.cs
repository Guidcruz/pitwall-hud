using System.Windows.Threading;
using Microsoft.Extensions.Logging;
using PitWall.Core.Abstractions;
using PitWall.Settings;

namespace PitWall.App.Services;

/// <summary>
/// Troca de perfil por carro: a cada 2 s olha o carro do jogador; quando muda (outra sessão, outro carro)
/// e algum perfil tem esse carro, ativa o perfil. Só troca na mudança de carro, então a pessoa pode trocar de perfil
/// à mão durante a sessão sem o app desfazer.
/// </summary>
public sealed class AutoProfileSwitcher
{
    private readonly ITelemetrySource _telemetry;
    private readonly SettingsService _settings;
    private readonly ILogger _logger;
    private readonly DispatcherTimer _timer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2) };
    private string? _lastCar;

    public AutoProfileSwitcher(ITelemetrySource telemetry, SettingsService settings, ILogger logger)
    {
        _telemetry = telemetry;
        _settings = settings;
        _logger = logger;
        _timer.Tick += (_, _) => Check();
    }

    /// <summary>O carro do jogador agora (nulo sem jogo); também para o "+ Carro atual" dos perfis.</summary>
    public string? CurrentCar =>
        _telemetry.Current.State == ConnectionState.Connected ? _telemetry.Current.Latest?.PlayerCar?.Driver.CarName : null;

    public void Start() => _timer.Start();

    public void Stop() => _timer.Stop();

    private void Check() => OnCar(CurrentCar);

    /// <summary>
    /// O carro do jogador agora (nulo sem jogo): na mudança, ativa o perfil que tem esse carro. Vale para todos, sem
    /// licença (GR-020); o timer chama a cada 2 s, e o teste chama direto.
    /// </summary>
    public void OnCar(string? car)
    {
        if (car is null || string.Equals(car, _lastCar, StringComparison.OrdinalIgnoreCase))
            return;
        _lastCar = car;
        var target = AutoProfileSwitch.ProfileFor(_settings.Profiles.All(), car);
        if (target is null || string.Equals(target, _settings.Profile.Name, StringComparison.CurrentCultureIgnoreCase))
            return;
        _logger.LogInformation("Troca de perfil por carro: {Car} → {Profile}", car, target);
        _settings.SwitchProfile(target);
    }
}

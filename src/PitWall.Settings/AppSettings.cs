using PitWall.Settings.Backups;

namespace PitWall.Settings;

/// <summary>Configurações › Inicialização e bandeja (docs/03 §2.2).</summary>
public sealed record StartupSettings
{
    public bool StartWithWindows { get; init; }

    /// <summary>Ao iniciar com o Windows, fica só o ícone na bandeja.</summary>
    public bool StartMinimized { get; init; }

    /// <summary>O X da janela esconde na bandeja em vez de sair (os overlays continuam).</summary>
    public bool CloseToTray { get; init; } = true;

    /// <summary>Quando o jogo fecha, a janela vai para a bandeja.</summary>
    public bool HideWhenNoGame { get; init; }
}

/// <summary>Configurações › Desempenho (docs/03 §2.5).</summary>
public sealed record PerformanceSettings
{
    /// <summary>Taxa padrão das tabelas (Standings, Relative): 5, 10 ou 20 Hz.</summary>
    public int TableRefreshHz { get; init; } = 10;

    /// <summary>
    /// Janela de configurações pela placa de vídeo (vale ao reabrir o app). Desligado por padrão: o driver de vídeo
    /// reserva ~70 MB no processo e a CPU é a mesma (docs/01 §Desempenho). Os overlays sempre desenham por software.
    /// </summary>
    public bool GpuAcceleration { get; init; }

    /// <summary>Modo econômico: tabelas a no máximo 5 Hz e Inputs a 30 Hz.</summary>
    public bool LowCpu { get; init; }

    /// <summary>Taxa efetiva de uma tabela: a própria (0 = a padrão daqui), limitada pelo modo econômico.</summary>
    public int TableHz(int own)
    {
        var hz = own > 0 ? own : TableRefreshHz;
        return LowCpu ? Math.Min(hz, 5) : hz;
    }

    /// <summary>Taxa efetiva do Inputs (30/60 Hz), limitada pelo modo econômico.</summary>
    public int InputsHz(int own) => LowCpu ? Math.Min(own, 30) : own;
}

/// <summary>Configurações › Notificações (docs/03 §2.6).</summary>
public sealed record NotificationSettings
{
    /// <summary>Nunca durante uma sessão de jogo.</summary>
    public bool Updates { get; init; } = true;

    // O "supportReminder" dos settings.json antigos (o lembrete de apoio, que saiu no GR-020) é ignorado na leitura.
    public bool BackupCreated { get; init; }
}

/// <summary>Canal de atualização (Sobre › Atualizações): o beta recebe as pré-versões antes, aberto a todos (GR-020).</summary>
public enum UpdateChannel { Stable, Beta }

/// <summary>Sobre › Atualizações (docs/03 §6). Nunca instala com um jogo aberto.</summary>
public sealed record UpdateSettings
{
    public bool Auto { get; init; } = true;
    public UpdateChannel Channel { get; init; } = UpdateChannel.Stable;
}

/// <summary>Configurações gerais (settings.json, docs/03 §2). Regras automáticas e atalhos ficam no perfil.</summary>
public sealed record AppSettings
{
    public const int CurrentSchemaVersion = 2;

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;

    /// <summary>A introdução da primeira abertura (docs/03 §7) já foi feita ou pulada.</summary>
    public bool OnboardingDone { get; init; }

    /// <summary>
    /// Nome da introdução, usado só nas prévias das telas de configuração (docs/03 §7). Dado pessoal: fica no PC e
    /// sai do backup quando "Dados pessoais" está desligado. Vazio = o nome de exemplo.
    /// </summary>
    public string UserName { get; init; } = "";

    // A data do último lembrete de apoio dos settings.json antigos (o lembrete saiu no GR-020) é ignorada na leitura.
    public AppLanguage Language { get; init; } = AppLanguage.Auto;
    public AppTheme Theme { get; init; } = AppTheme.Dark;
    public AccentColor Accent { get; init; } = AccentColor.Amber;
    public WindowSizePreset WindowSize { get; init; } = WindowSizePreset.Medium;

    /// <summary>Opacidade do fundo dos overlays (Overlays › Aparência geral). Padrão 85%.</summary>
    public double OverlayOpacity { get; init; } = 0.85;

    /// <summary>
    /// "Mesma opacidade em todos": ligada, a geral vale para todos os overlays sem opacidade própria; desligada, cada
    /// overlay usa a sua (ou o padrão de 85%).
    /// </summary>
    public bool UniformOpacity { get; init; } = true;

    public StartupSettings Startup { get; init; } = new();
    public UnitSettings Units { get; init; } = new();
    public PerformanceSettings Performance { get; init; } = new();
    public NotificationSettings Notifications { get; init; } = new();

    public UpdateSettings Updates { get; init; } = new();

    /// <summary>Backup automático: frequência e pasta. Não vem junto ao importar outro PC.</summary>
    public BackupSettings Backup { get; init; } = new();

    /// <summary>Tela dos overlays (L.20): é do PC, não vem junto ao importar outro PC e fica no "Restaurar padrões".</summary>
    public OverlayScreenSettings OverlayScreen { get; init; } = new();
    public string ActiveProfile { get; init; } = Profile.DefaultName;

    public const double DefaultOverlayOpacity = 0.85;

    /// <summary>Opacidade de fundo que um overlay usa agora ("Ajustar só neste overlay" sempre vale).</summary>
    public double OpacityFor(OverlayConfig config) =>
        config.OpacityOverride ?? (UniformOpacity ? OverlayOpacity : DefaultOverlayOpacity);

    /// <summary>Fundo de um overlay do perfil: o Mapa pode ficar sem fundo; os outros seguem a opacidade.</summary>
    public double BackgroundFor(Profile profile, string overlayId) =>
        overlayId == OverlayIds.Map && !profile.Map.Background ? 0 : OpacityFor(profile.Overlay(overlayId));
}

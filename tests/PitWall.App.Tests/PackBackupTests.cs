using System.Globalization;
using System.IO;
using Microsoft.Extensions.Logging.Abstractions;
using PitWall.App.Onboarding;
using PitWall.App.Services;
using PitWall.Settings;
using PitWall.Settings.Backups;
using PitWall.UI.Localization;

namespace PitWall.App.Tests;

/// <summary>
/// Decisão do Guilherme de 2026-11-16 (L.16): a introdução revista grava um backup antes de entrar no Completo ou sair
/// dele, com o mesmo mecanismo do "Restaurar padrões" e também na versão gratuita. Entre Mínimo e Essencial a
/// configuração não muda, e não há backup.
/// </summary>
[Collection("Loc")]
public class PackBackupTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-packbackup-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    private (SettingsService Settings, BackupService Backups) Open()
    {
        // Versão gratuita: o backup de antes do pacote não depende do apoio.
        var settings = new SettingsService(new SettingsStore(new AppPaths(_root)));
        return (settings, new BackupService(settings, "0.1.0", NullLogger.Instance));
    }

    [Fact]
    public void Entering_complete_backs_up_the_profile_before()
    {
        var (settings, backups) = Open();
        settings.UpdateProfile(p => OverlayPacks.Apply(p, OverlayPack.Essential) with
        {
            Standings = p.Standings with { Around = 4 },
        });

        var path = backups.SnapshotBeforePack(OverlayPack.Complete);

        path.Should().NotBeNull();
        var entry = backups.Recent().Should().ContainSingle().Subject;
        (entry.Kind, entry.Note).Should().Be((BackupKind.BeforePack, "Complete"));
        Path.GetFileName(path).Should().EndWith("-antes-do-pacote.pwhud");
        // O backup guarda o perfil de antes: o Essencial, com o ajuste.
        var saved = backups.Read(path!).Profiles.Should().ContainSingle().Subject;
        saved.Pack.Should().Be(OverlayPack.Essential);
        saved.Standings.Around.Should().Be(4);
    }

    [Fact]
    public void Same_family_does_not_back_up()
    {
        var (settings, backups) = Open();
        settings.UpdateProfile(p => OverlayPacks.Apply(p, OverlayPack.Minimal));
        backups.SnapshotBeforePack(OverlayPack.Essential).Should().BeNull();
        settings.UpdateProfile(p => OverlayPacks.Apply(p, OverlayPack.Complete));
        backups.SnapshotBeforePack(OverlayPack.Complete).Should().BeNull();
        backups.Recent().Should().BeEmpty();
        // Sair do Completo troca a configuração: aí tem backup.
        backups.SnapshotBeforePack(OverlayPack.Minimal).Should().NotBeNull();
    }

    [Fact]
    public void Revisited_introduction_backs_up_before_leaving_complete()
    {
        var (settings, backups) = Open();
        settings.UpdateProfile(p => OverlayPacks.Apply(p, OverlayPack.Complete));
        var viewModel = new OnboardingViewModel(settings, CultureInfo.GetCultureInfo("pt-BR"), [], firstRun: false,
            NullLogger.Instance, backups.SnapshotBeforePack);

        viewModel.Packs.First(p => (OverlayPack)p.Value == OverlayPack.Essential).IsSelected = true;
        viewModel.SkipCommand.Execute(null);

        settings.Profile.Pack.Should().Be(OverlayPack.Essential);
        settings.Profile.Standings.Should().BeEquivalentTo(new StandingsSettings(), "saiu do Completo");
        var entry = backups.Recent().Should().ContainSingle().Subject;
        entry.Kind.Should().Be(BackupKind.BeforePack);
        backups.Read(entry.Path).Profiles.Single().Pack.Should().Be(OverlayPack.Complete, "o backup é de antes");
    }

    [Fact]
    public void Failed_backup_keeps_the_profile_and_the_summary_says_so()
    {
        var (settings, _) = Open();
        settings.UpdateProfile(p => OverlayPacks.Apply(p, OverlayPack.Complete));
        var viewModel = new OnboardingViewModel(settings, CultureInfo.GetCultureInfo("pt-BR"), [], firstRun: false,
            NullLogger.Instance, _ => throw new IOException("disco cheio"));

        viewModel.Packs.First(p => (OverlayPack)p.Value == OverlayPack.Essential).IsSelected = true;
        viewModel.SkipCommand.Execute(null);

        // O perfil fica como estava: o Completo, com o tudo ligado.
        settings.Profile.Pack.Should().Be(OverlayPack.Complete);
        settings.Profile.Standings.Should().BeEquivalentTo(PackDefaults.Standings(OverlayPack.Complete));
        OverlayPacks.Match(settings.Profile).Should().Be(OverlayPack.Complete);
        // O "Pronto" diz a verdade: o pacote que ficou e a linha de aviso.
        var loc = Loc.Instance;
        viewModel.Summary.Should().Contain(new SummaryRow("Overlays", loc["Onb.Pack.Complete"]));
        viewModel.Summary.Should().Contain(new SummaryRow(loc["Nav.Backup"], loc["Onb.PackBackupFailed"]));
    }

    [Fact]
    public void Backup_warning_is_only_for_the_last_attempt()
    {
        var (settings, _) = Open();
        settings.UpdateProfile(p => OverlayPacks.Apply(p, OverlayPack.Complete));
        // Falha na primeira chamada e dá certo na segunda.
        var calls = 0;
        string? Backup(OverlayPack _) => ++calls == 1 ? throw new IOException("disco cheio") : "backup.pwhud";
        var viewModel = new OnboardingViewModel(settings, CultureInfo.GetCultureInfo("pt-BR"), [], firstRun: false,
            NullLogger.Instance, Backup);
        var loc = Loc.Instance;
        var warning = new SummaryRow(loc["Nav.Backup"], loc["Onb.PackBackupFailed"]);
        CardOption Essential() => viewModel.Packs.First(p => (OverlayPack)p.Value == OverlayPack.Essential);

        Essential().IsSelected = true;
        viewModel.SkipCommand.Execute(null);
        viewModel.Summary.Should().Contain(warning);
        settings.Profile.Pack.Should().Be(OverlayPack.Complete);

        // Volta ao passo dos overlays, escolhe o Essencial de novo e pula: agora o backup dá certo.
        viewModel.BackCommand.Execute(null);
        viewModel.BackCommand.Execute(null);
        Essential().IsSelected = true;
        viewModel.SkipCommand.Execute(null);

        calls.Should().Be(2);
        settings.Profile.Pack.Should().Be(OverlayPack.Essential);
        viewModel.Summary.Should().NotContain(warning);
        viewModel.Summary.Should().Contain(new SummaryRow("Overlays", loc["Onb.Pack.Essential"]));
    }

    [Fact]
    public void Newborn_profile_gets_no_backup_but_an_existing_one_does()
    {
        // Primeira abertura numa pasta vazia: o perfil acabou de nascer e não tem o que perder.
        var (settings, backups) = Open();
        settings.StartedWithNewProfile.Should().BeTrue();
        var viewModel = new OnboardingViewModel(settings, CultureInfo.GetCultureInfo("pt-BR"), [], firstRun: true,
            NullLogger.Instance, backups.SnapshotBeforePack);
        viewModel.Packs.First(p => (OverlayPack)p.Value == OverlayPack.Complete).IsSelected = true;
        viewModel.SkipCommand.Execute(null);

        settings.Profile.Pack.Should().Be(OverlayPack.Complete);
        settings.Profile.Standings.Columns.Best.Should().BeTrue("o pacote foi aplicado");
        backups.Recent().Should().BeEmpty();

        // Contraprova: primeira abertura com um perfil que já existia (só o settings.json apagado), saindo do Completo.
        var (again, againBackups) = Open();
        again.StartedWithNewProfile.Should().BeFalse();
        var revisit = new OnboardingViewModel(again, CultureInfo.GetCultureInfo("pt-BR"), [], firstRun: true,
            NullLogger.Instance, againBackups.SnapshotBeforePack);
        revisit.Packs.First(p => (OverlayPack)p.Value == OverlayPack.Minimal).IsSelected = true;
        revisit.SkipCommand.Execute(null);

        again.Profile.Pack.Should().Be(OverlayPack.Minimal);
        againBackups.Recent().Should().ContainSingle().Which.Kind.Should().Be(BackupKind.BeforePack);
    }
}

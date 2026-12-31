using System.IO;
using PitWall.App.Logging;
using PitWall.Settings;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace PitWall.App.Tests;

/// <summary>
/// L.37 (decisão 1 da auditoria de 27/11): o arquivo que não abre vira ".bad" e o app segue com o padrão; agora isso
/// deixa um aviso no log, com o arquivo e o motivo. Em 27/11 um build antigo recusou o perfil da medição em silêncio, e o
/// perf.ps1 mediu só o Standings.
/// </summary>
public class JsonStoreLogTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pitwall-badlog-" + Guid.NewGuid().ToString("N"));

    public JsonStoreLogTests() => Directory.CreateDirectory(Path.Combine(_root, "profiles"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    private sealed class Sink : ILogEventSink
    {
        public List<LogEvent> Events { get; } = [];

        public void Emit(LogEvent logEvent)
        {
            lock (Events)
                Events.Add(logEvent);
        }
    }

    [Fact]
    public void Refused_profile_leaves_a_warning_with_the_file_and_the_reason()
    {
        // Um perfil com um campo que esta versão não entende, com um nome só deste teste (o evento é global e outros
        // testes podem gravar ".bad" ao mesmo tempo).
        var name = "Recusado-" + Guid.NewGuid().ToString("N")[..8];
        var file = Path.Combine(_root, "profiles", name + ".json");
        File.WriteAllText(file, $$"""{ "schemaVersion": {{Profile.CurrentSchemaVersion}}, "name": "{{name}}", "overlays": [ 1, 2 ] }""");
        var sink = new Sink();
        using var log = new LoggerConfiguration().WriteTo.Sink(sink).CreateLogger();
        var warn = JsonStoreLog.WarnTo(log);

        JsonStore.BadCopySaved += warn;
        Profile profile;
        try
        {
            profile = new SettingsStore(new AppPaths(_root)).LoadProfile(name);
        }
        finally
        {
            JsonStore.BadCopySaved -= warn;
        }

        File.Exists(file + ".bad").Should().BeTrue("o perfil não abriu");
        profile.Overlay(OverlayIds.Relative).Enabled.Should().BeFalse("o app seguiu com o padrão, só com o Standings");
        var warning = sink.Events.Should().ContainSingle(e => e.RenderMessage(null).Contains(name, StringComparison.Ordinal)).Subject;
        warning.Level.Should().Be(LogEventLevel.Warning);
        var text = warning.RenderMessage(null);
        text.Should().Contain(name + ".json").And.Contain(name + ".json.bad").And.Contain("seguiu com o padrão");
        text.Should().Contain("$.overlays", "o motivo diz qual campo não deu para ler");
        text.Should().NotContain(_root, "só o nome dos arquivos, como os outros avisos do store");
    }
}

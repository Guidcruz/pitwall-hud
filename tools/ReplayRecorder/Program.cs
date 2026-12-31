using System.Globalization;
using PitWall.Connectors.IRacing;
using PitWall.Core.Abstractions;
using PitWall.Recording;
using PitWall.Settings;

// Grava sessões reais em .pwrec para desenvolver e testar sem o jogo (docs/06 §Ferramenta de gravação).
//   ReplayRecorder record [--hz 20] [--out arquivo.pwrec]   grava até Ctrl+C
//   ReplayRecorder info arquivo.pwrec                       resume uma gravação
// O app também grava pelo painel de diagnóstico (Ctrl+Shift+D) e reproduz com --replay arquivo.pwrec.

// Acentos corretos no console do Windows.
Console.OutputEncoding = System.Text.Encoding.UTF8;

return args.FirstOrDefault() switch
{
    "record" => await RecordAsync(args[1..]),
    "info" when args.Length > 1 => Info(args[1]),
    _ => Usage(),
};

static int Usage()
{
    Console.WriteLine("""
        PitWall HUD · ReplayRecorder
          record [--hz 20] [--out arquivo.pwrec]   grava a sessão do jogo até Ctrl+C
          info arquivo.pwrec                       mostra o conteúdo de uma gravação
        """);
    return 1;
}

static async Task<int> RecordAsync(string[] args)
{
    var hz = Option(args, "--hz") is { } h ? double.Parse(h, CultureInfo.InvariantCulture) : 20;
    var output = Option(args, "--out");

    using var connector = new IRacingConnector();
    using var stop = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
    connector.Start();

    Console.WriteLine("Aguardando o jogo… (Ctrl+C para sair)");
    while (connector.State != ConnectionState.Connected || connector.Latest is null)
    {
        if (stop.IsCancellationRequested)
            return 0;
        await Task.Delay(250);
    }

    var path = output ?? Path.Combine(AppPaths.Default.Recordings,
        SnapshotRecorder.SuggestFileName(DateTime.Now, connector.Latest.Session.TrackName));
    await using (var recorder = SnapshotRecorder.Start(connector, path, hz, "ReplayRecorder"))
    {
        Console.WriteLine($"Gravando em {path} a {hz} Hz. Ctrl+C para parar.");
        while (!stop.IsCancellationRequested)
        {
            try { await Task.Delay(5000, stop.Token); } catch (OperationCanceledException) { }
            var s = connector.Latest;
            Console.WriteLine($"{recorder.FramesWritten,7} frames · {connector.State} · " +
                              $"{s?.Session.TrackName} · volta {s?.Player.Lap}");
        }
    }
    Console.WriteLine($"Gravação salva: {path}");
    return 0;
}

static int Info(string path)
{
    using var reader = RecordingReader.Open(path);
    var h = reader.Header;
    Console.WriteLine($"Jogo: {h.GameName} ({h.GameId}) · gravado em {h.StartedAtUtc.ToLocalTime():g} a {h.TargetHz} Hz");

    long frames = 0;
    DateTime? first = null, last = null;
    var sessions = new List<string>();
    var lastVersion = -1;
    while (reader.TryReadNext(out var s))
    {
        frames++;
        first ??= s.CapturedAtUtc;
        last = s.CapturedAtUtc;
        if (s.Session.Version != lastVersion || sessions.Count == 0)
        {
            lastVersion = s.Session.Version;
            sessions.Add($"{s.Session.TrackName} · {s.Session.SessionName} ({s.Session.Kind}) · " +
                         $"{s.Session.Drivers.Count} pilotos · {s.Session.Classes.Count} classe(s)");
        }
    }

    var duration = first is { } f && last is { } l ? l - f : TimeSpan.Zero;
    var hz = duration.TotalSeconds > 0 ? (frames - 1) / duration.TotalSeconds : 0;
    Console.WriteLine($"Frames: {frames} · duração {duration:hh\\:mm\\:ss} · média {hz:0.0} Hz");
    foreach (var session in sessions.Distinct())
        Console.WriteLine($"  {session}");
    return 0;
}

static string? Option(string[] args, string name)
{
    var i = Array.IndexOf(args, name);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
}

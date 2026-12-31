using PitWall.Core.Abstractions;
using PitWall.Core.Model;

namespace PitWall.Recording.Tests;

public class RecordingTests
{
    private static readonly RecordingHeader Header =
        new("iracing", "iRacing", ConnectorCapabilities.IRating | ConnectorCapabilities.License,
            new DateTime(2026, 10, 8, 12, 0, 0, DateTimeKind.Utc), 20, "0.1.0");

    internal static SessionInfo Session(int version = 1)
    {
        var gt3 = new CarClass(2708, "GT3", 0xFF5C8A, 60);
        var gtp = new CarClass(4029, "GTP", 0xFFDA59, 90);
        return new SessionInfo(version, 71234567, 1, "RACE", SessionKind.Race, "Spa", "GP", 6.93, true, null,
            2700, 17, false, [gtp, gt3],
            [
                new Driver(1, "7", "Max Okafor", "Okafor, M", "MO", null, null, gtp, "Porsche 963 GTP", "963 GTP",
                    "porsche963gtp", 4521, new License(LicenseClass.A, 4.12, "A 4.12"), 222, 0),
                new Driver(3, "91", "Rafael Almeida", "Almeida, R", "RA", "Equipe", "BR", gt3, "BMW M4 GT3", null,
                    null, null, null, 111, 5),
            ],
            [new ResultPosition(1, 1, 1)],
            new PlayerCarInfo(100, 0.9, 0.75, 137.4));
    }

    internal static RaceSnapshot Snapshot(SessionInfo session, long seq, double t)
    {
        var player = new PlayerState(61.4, 0.614, 100, 100, 90, 0.8, 0.1, 0, 0.05, 4, 50, 7200, false, 41, 40,
            0.4, 55.2, 137.5, null, -0.35, null, null, null, 4, 4,
            new PitServiceRequest(PitServiceFlags.AllTires | PitServiceFlags.Fuel, 82.3), true, false, true,
            NearbyCars.Clear, 1.2, 0, TractionControlLevel: 3);
        var cars = new[]
        {
            new CarState(session.Drivers[0], 1, 1, 42, 41, 0.9, 133.1, 132.9, 120.0, 0, false,
                TrackSurface.OnTrack, RaceFlags.None, 0, 0),
            new CarState(session.Drivers[1], 3, 2, 41, 40, 0.4 + t / 1000, null, 136.4, 55.0, 12.46, true,
                TrackSurface.InPitStall, RaceFlags.Black | RaceFlags.Blue, 1, null),
        };
        return new RaceSnapshot(seq, 1000 + t, Header.StartedAtUtc.AddSeconds(t), session,
            new SessionState(1, SessionPhase.Racing, RaceFlags.Green, 1500 - t, null, 50400, false),
            new WeatherState(31.2, 22, 3.5, 1.1, 55, 0, 0, TrackWetness.Dry, 1),
            player, cars, 3);
    }

    private static MemoryStream Record(params RaceSnapshot[] snapshots)
    {
        var ms = new MemoryStream();
        var writer = new RecordingWriter(new NonClosingStream(ms), Header);
        foreach (var s in snapshots)
            writer.Write(s);
        writer.Dispose();
        ms.Position = 0;
        return ms;
    }

    [Fact]
    public void Round_trip_keeps_every_field()
    {
        var session = Session();
        var original = Snapshot(session, 7, 0.5);

        using var reader = RecordingReader.Open(Record(original));
        reader.Header.Should().Be(Header);
        reader.TryReadNext(out var copy).Should().BeTrue();

        copy.Sequence.Should().Be(7);
        copy.SessionTime.Should().Be(original.SessionTime);
        copy.CapturedAtUtc.Should().Be(original.CapturedAtUtc);
        copy.PlayerCarIdx.Should().Be(3);
        copy.State.Should().Be(original.State);
        copy.Weather.Should().Be(original.Weather);
        copy.Player.Should().Be(original.Player);
        copy.Session.Should().BeEquivalentTo(session);
        copy.Cars.Should().BeEquivalentTo(original.Cars);
        copy.PlayerCar!.Driver.Name.Should().Be("Rafael Almeida");

        reader.TryReadNext(out _).Should().BeFalse();
    }

    [Fact]
    public void Player_from_an_older_recording_has_no_traction_control_level()
    {
        // Gravações anteriores ao nível de TC não têm o campo: o jogador abre com ele nulo (pílula apagada).
        var options = MessagePack.Resolvers.ContractlessStandardResolver.Options;
        var player = Snapshot(Session(), 1, 0).Player;
        var map = MessagePack.MessagePackSerializer.Deserialize<Dictionary<object, object?>>(
            MessagePack.MessagePackSerializer.Serialize(player, options), options);
        map.Remove(nameof(PlayerState.TractionControlLevel)).Should().BeTrue();

        var old = MessagePack.MessagePackSerializer.Deserialize<PlayerState>(
            MessagePack.MessagePackSerializer.Serialize(map, options), options);

        old.TractionControlLevel.Should().BeNull();
        old.Should().Be(player with { TractionControlLevel = null });
    }

    [Fact]
    public void Session_info_is_written_once_while_unchanged()
    {
        var session = Session();
        var one = Record(Snapshot(session, 1, 0)).Length;
        var many = Record(Snapshot(session, 1, 0), Snapshot(session, 2, 0.05), Snapshot(session, 3, 0.1)).Length;
        var changing = Record(Snapshot(Session(1), 1, 0), Snapshot(Session(2), 2, 0.05), Snapshot(Session(3), 3, 0.1)).Length;

        many.Should().BeLessThan(changing);
        (many - one).Should().BeLessThan(one, "frames sem SessionInfo são menores que o primeiro");
    }

    [Fact]
    public void Frames_after_a_session_change_use_the_new_session()
    {
        using var reader = RecordingReader.Open(Record(Snapshot(Session(1), 1, 0), Snapshot(Session(2), 2, 1)));
        reader.TryReadNext(out var a);
        reader.TryReadNext(out var b);
        a.Session.Version.Should().Be(1);
        b.Session.Version.Should().Be(2);
    }

    [Fact]
    public void Truncated_file_ends_cleanly()
    {
        var session = Session();
        var full = Record(Snapshot(session, 1, 0), Snapshot(session, 2, 0.05)).ToArray();
        var cut = new MemoryStream(full[..^10]);

        using var reader = RecordingReader.Open(cut);
        reader.TryReadNext(out _).Should().BeTrue();
        reader.TryReadNext(out _).Should().BeFalse();
    }

    [Fact]
    public void Rejects_other_files()
    {
        var act = () => RecordingReader.Open(new MemoryStream("not a recording"u8.ToArray()));
        act.Should().Throw<InvalidDataException>();
    }

    [Fact]
    public void Rewind_starts_over()
    {
        var session = Session();
        using var reader = RecordingReader.Open(Record(Snapshot(session, 1, 0), Snapshot(session, 2, 0.05)));
        reader.TryReadNext(out _);
        reader.TryReadNext(out _);
        reader.Rewind();
        reader.TryReadNext(out var first).Should().BeTrue();
        first.Sequence.Should().Be(1);
    }

    [Theory]
    [InlineData("Circuit de Spa-Francorchamps", "20261008-143005-circuit-de-spa-francorchamps.pwrec")]
    [InlineData("Autódromo José Carlos Pace", "20261008-143005-autódromo-josé-carlos-pace.pwrec")]
    [InlineData(null, "20261008-143005.pwrec")]
    public void Suggests_file_name(string? track, string expected) =>
        SnapshotRecorder.SuggestFileName(new DateTime(2026, 10, 8, 14, 30, 5), track).Should().Be(expected);

    private sealed class NonClosingStream(Stream inner) : Stream
    {
        public override bool CanRead => inner.CanRead;
        public override bool CanSeek => inner.CanSeek;
        public override bool CanWrite => inner.CanWrite;
        public override long Length => inner.Length;
        public override long Position { get => inner.Position; set => inner.Position = value; }
        public override void Flush() => inner.Flush();
        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
        public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);
        public override void SetLength(long value) => inner.SetLength(value);
        public override void Write(byte[] buffer, int offset, int count) => inner.Write(buffer, offset, count);
        protected override void Dispose(bool disposing) => Flush();
    }
}

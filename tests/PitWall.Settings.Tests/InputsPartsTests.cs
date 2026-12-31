using PitWall.Settings;
using PitWall.Settings.Backups;

namespace PitWall.Settings.Tests;

/// <summary>Inputs separado (docs/04 §4): quais partes aparecem e o backup levando a posição de cada uma.</summary>
public class InputsPartsTests
{
    [Fact]
    public void Default_inputs_show_all_three_parts()
    {
        var s = new InputsSettings { Separate = true };
        OverlayIds.InputsParts.Should().OnlyContain(id => s.ShowsPart(id));
        s.ShowsPart(OverlayIds.Inputs).Should().BeFalse("o Inputs inteiro não é uma parte");
    }

    [Fact]
    public void A_part_with_nothing_on_does_not_show()
    {
        var onlyTrace = new InputsSettings { Separate = true, Layout = InputsLayout.Trace };
        onlyTrace.ShowsPart(OverlayIds.InputsTrace).Should().BeTrue();
        onlyTrace.ShowsPart(OverlayIds.InputsPedals).Should().BeFalse("só gráfico: sem barras");

        var noPedals = new InputsSettings
        {
            Items = new InputsItems { Throttle = false, Brake = false, Clutch = false },
        };
        noPedals.ShowsTrace().Should().BeFalse("sem pedal ligado, o gráfico não tem linha");
        noPedals.ShowsBars().Should().BeFalse();
        noPedals.ShowsWheelColumn().Should().BeTrue();

        var noWheel = new InputsSettings
        {
            Items = new InputsItems { Steering = false, RpmBar = false, Gear = false, Speed = false, Abs = false },
        };
        noWheel.ShowsPart(OverlayIds.InputsWheel).Should().BeFalse();
        (noWheel with { Items = noWheel.Items with { RpmBar = true } }).ShowsPart(OverlayIds.InputsWheel)
            .Should().BeTrue("a barra de RPM fica na parte do volante");
        noWheel.ShowsPart(OverlayIds.InputsPedals).Should().BeTrue();
    }

    [Fact]
    public void Parts_are_not_cards_or_hotkeys_but_have_a_place_in_the_profile()
    {
        OverlayIds.All.Should().NotContain(OverlayIds.InputsParts, "sem cartão nem atalho");
        OverlayIds.WithParts.Should().Contain(OverlayIds.All).And.Contain(OverlayIds.InputsParts);
        HotkeyActions.All.Should().NotContain(a => a.Contains("inputs.", StringComparison.Ordinal));
    }

    [Fact]
    public void Layout_backup_keeps_the_position_of_each_part()
    {
        var where = new OverlayPlacement(@"\\.\DISPLAY1", 0, 0, 1920, 1080, 0.4, 0.8, "id-do-monitor");
        var profile = Profile.CreateDefault("Corrida")
            .With(OverlayIds.InputsPedals, Profile.CreateDefault().Overlay(OverlayIds.InputsPedals) with { Placement = where, Scale = 1.15 })
            with
        { Inputs = new InputsSettings { Separate = true } };

        var layouts = BackupArchive.StripProfile(profile, BackupContents.Layouts);
        layouts.Overlay(OverlayIds.InputsPedals).Placement.Should().Be(where);
        layouts.Overlay(OverlayIds.InputsPedals).Scale.Should().Be(1.15);

        var onlySettings = BackupArchive.StripProfile(profile, BackupContents.OverlaySettings);
        onlySettings.Overlay(OverlayIds.InputsPedals).Placement.Should().BeNull("sem layouts, nenhuma posição vai junto");
        onlySettings.Inputs.Separate.Should().BeTrue("Juntos/Separados é configuração do Inputs");
    }
}

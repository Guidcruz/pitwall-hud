using PitWall.Settings;

namespace PitWall.Settings.Tests;

public class HotkeyTests
{
    [Theory]
    [InlineData("Ctrl+Shift+E", true, true, false, "E")]
    [InlineData("alt + f9", false, false, true, "f9")]
    [InlineData("Ctrl+Shift+1", true, true, false, "1")]
    public void Parse_and_format(string text, bool ctrl, bool shift, bool alt, string key)
    {
        var hotkey = Hotkey.Parse(text);
        hotkey.Should().Be(new Hotkey(ctrl, shift, alt, key));
        Hotkey.Parse(hotkey.ToString()).Should().Be(hotkey);
    }

    [Fact]
    public void Defaults_follow_docs_01()
    {
        var keys = new HotkeySettings();
        keys.Get(HotkeyActions.EditMode).ToString().Should().Be("Ctrl+Shift+E");
        keys.Get(HotkeyActions.HideAll).ToString().Should().Be("Ctrl+Shift+H");
        keys.Get(HotkeyActions.NextProfile).ToString().Should().Be("Ctrl+Shift+P");
        keys.Get(HotkeyActions.StandingsMulticlass).ToString().Should().Be("Ctrl+Shift+M");
        keys.Get(HotkeyActions.Overlay(OverlayIds.Fuel)).ToString().Should().Be("Ctrl+Shift+4");
        keys.Get(HotkeyActions.Overlay(OverlayIds.Sectors)).ToString().Should().Be("Ctrl+Shift+9");
        HotkeyActions.All.Should().HaveCount(13);
    }

    [Fact]
    public void Shift_alone_is_not_a_global_hotkey()
    {
        Hotkey.Parse("Shift+E").IsValid.Should().BeFalse();
        Hotkey.Parse("Alt+E").IsValid.Should().BeTrue();
        Hotkey.None.IsValid.Should().BeFalse();
    }

    [Fact]
    public void Taking_a_combination_frees_it_from_the_other_action()
    {
        var keys = new HotkeySettings().With(HotkeyActions.NextProfile, Hotkey.Parse("Ctrl+Shift+H"));
        keys.Get(HotkeyActions.NextProfile).ToString().Should().Be("Ctrl+Shift+H");
        keys.Get(HotkeyActions.HideAll).IsNone.Should().BeTrue();

        // Voltar ao padrão não grava nada.
        keys.With(HotkeyActions.NextProfile, Hotkey.Parse("Ctrl+Shift+P")).Bindings.Should().ContainKey(HotkeyActions.HideAll)
            .And.NotContainKey(HotkeyActions.NextProfile);
    }
}

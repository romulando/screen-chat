using System.Windows.Input;
using ScreenChat.Services;

namespace ScreenChat.Tests;

public class HotkeyTests
{
    [Theory]
    [InlineData("Ctrl + Alt + H")]
    [InlineData("Ctrl + Shift + 5")]
    [InlineData("Alt + Num 3")]
    [InlineData("F9")]
    public void ParseAndFormatRoundTrip(string text)
    {
        Assert.True(Hotkey.TryParse(text, out var hotkey));
        Assert.Equal(text, hotkey.ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("H")]
    [InlineData("Shift + H")]
    [InlineData("Ctrl + Alt")]
    [InlineData("Win + H")]
    [InlineData("Ctrl + 44")]
    public void RejectsInvalid(string text) => Assert.False(Hotkey.TryParse(text, out _));

    [Fact]
    public void DefaultsKeepTheOriginalShortcuts()
    {
        Assert.Equal(new Hotkey(ModifierKeys.Control | ModifierKeys.Alt, Key.H), Hotkey.DefaultTransparent);
        Assert.Equal("Ctrl + Alt + A", new AppConfig().FocusHotkey);
    }

    [Fact]
    public void StoreSavesCustomShortcutsAndRepairsDuplicates()
    {
        var directory = Directory.CreateTempSubdirectory("screenchat-test-").FullName;
        try
        {
            var store = new ConfigStore(directory);
            store.Save(new AppConfig { TransparentHotkey = "Ctrl + Alt + T", FocusHotkey = "F8" });
            Assert.Equal("Ctrl + Alt + T", store.Load().TransparentHotkey);
            Assert.Equal("F8", store.Load().FocusHotkey);

            store.Save(new AppConfig { TransparentHotkey = "F8", FocusHotkey = "F8" });
            Assert.Equal("Ctrl + Alt + H", store.Load().TransparentHotkey);
            Assert.Equal("Ctrl + Alt + A", store.Load().FocusHotkey);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}

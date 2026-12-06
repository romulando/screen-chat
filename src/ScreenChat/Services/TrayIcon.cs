using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace ScreenChat.Services;

public sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon _icon;
    private readonly Forms.ContextMenuStrip _menu;

    public TrayIcon(Action toggleTransparent, Action minimize, Action show, Action exit)
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("", null, (_, _) => toggleTransparent());
        menu.Items.Add("", null, (_, _) => minimize());
        menu.Items.Add("", null, (_, _) => show());
        menu.Items.Add("", null, (_, _) => exit());
        _menu = menu;
        Localize();

        using var stream = System.Windows.Application
            .GetResourceStream(new Uri("pack://application:,,,/Assets/icon.ico"))!.Stream;

        _icon = new Forms.NotifyIcon
        {
            Icon = new Drawing.Icon(stream, Forms.SystemInformation.SmallIconSize),
            Text = "Screen Chat",
            ContextMenuStrip = menu,
            Visible = true
        };

        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left) show();
        };
    }

    /// <summary>Reescreve o menu no idioma atual.</summary>
    public void Localize()
    {
        string[] keys = ["Tray.Toggle", "Tray.Minimize", "Tray.Open", "Tray.Exit"];
        for (var i = 0; i < keys.Length; i++) _menu.Items[i].Text = Loc.T(keys[i]);
    }

    public void Notify(string message) =>
        _icon.ShowBalloonTip(5000, "Screen Chat", message, Forms.ToolTipIcon.Warning);

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
    }
}

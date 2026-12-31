using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using PitWall.UI.Localization;
using Forms = System.Windows.Forms;

namespace PitWall.App.Services;

/// <summary>
/// Ícone na bandeja do sistema (docs/03 §Estrutura geral): Abrir, Modo edição, Esconder overlays, Perfil ▸, Sair.
/// O menu é montado na hora de abrir, já com o perfil ativo e o idioma atual.
/// </summary>
public sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon _icon;
    private readonly Icon _image;
    private readonly Callbacks _callbacks;
    private Action? _noticeClick;

    /// <param name="ProfileNames">Perfis em ordem e qual está ativo.</param>
    public sealed record Callbacks(
        Action Open,
        Action ToggleEditMode,
        Func<bool> IsEditMode,
        Action ToggleHideAll,
        Func<bool> IsHidingAll,
        Func<(IReadOnlyList<string> Names, string Active)> ProfileNames,
        Action<string> SwitchProfile,
        Action Exit);

    public TrayIcon(Callbacks callbacks)
    {
        _callbacks = callbacks;
        _image = CreateIcon();
        _icon = new Forms.NotifyIcon
        {
            Icon = _image,
            Text = "PitWall HUD",
            ContextMenuStrip = new Forms.ContextMenuStrip(),
            Visible = true,
        };
        _icon.ContextMenuStrip.Opening += (_, _) => BuildMenu();
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left)
                _callbacks.Open();
        };
        _icon.BalloonTipClicked += (_, _) => _noticeClick?.Invoke();
    }

    /// <summary>Aviso do Windows saindo do ícone (ex.: atualização pronta). Quem chama garante que não é durante o jogo.</summary>
    public void ShowNotice(string title, string text, Action? onClick)
    {
        _noticeClick = onClick;
        _icon.ShowBalloonTip(10_000, title, text, Forms.ToolTipIcon.Info);
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.ContextMenuStrip?.Dispose();
        _icon.Dispose();
        _image.Dispose();
    }

    private void BuildMenu()
    {
        var loc = Loc.Instance;
        var menu = _icon.ContextMenuStrip!;
        menu.Items.Clear();

        var open = new Forms.ToolStripMenuItem(loc["Tray.Open"], null, (_, _) => _callbacks.Open());
        open.Font = new Font(open.Font, System.Drawing.FontStyle.Bold);
        menu.Items.Add(open);
        menu.Items.Add(new Forms.ToolStripMenuItem(loc["Head.EditMode"], null, (_, _) => _callbacks.ToggleEditMode())
        {
            Checked = _callbacks.IsEditMode(),
            ShortcutKeyDisplayString = "Ctrl+Shift+E",
        });
        menu.Items.Add(new Forms.ToolStripMenuItem(loc["Tray.HideOverlays"], null, (_, _) => _callbacks.ToggleHideAll())
        {
            Checked = _callbacks.IsHidingAll(),
            ShortcutKeyDisplayString = "Ctrl+Shift+H",
        });

        var profiles = new Forms.ToolStripMenuItem(loc["Tray.Profile"]);
        var (names, active) = _callbacks.ProfileNames();
        foreach (var name in names)
        {
            var target = name;
            profiles.DropDownItems.Add(new Forms.ToolStripMenuItem(name, null, (_, _) => _callbacks.SwitchProfile(target))
            {
                Checked = string.Equals(name, active, StringComparison.CurrentCultureIgnoreCase),
            });
        }
        menu.Items.Add(profiles);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(new Forms.ToolStripMenuItem(loc["Tray.Exit"], null, (_, _) => _callbacks.Exit()));
    }

    /// <summary>O logo (quadrado na cor principal com três linhas) desenhado na hora, sem arquivo de ícone.</summary>
    private static Icon CreateIcon()
    {
        using var bitmap = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var path = new GraphicsPath();
            const int r = 7;
            path.AddArc(1, 1, r * 2, r * 2, 180, 90);
            path.AddArc(31 - r * 2, 1, r * 2, r * 2, 270, 90);
            path.AddArc(31 - r * 2, 31 - r * 2, r * 2, r * 2, 0, 90);
            path.AddArc(1, 31 - r * 2, r * 2, r * 2, 90, 90);
            path.CloseFigure();
            using var fill = new SolidBrush(Color.FromArgb(0xFF, 0x6A, 0x2B));
            g.FillPath(fill, path);
            using var pen = new Pen(Color.FromArgb(0x2B, 0x0E, 0x04), 3.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(pen, 8, 10, 24, 10);
            g.DrawLine(pen, 8, 16, 18, 16);
            g.DrawLine(pen, 8, 22, 24, 22);
        }
        var handle = bitmap.GetHicon();
        try
        {
            using var temp = Icon.FromHandle(handle);
            return (Icon)temp.Clone();
        }
        finally
        {
            DestroyIcon(handle);
        }
    }

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(nint handle);
}

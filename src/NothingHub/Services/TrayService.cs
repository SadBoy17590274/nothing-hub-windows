using System;
using System.Drawing;
using System.Windows.Forms;
using NothingHub.Config;

namespace NothingHub.Services;

public sealed class TrayService : IDisposable
{
    private NotifyIcon? _notifyIcon;
    private ContextMenuStrip? _menu;
    private string _balloonTitle = "Nothing Hub";
    private string _balloonText = "";
    private bool _balloonShown;

    public void Install(AppConfig config, Icon icon, Action open, Action exit)
    {
        _balloonTitle = config.Texts.Tray.BalloonTitle;
        _balloonText = config.Texts.Tray.BalloonText;
        _menu = new ContextMenuStrip();
        var openItem = new ToolStripMenuItem(config.Texts.Tray.Open);
        openItem.Click += (_, _) => open();
        _menu.Items.Add(openItem);
        _menu.Items.Add(new ToolStripSeparator());
        var exitItem = new ToolStripMenuItem(config.Texts.Tray.Exit);
        exitItem.Click += (_, _) => exit();
        _menu.Items.Add(exitItem);
        var tooltip = config.Texts.Tray.Tooltip;
        if (tooltip.Length > 60) tooltip = tooltip.Substring(0, 60);
        _notifyIcon = new NotifyIcon
        {
            Icon = icon,
            Text = tooltip,
            Visible = true,
            ContextMenuStrip = _menu
        };
        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) open();
        };
        _notifyIcon.DoubleClick += (_, _) => open();
    }

    public void ShowBalloon()
    {
        if (_notifyIcon is null || _balloonShown) return;
        _balloonShown = true;
        _notifyIcon.ShowBalloonTip(2500, _balloonTitle, _balloonText, ToolTipIcon.Info);
    }

    public void Dispose()
    {
        if (_notifyIcon is not null)
        {
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            _notifyIcon = null;
        }
        _menu?.Dispose();
        _menu = null;
    }
}

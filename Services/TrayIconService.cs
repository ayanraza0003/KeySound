using System.Drawing;
using System.Drawing.Drawing2D;
using Forms = System.Windows.Forms;

namespace KeySound.Services;

internal sealed class TrayIconService : IDisposable
{
    private readonly Forms.NotifyIcon _notifyIcon;
    private readonly Forms.ToolStripMenuItem _toggleEnabledItem;
    private readonly Forms.ToolStripMenuItem _activeProfileItem;
    private readonly Icon _appIcon;
    private bool _disposed;

    public TrayIconService()
    {
        _appIcon = CreateKeySoundIcon();

        var menu = new Forms.ContextMenuStrip();
        var openItem = new Forms.ToolStripMenuItem("Open KeySound");
        openItem.Font = new Font(openItem.Font, FontStyle.Bold);
        openItem.Click += (_, _) => ShowWindowRequested?.Invoke(this, EventArgs.Empty);

        _toggleEnabledItem = new Forms.ToolStripMenuItem("Sounds Enabled") { Checked = true };
        _toggleEnabledItem.Click += (_, _) => ToggleSoundsRequested?.Invoke(this, EventArgs.Empty);

        _activeProfileItem = new Forms.ToolStripMenuItem("Profile: Default") { Enabled = false };

        var exitItem = new Forms.ToolStripMenuItem("Exit KeySound");
        exitItem.Click += (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty);

        menu.Items.Add(openItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(_toggleEnabledItem);
        menu.Items.Add(_activeProfileItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(exitItem);

        _notifyIcon = new Forms.NotifyIcon
        {
            Icon = _appIcon,
            Text = "KeySound — Active",
            ContextMenuStrip = menu,
            Visible = true
        };

        _notifyIcon.DoubleClick += (_, _) => ShowWindowRequested?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? ShowWindowRequested;
    public event EventHandler? ToggleSoundsRequested;
    public event EventHandler? ExitRequested;

    public void UpdateState(bool globalEnabled, string activeProfileName)
    {
        if (_disposed)
        {
            return;
        }

        _toggleEnabledItem.Checked = globalEnabled;
        _toggleEnabledItem.Text = globalEnabled ? "Sounds Enabled" : "Sounds Muted";
        _activeProfileItem.Text = $"Profile: {activeProfileName}";

        var tooltip = $"KeySound — {(globalEnabled ? "Active" : "Muted")} ({activeProfileName})";
        _notifyIcon.Text = tooltip.Length > 63 ? tooltip[..63] : tooltip;
    }

    public void ShowMinimizedNotification()
    {
        if (_disposed)
        {
            return;
        }

        _notifyIcon.ShowBalloonTip(
            1800,
            "KeySound is active in the system tray",
            "Key sounds continue in the background. Mute before closing (or click Exit here) to quit completely.",
            Forms.ToolTipIcon.Info);
    }

    private static Icon CreateKeySoundIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        using var bgBrush = new LinearGradientBrush(
            new Rectangle(2, 2, 28, 28),
            Color.FromArgb(124, 92, 255),
            Color.FromArgb(72, 128, 255),
            45f);
        using var borderPen = new Pen(Color.FromArgb(205, 190, 255), 1.5f);
        using var path = RoundedRect(new Rectangle(2, 2, 28, 28), 7);
        g.FillPath(bgBrush, path);
        g.DrawPath(borderPen, path);

        using var font = new Font("Segoe UI", 14, FontStyle.Bold, GraphicsUnit.Pixel);
        using var textBrush = new SolidBrush(Color.White);
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString("K", font, textBrush, new RectangleF(2, 2, 28, 28), sf);

        var hIcon = bmp.GetHicon();
        try
        {
            using var temp = Icon.FromHandle(hIcon);
            return (Icon)temp.Clone();
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }

    private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
    {
        var d = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _appIcon.Dispose();
    }
}

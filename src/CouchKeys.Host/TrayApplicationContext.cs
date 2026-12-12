using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CouchKeys.Host;

/// <summary>
/// Tray icon: a couch that turns green while a dashboard is connected, plus the connected
/// iPad names in the tooltip, the dashboard address, pairing, the paired iPads, and Exit.
/// </summary>
internal sealed class TrayApplicationContext : ApplicationContext
{
    // NotifyIcon.Text is limited to 63 characters.
    private const int MaxTooltipLength = 63;

    private const string DesignerExecutable = "CouchKeys.Designer.exe";

    private static readonly Color IdleColor = Color.FromArgb(0x8A, 0x94, 0xA6);
    private static readonly Color ConnectedColor = Color.FromArgb(0x2E, 0xB8, 0x5C);

    private readonly DashboardServer _server;
    private readonly PairingService _pairing;
    private readonly NotifyIcon _icon;
    private readonly Icon _idleIcon;
    private readonly Icon _connectedIcon;
    private readonly ToolStripMenuItem _pairedMenu;
    private PairingForm? _pairingForm;

    // Hidden control used to marshal connection-change events onto the UI thread.
    private readonly Control _uiMarshal = new();

    public TrayApplicationContext(DashboardServer server, PairingService pairing, string dashboardUrl)
    {
        _server = server;
        _pairing = pairing;
        _ = _uiMarshal.Handle;

        _idleIcon = CreateCouchIcon(IdleColor);
        _connectedIcon = CreateCouchIcon(ConnectedColor);

        _pairedMenu = new ToolStripMenuItem("Paired iPads");
        _pairedMenu.DropDownOpening += (_, _) => RebuildPairedMenu();

        var menu = new ContextMenuStrip();
        menu.Items.Add(new ToolStripMenuItem($"Dashboard: {dashboardUrl}") { Enabled = false });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Pair an iPad...", null, (_, _) => ShowPairing());
        menu.Items.Add(_pairedMenu);
        menu.Items.Add("Repair firewall rule...", null, (_, _) => RepairFirewall());
        menu.Items.Add("Launch Designer", null, (_, _) => LaunchDesigner());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => ExitThread());

        _icon = new NotifyIcon
        {
            ContextMenuStrip = menu,
            Visible = true,
        };

        _server.ConnectionsChanged += (_, _) => _uiMarshal.BeginInvoke(new Action(UpdateStatus));
        UpdateStatus();
    }

    private void UpdateStatus()
    {
        var names = _server.ConnectedNames;
        if (names.Length == 0)
        {
            _icon.Icon = _idleIcon;
            _icon.Text = "CouchKeys: no iPad connected";
            return;
        }

        _icon.Icon = _connectedIcon;
        _icon.Text = Truncate($"{string.Join(", ", names)} connected");
    }

    private void ShowPairing()
    {
        if (_pairingForm is { IsDisposed: false })
        {
            _pairingForm.Activate();
            return;
        }

        _pairingForm = new PairingForm(_pairing);
        _pairingForm.Show();
    }

    /// <summary>Lists each paired iPad. Choosing one removes it, so it has to pair again.</summary>
    private void RebuildPairedMenu()
    {
        _pairedMenu.DropDownItems.Clear();

        var devices = _pairing.Devices;
        if (devices.Length == 0)
        {
            _pairedMenu.DropDownItems.Add(new ToolStripMenuItem("No iPads paired yet") { Enabled = false });
            return;
        }

        foreach (var device in devices)
        {
            var item = new ToolStripMenuItem($"Remove {device.Name}  (paired {device.PairedUtc.ToLocalTime():d})");
            var id = device.Id;
            var name = device.Name;
            item.Click += (_, _) => ConfirmRemove(id, name);
            _pairedMenu.DropDownItems.Add(item);
        }
    }

    private void ConfirmRemove(string id, string name)
    {
        var answer = MessageBox.Show(
            $"Remove {name}? It will stop controlling this PC and will need to pair again.",
            "CouchKeys Host",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);
        if (answer == DialogResult.Yes)
        {
            // Its open connection closes on its next message, within one heartbeat.
            _pairing.Revoke(id);
            UpdateStatus();
        }
    }

    /// <summary>Starts the Designer that is installed in the same folder as the Host.</summary>
    private static void LaunchDesigner()
    {
        var path = Path.Combine(AppContext.BaseDirectory, DesignerExecutable);
        if (!File.Exists(path))
        {
            MessageBox.Show(
                $"CouchKeys Designer was not found next to CouchKeys.\n\n{path}",
                "CouchKeys",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "CouchKeys Designer could not be started.\n\n" + ex.Message,
                "CouchKeys",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    /// <summary>Recreates the firewall rule after a move or an upgrade. Windows asks for permission once.</summary>
    private void RepairFirewall()
    {
        var result = LocalNetwork.RunElevated(LocalNetwork.RepairFirewallArgument);
        if (result is null)
        {
            MessageBox.Show(
                "The firewall rule was not changed because the permission prompt was declined.",
                "CouchKeys Host",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
        else if (result == 0)
        {
            MessageBox.Show(
                "The CouchKeys firewall rule is in place for Private networks.",
                "CouchKeys Host",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        else
        {
            MessageBox.Show(
                "Windows Firewall would not accept the CouchKeys rule. Add an inbound allow rule for TCP port 5055 on Private networks.",
                "CouchKeys Host",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private static string Truncate(string text) =>
        text.Length <= MaxTooltipLength ? text : text[..(MaxTooltipLength - 3)] + "...";

    /// <summary>Draws a couch silhouette in the given color.</summary>
    private static Icon CreateCouchIcon(Color color)
    {
        using var bitmap = new Bitmap(32, 32, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bitmap))
        using (var brush = new SolidBrush(color))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            FillRounded(g, brush, 6, 3, 20, 13, 4);   // backrest
            FillRounded(g, brush, 1, 12, 8, 13, 3);   // left arm
            FillRounded(g, brush, 23, 12, 8, 13, 3);  // right arm
            FillRounded(g, brush, 3, 14, 26, 9, 3);   // seat
            g.FillRectangle(brush, 5, 22, 4, 5);      // left leg
            g.FillRectangle(brush, 23, 22, 4, 5);     // right leg
        }

        return ToIcon(bitmap);
    }

    private static void FillRounded(Graphics g, Brush brush, float x, float y, float width, float height, float radius)
    {
        var d = radius * 2;
        using var path = new GraphicsPath();
        path.AddArc(x, y, d, d, 180, 90);
        path.AddArc(x + width - d, y, d, d, 270, 90);
        path.AddArc(x + width - d, y + height - d, d, d, 0, 90);
        path.AddArc(x, y + height - d, d, d, 90, 90);
        path.CloseFigure();
        g.FillPath(brush, path);
    }

    /// <summary>Copies the bitmap into an icon that owns its own handle, then frees the temporary handle.</summary>
    private static Icon ToIcon(Bitmap bitmap)
    {
        var handle = bitmap.GetHicon();
        try
        {
            using var temporary = Icon.FromHandle(handle);
            return (Icon)temporary.Clone();
        }
        finally
        {
            DestroyIcon(handle);
        }
    }

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr handle);

    protected override void ExitThreadCore()
    {
        _pairingForm?.Close();
        _icon.Visible = false;
        _icon.Dispose();
        _idleIcon.Dispose();
        _connectedIcon.Dispose();
        _uiMarshal.Dispose();
        base.ExitThreadCore();
    }
}

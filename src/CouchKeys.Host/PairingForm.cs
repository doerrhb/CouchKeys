using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace CouchKeys.Host;

/// <summary>
/// Shows the six-digit pairing code and counts down its lifetime. Closes itself once an iPad pairs.
/// </summary>
internal sealed class PairingForm : Form
{
    private readonly PairingService _pairing;
    private readonly int _devicesBefore;
    private readonly Label _code = new();
    private readonly Label _status = new();
    private readonly Button _newCode = new();
    private readonly System.Windows.Forms.Timer _tick = new() { Interval = 1000 };
    private int _secondsUntilClose = -1;

    public PairingForm(PairingService pairing)
    {
        _pairing = pairing;
        _devicesBefore = pairing.Devices.Length;

        Text = "Pair an iPad";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(420, 260);
        Font = new Font("Segoe UI", 9f);

        var intro = new Label
        {
            Text = "On the iPad, open the CouchKeys dashboard and enter this code:",
            AutoSize = false,
            Location = new Point(20, 16),
            Size = new Size(380, 36),
        };

        _code.Font = new Font("Consolas", 40f, FontStyle.Bold);
        _code.TextAlign = ContentAlignment.MiddleCenter;
        _code.Location = new Point(20, 56);
        _code.Size = new Size(380, 78);

        _status.AutoSize = false;
        _status.TextAlign = ContentAlignment.MiddleCenter;
        _status.Location = new Point(20, 140);
        _status.Size = new Size(380, 60);

        _newCode.Text = "New code";
        _newCode.Location = new Point(20, 210);
        _newCode.Size = new Size(120, 30);
        _newCode.Click += (_, _) => MakeCode();

        var close = new Button { Text = "Close", Location = new Point(280, 210), Size = new Size(120, 30) };
        close.Click += (_, _) => Close();

        Controls.AddRange(new Control[] { intro, _code, _status, _newCode, close });
        AcceptButton = close;

        _tick.Tick += (_, _) =>
        {
            if (_secondsUntilClose > 0 && --_secondsUntilClose == 0)
            {
                Close();
                return;
            }

            RefreshView();
        };
        _tick.Start();

        MakeCode();
    }

    private void MakeCode()
    {
        _pairing.NewCode();
        RefreshView();
    }

    private void RefreshView()
    {
        // Devices are listed oldest first, so the newest pairing is the last entry.
        var devices = _pairing.Devices;
        if (devices.Length > _devicesBefore)
        {
            _code.Text = "";
            _status.Text = $"{devices[^1].Name} is paired.";
            _newCode.Enabled = false;
            if (_secondsUntilClose < 0)
            {
                _secondsUntilClose = 3;
            }

            return;
        }

        var active = _pairing.ActiveCode;
        if (active is null)
        {
            _code.Text = "------";
            _status.Text = "This code expired or was used up. Choose New code for a fresh one.";
            _newCode.Enabled = true;
            return;
        }

        _code.Text = active.Code.Insert(3, " ");
        var left = active.ExpiresUtc - DateTime.UtcNow;
        var attemptsText = active.AttemptsLeft == 1 ? "1 wrong try left" : $"{active.AttemptsLeft} wrong tries left";
        _status.Text = $"Expires in {Math.Max(0, (int)left.TotalMinutes)}:{Math.Max(0, left.Seconds):00}  ·  {attemptsText}";
        _newCode.Enabled = true;
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        RefreshView();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _tick.Stop();
        _tick.Dispose();
        base.OnFormClosed(e);
    }
}

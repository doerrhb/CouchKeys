using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Windows.Forms;

namespace CouchKeys.Host;

internal static class Program
{
    private const int Port = 5055;

    [STAThread]
    private static int Main(string[] args)
    {
        // Elevated firewall helpers: they change only the CouchKeys rule and exit without showing any UI.
        if (args.Length > 0 && args[0] == LocalNetwork.RepairFirewallArgument)
        {
            return LocalNetwork.RepairFirewallRule(Port);
        }

        if (args.Length > 0 && args[0] == LocalNetwork.RemoveFirewallArgument)
        {
            return LocalNetwork.RemoveFirewallRule();
        }

        Application.SetHighDpiMode(HighDpiMode.SystemAware);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        var keys = new KeyboardOutput();
        var pairing = new PairingService(Path.Combine(AppContext.BaseDirectory, "Settings", "paired-devices.json"));
        var server = new DashboardServer(keys, pairing, Port);

        try
        {
            server.Start();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"CouchKeys could not start the dashboard server on port {Port}.\n\n{ex.Message}",
                "CouchKeys Host",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return 1;
        }

        try
        {
            Application.Run(new TrayApplicationContext(server, pairing, $"http://{LanAddress()}:{Port}"));
        }
        finally
        {
            keys.ReleaseAll();
            server.Stop();
        }

        return 0;
    }

    private static string LanAddress()
    {
        foreach (var address in Dns.GetHostEntry(Dns.GetHostName()).AddressList)
        {
            if (address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(address))
            {
                return address.ToString();
            }
        }

        return "localhost";
    }
}

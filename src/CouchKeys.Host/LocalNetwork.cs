using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace CouchKeys.Host;

/// <summary>
/// Rules that keep CouchKeys reachable only from this PC and the local network, never the internet.
/// </summary>
internal static class LocalNetwork
{
    /// <summary>True for loopback, private IPv4 (RFC 1918), link-local, and IPv6 unique-local/link-local addresses.</summary>
    public static bool IsLocalAddress(IPAddress? address)
    {
        if (address is null)
        {
            return false;
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (IPAddress.IsLoopback(address))
        {
            return true;
        }

        var b = address.GetAddressBytes();
        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            return b[0] == 10
                || (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
                || (b[0] == 192 && b[1] == 168)
                || (b[0] == 169 && b[1] == 254);
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            return (b[0] & 0xFE) == 0xFC                     // fc00::/7 unique local
                || (b[0] == 0xFE && (b[1] & 0xC0) == 0x80);   // fe80::/10 link local
        }

        return false;
    }

    /// <summary>
    /// True when a Host header or Origin value names this PC (its own LAN address, or localhost) on the Host port.
    /// Checking the name blocks DNS-rebinding pages, which reach this PC under their own domain name.
    /// </summary>
    public static bool IsOwnAddress(string? hostAndPort, int port)
    {
        if (string.IsNullOrWhiteSpace(hostAndPort) || !Uri.TryCreate("http://" + StripScheme(hostAndPort), UriKind.Absolute, out var uri))
        {
            return false;
        }

        if (uri.Port != port)
        {
            return false;
        }

        var host = uri.Host.Trim('[', ']');
        if (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return IPAddress.TryParse(host, out var ip) && (IPAddress.IsLoopback(ip) || OwnAddresses().Contains(ip));
    }

    /// <summary>Every unicast address on this PC's active network adapters.</summary>
    public static HashSet<IPAddress> OwnAddresses()
    {
        var result = new HashSet<IPAddress>();
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up)
            {
                continue;
            }

            foreach (var unicast in nic.GetIPProperties().UnicastAddresses)
            {
                result.Add(unicast.Address);
            }
        }

        return result;
    }

    /// <summary>Hidden switch: replace the CouchKeys firewall rule. Run elevated by the installer or the tray.</summary>
    public const string RepairFirewallArgument = "--firewall-repair";

    /// <summary>Hidden switch: delete the CouchKeys firewall rule. Run elevated by the uninstaller.</summary>
    public const string RemoveFirewallArgument = "--firewall-remove";

    /// <summary>The only Windows Firewall rule CouchKeys ever creates or deletes.</summary>
    public const string FirewallRuleName = "CouchKeys Host";

    /// <summary>
    /// Recreates the inbound rule: TCP on <paramref name="port"/>, Private profile only, local subnet only.
    /// Never opens the port to Public networks. Requires elevation. Returns the netsh exit code.
    /// </summary>
    public static int RepairFirewallRule(int port)
    {
        RemoveFirewallRule();
        return Netsh(
            "advfirewall", "firewall", "add", "rule",
            $"name={FirewallRuleName}", "dir=in", "action=allow", "protocol=TCP",
            $"localport={port}", "profile=private", "remoteip=localsubnet",
            $"program={ExecutablePath}", "enable=yes",
            "description=Lets iPads on your local network control CouchKeys Host. Never Public networks.");
    }

    /// <summary>Deletes the CouchKeys rule if it exists. Requires elevation. A missing rule is not an error.</summary>
    public static int RemoveFirewallRule() =>
        Netsh("advfirewall", "firewall", "delete", "rule", $"name={FirewallRuleName}");

    /// <summary>
    /// Starts this program elevated (one UAC prompt) with a switch above. Returns its exit code,
    /// or null when the user declined the prompt.
    /// </summary>
    public static int? RunElevated(string argument)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(ExecutablePath, argument)
            {
                Verb = "runas",
                UseShellExecute = true,
                WindowStyle = ProcessWindowStyle.Hidden,
            });
            if (process is null)
            {
                return null;
            }

            process.WaitForExit();
            return process.ExitCode;
        }
        catch (Win32Exception)
        {
            return null;
        }
    }

    private static string ExecutablePath => Path.Combine(AppContext.BaseDirectory, "CouchKeys.Host.exe");

    /// <summary>Runs netsh without a window. Returns netsh's exit code, or -1 if it could not start.</summary>
    private static int Netsh(params string[] args)
    {
        var info = new ProcessStartInfo("netsh.exe")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var arg in args)
        {
            info.ArgumentList.Add(arg);
        }

        try
        {
            using var process = Process.Start(info)!;
            process.WaitForExit();
            return process.ExitCode;
        }
        catch (Win32Exception)
        {
            return -1;
        }
    }

    /// <summary>Origin is "scheme://host:port". Only the host:port part is checked, so "http://" is removed first.</summary>
    private static string StripScheme(string value)
    {
        var i = value.IndexOf("://", StringComparison.Ordinal);
        return i >= 0 ? value[(i + 3)..] : value;
    }
}

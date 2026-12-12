using System;
using System.ComponentModel;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;

namespace CouchKeys.Designer;

/// <summary>
/// Hosts the designer UI (Web\designer.html) in WebView2 and handles file access on its behalf.
/// The page sends requests as JSON messages; the window replies with load, saved, new, or error.
/// </summary>
public partial class MainWindow : Window
{
    private const string VirtualHost = "couchkeys.designer";

    private string? _path;
    private bool _dirty;

    public MainWindow()
    {
        InitializeComponent();
        Loaded += async (_, _) => await InitializeWebAsync();
    }

    private async Task InitializeWebAsync()
    {
        try
        {
            // The install folder is read-only for normal users (Program Files), so WebView2's
            // data folder goes under this user's local app data instead of next to the exe.
            var userData = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "CouchKeys", "WebView2");
            var environment = await CoreWebView2Environment.CreateAsync(null, userData);
            await Web.EnsureCoreWebView2Async(environment);
            var core = Web.CoreWebView2;
            core.SetVirtualHostNameToFolderMapping(
                VirtualHost,
                Path.Combine(AppContext.BaseDirectory, "Web"),
                CoreWebView2HostResourceAccessKind.Allow);
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.WebMessageReceived += OnWebMessage;
            core.DocumentTitleChanged += (_, _) => Title = core.DocumentTitle;
            core.Navigate($"https://{VirtualHost}/designer.html");
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                "The designer needs the Microsoft Edge WebView2 Runtime.\n\n" + ex.Message,
                "CouchKeys Designer",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Close();
        }
    }

    private void OnWebMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        var message = JsonNode.Parse(e.WebMessageAsJson) as JsonObject;
        var type = message?["type"] is JsonValue t && t.TryGetValue<string>(out var s) ? s : null;

        switch (type)
        {
            case "requestNew":
                if (ConfirmDiscard())
                {
                    _path = null;
                    Send(new JsonObject { ["type"] = "new" });
                }
                break;

            case "requestOpen":
                if (ConfirmDiscard()) OpenWithDialog();
                break;

            case "requestSave":
                Save(message!["saveAs"]?.GetValue<bool>() ?? false, message["profile"]);
                break;

            case "dirty":
                _dirty = message?["dirty"]?.GetValue<bool>() ?? false;
                break;
        }
    }

    private void OpenWithDialog()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Open game profile",
            Filter = $"Game profile ({ProfileStore.FileName})|{ProfileStore.FileName}|JSON files (*.json)|*.json",
        };
        if (dialog.ShowDialog(this) == true) LoadFile(dialog.FileName);
    }

    private void LoadFile(string path)
    {
        try
        {
            var profile = ProfileStore.Read(path);
            _path = path;
            Send(new JsonObject { ["type"] = "load", ["profile"] = profile, ["path"] = path });
        }
        catch (Exception ex) when (ex is IOException or JsonException or InvalidDataException or UnauthorizedAccessException)
        {
            SendError($"Could not open {Path.GetFileName(path)}: {ex.Message}");
        }
    }

    private void Save(bool saveAs, JsonNode? profile)
    {
        if (profile is null)
        {
            SendError("Nothing to save.");
            return;
        }

        var target = _path;
        if (saveAs || target is null)
        {
            var dialog = new SaveFileDialog
            {
                Title = "Save game profile",
                FileName = ProfileStore.FileName,
                Filter = $"Game profile ({ProfileStore.FileName})|{ProfileStore.FileName}|JSON files (*.json)|*.json",
                OverwritePrompt = true,
            };
            if (dialog.ShowDialog(this) != true) return;
            target = dialog.FileName;
        }

        try
        {
            ProfileStore.Write(target, profile);
            _path = target;
            Send(new JsonObject { ["type"] = "saved", ["path"] = target });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            SendError($"Could not save: {ex.Message}");
        }
    }

    private bool ConfirmDiscard() =>
        !_dirty || MessageBox.Show(
            this,
            "Discard unsaved changes?",
            "CouchKeys Designer",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning) == MessageBoxResult.Yes;

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!ConfirmDiscard()) e.Cancel = true;
        base.OnClosing(e);
    }

    private void SendError(string message) =>
        Send(new JsonObject { ["type"] = "error", ["message"] = message });

    private void Send(JsonObject message) =>
        Web.CoreWebView2?.PostWebMessageAsJson(message.ToJsonString());
}

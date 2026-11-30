using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Net;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32; // Registry

namespace NetRadio.cls;

internal partial class Utilities // internal is standard
{
    [GeneratedRegex(@"[\[{].*\||[\[{](.*)[]}]")]
    private static partial Regex LongCaptionRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex MultipleSpacesRegex();

    [GeneratedRegex(@"[\[{]([^\]|}]*)\|.*[]}]")]
    private static partial Regex ShortCaptionPart1Regex();

    [GeneratedRegex(@"[\[{][^\]|}]*[]}]")]
    private static partial Regex RemoveBracketsRegex();

    [GeneratedRegex(@"(.+? .+?) ")]
    private static partial Regex TruncateAfterSecondSpaceRegex();

    private const string runLocation = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static readonly List<string> TaskNames = ["Start playing", "Stop playing", "Start recording", "Stop recording", "Put PC to sleep", "Hibernate PC", "Shut down PC"];

    /// <summary>Führt einen übersetzt angezeigten Task-Namen auf den englischen Speichernamen zurück —
    /// in der Config und in tableActions stehen die Task-Namen immer englisch.</summary>
    internal static string TaskNameFromDisplay(string display)
    {
        foreach (var name in TaskNames) { if (Lng.T(name) == display) { return name; } }
        return display; // unbekannter Text (z. B. aus einer Alt-Konfiguration): unverändert übernehmen
    }

    internal static void MsgTaskDialog(IWin32Window? owner, string heading, string message = "", TaskDialogIcon? icon = null)
    {
        icon ??= TaskDialogIcon.Error;
        TaskDialogPage page = new() { Caption = Application.ProductName, Heading = heading, SizeToContent = true, Text = message, Icon = icon, AllowCancel = true, Buttons = { TaskDialogButton.OK } };
        if (owner != null) { TaskDialog.ShowDialog(owner, page); }
        else { TaskDialog.ShowDialog(page); }
    }

    internal static void MsgTaskDialogTimeout(IWin32Window? owner, string heading, string text, int seconds, TaskDialogIcon? icon = null)
    {
        icon ??= TaskDialogIcon.Information;
        var btnOK = TaskDialogButton.OK;
        TaskDialogPage page = new()
        {
            Caption = Application.ProductName,
            Heading = heading,
            Text = text + "\n\n" + string.Format(Lng.T("(Closing in {0} s)"), seconds), // Initialer Text
            Icon = icon,
            Buttons = { btnOK },
            DefaultButton = btnOK,
            SizeToContent = true
        };
        using System.Windows.Forms.Timer timer = new() { Interval = 1000 };
        var remainingSeconds = seconds;
        page.Created += (s, e) => { timer.Start(); };
        page.Destroyed += (s, e) => { timer.Stop(); };
        timer.Tick += (s, e) =>
        {
            remainingSeconds--;
            if (remainingSeconds <= 0)
            {
                timer.Stop();
                if (page.BoundDialog != null) { btnOK.PerformClick(); }
            }
            else { page.Text = text + "\n\n" + string.Format(Lng.T("(Closing in {0} s)"), remainingSeconds); }
        };
        if (owner == null) { TaskDialog.ShowDialog(page); }
        else { TaskDialog.ShowDialog(owner, page); }
    }

    internal static bool IsActionCancelled(IWin32Window? owner, string heading, string text, int seconds, TaskDialogIcon? icon = null)
    {
        icon ??= TaskDialogIcon.Information;
        var btnOK = TaskDialogButton.OK;
        var btnCancel = TaskDialogButton.Cancel;
        TaskDialogPage page = new()
        {
            Caption = Application.ProductName,
            Heading = heading,
            Text = text + "\n\n" + string.Format(Lng.T("(Auto-confirm in {0} s)"), seconds),
            Icon = icon, // Hier wird das Icon gesetzt
            Buttons = { btnOK, btnCancel },
            DefaultButton = btnCancel,
            SizeToContent = true
        };
        using System.Windows.Forms.Timer timer = new() { Interval = 1000 };
        var remaining = seconds;
        page.Created += (s, e) => timer.Start();
        page.Destroyed += (s, e) => timer.Stop();
        timer.Tick += (s, e) =>
        {
            remaining--;
            if (remaining <= 0)
            {
                timer.Stop();
                if (page.BoundDialog != null) { btnOK.PerformClick(); }
            }
            else { page.Text = text + "\n\n" + string.Format(Lng.T("(Auto-confirm in {0} s)"), remaining); }
        };
        var result = owner != null ? TaskDialog.ShowDialog(owner, page) : TaskDialog.ShowDialog(page);
        return result == btnCancel;
    }

    public static void ErrTaskDialog(IWin32Window? owner, Exception error, TaskDialogIcon? icon = null)
    {
        icon ??= TaskDialogIcon.Error;
        TaskDialogButton copyButton = new(Lng.T("Copy Details"));
        TaskDialogPage page = new()
        {
            Caption = Application.ProductName,
            Heading = error.GetType().ToString(),
            Text = error.Message,
            Icon = icon,
            Buttons = { TaskDialogButton.OK, copyButton },
            Expander = new TaskDialogExpander()
            {
                Text = $"--- StackTrace ---\n{error}\n\n--- System ---\nOS: {Environment.OSVersion}\nRuntime: {RuntimeInformation.FrameworkDescription}",
                CollapsedButtonText = Lng.T("Show technical details"),
                ExpandedButtonText = Lng.T("Hide details"),
                Position = TaskDialogExpanderPosition.AfterFootnote
            }
        };
        copyButton.Click += (s, e) => { Clipboard.SetText(page.Expander.Text); };
        if (owner is null) { TaskDialog.ShowDialog(page); }
        else { TaskDialog.ShowDialog(owner, page); }
    }

    internal static (bool IsYes, bool IsNo, bool IsCancelled) YesNo_TaskDialog(IWin32Window? owner, string heading, string text, string yes = "", string no = "", bool defBtn = true)
    {
        var yesButton = string.IsNullOrEmpty(yes) ? TaskDialogButton.Yes : new TaskDialogButton(yes);
        var noButton = string.IsNullOrEmpty(no) ? TaskDialogButton.No : new TaskDialogButton(no);
        var page = new TaskDialogPage
        {
            Caption = Application.ProductName,
            Heading = heading,
            Text = text,
            Icon = new TaskDialogIcon(Properties.Resources.question32),
            Buttons = { yesButton, noButton },
            DefaultButton = defBtn ? yesButton : noButton,
            AllowCancel = true,
            SizeToContent = true
        };
        var result = owner is not null ? TaskDialog.ShowDialog(owner, page) : TaskDialog.ShowDialog(page);
        var isYes = result == yesButton;
        var isNo = result == noButton;
        var isCancelled = result == TaskDialogButton.Cancel || (!isYes && !isNo);
        return (isYes, isNo, isCancelled);
    }

    //public static Size GetTargetIconSize(IntPtr hwnd)
    //{
    //    // Zielgröße aus Systemmetrics (Fallback)
    //    var cx = NativeMethods.GetSystemMetrics(NativeMethods.SM_CXICON);
    //    var cy = NativeMethods.GetSystemMetrics(NativeMethods.SM_CYICON);

    //    // Wenn möglich, DPI für das Fenster holen und ggf. anpassen
    //    try
    //    {
    //        var dpi = NativeMethods.GetDpiForWindow(hwnd);
    //        // SM_CXICON/SM_CYICON sind in physischen Pixeln; bei modernen Windows-Versionen
    //        // sind sie bereits DPI-angepasst, aber du kannst hier zusätzliche Logik einbauen.
    //    }
    //    catch { /* GetDpiForWindow kann auf älteren Systemen fehlschlagen */ }
    //    return new Size(cx, cy);
    //}

    //public static IntPtr CreateHIconForTaskbar(Bitmap sourceBitmap, Size targetSize)
    //{
    //    Bitmap bmp;  // Wenn Quelle nicht exakt passt, skaliere mit hoher Qualität
    //    if (sourceBitmap.Width == targetSize.Width && sourceBitmap.Height == targetSize.Height) { bmp = (Bitmap)sourceBitmap.Clone(); }
    //    else
    //    {
    //        bmp = new Bitmap(targetSize.Width, targetSize.Height, PixelFormat.Format32bppArgb);
    //        using var g = Graphics.FromImage(bmp);
    //        g.CompositingMode = CompositingMode.SourceOver;
    //        g.CompositingQuality = CompositingQuality.HighQuality;
    //        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
    //        g.SmoothingMode = SmoothingMode.AntiAlias;
    //        g.DrawImage(sourceBitmap, new Rectangle(0, 0, targetSize.Width, targetSize.Height));
    //    }
    //    var hIcon = bmp.GetHicon();
    //    bmp.Dispose();
    //    return hIcon;
    //}

    //public static Bitmap GetBestBitmapForSize(Size targetSize, Bitmap res16, Bitmap res32)
    //{
    //    if (Math.Max(targetSize.Width, targetSize.Height) >= 24) { return res32; }  // einfache Heuristik: Wenn Zielgröße 24 oder größer…
    //    return res16;
    //}


    public static void StartFile(IWin32Window? iWin, string filePath)
    {
        try
        {
            ProcessStartInfo psi = new(filePath) { UseShellExecute = true }; // for non-executables
            Process.Start(psi);
        }
        catch (Exception ex) when (ex is Win32Exception || ex is InvalidOperationException) { ErrTaskDialog(iWin, ex); }
    }

    /// <summary>true nur für absolute http- oder https-Adressen. Für Links und Bilder aus fremden Quellen (z. B. radio-browser.info):
    /// Netzwerkfreigaben (\\server\…) und file://-Pfade würden Windows sonst veranlassen, sich bei einem fremden Server
    /// anzumelden (Preisgabe des Passwort-Hashs), andere Protokolle könnten Programme starten.</summary>
    public static bool IsWebUrl(string? url) => Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    /// <summary>Ergänzt „http://“ bei Adressen ohne Schema wie „www.sender.de“, die in radio-browser.info vorkommen. Alles mit eigenem
    /// Schema oder Pfad (file:, search-ms:, \\server\…, C:\…) bleibt unverändert, damit <see cref="IsWebUrl"/> es weiterhin ablehnt.</summary>
    public static string WithWebScheme(string url) => string.IsNullOrWhiteSpace(url) || Uri.TryCreate(url, UriKind.Absolute, out _) ? url : "http://" + url.Trim();

    /// <summary>Ein CSV-Feld in Anführungszeichen; enthaltene Anführungszeichen werden verdoppelt, Zeilenumbrüche durch Leerzeichen ersetzt.</summary>
    public static string CsvField(string? value) => "\"" + (value ?? string.Empty).ReplaceLineEndings(" ").Replace("\"", "\"\"") + "\"";

    /// <summary>Zerlegt eine CSV-Zeile (Trennzeichen <paramref name="separator"/>, Felder optional in Anführungszeichen, "" = ").
    /// Nachsichtig für ältere NetRadio-Dateien, in denen Anführungszeichen im Text nicht verdoppelt wurden: Ein einzelnes
    /// Anführungszeichen beendet das Feld nur, wenn danach das Trennzeichen oder das Zeilenende folgt.</summary>
    public static List<string> SplitCsvLine(string line, char separator = ';')
    {
        var fields = new List<string>();
        var field = new StringBuilder();
        var i = 0;
        while (i <= line.Length)
        {
            if (i < line.Length && line[i] == '"')
            {
                i++; // öffnendes Anführungszeichen
                while (i < line.Length)
                {
                    if (line[i] == '"')
                    {
                        if (i + 1 < line.Length && line[i + 1] == '"') { field.Append('"'); i += 2; continue; }   // "" = "
                        if (i + 1 == line.Length || line[i + 1] == separator) { i++; break; }                     // Feldende
                        field.Append('"'); i++; continue;                                                         // Altbestand: unverdoppeltes "
                    }
                    field.Append(line[i++]);
                }
                while (i < line.Length && line[i] != separator) { field.Append(line[i++]); } // Rest bis zum Trennzeichen (fehlerhafte Zeilen)
            }
            else
            {
                while (i < line.Length && line[i] != separator) { field.Append(line[i++]); }
            }
            fields.Add(field.ToString());
            field.Clear();
            i++; // Trennzeichen überspringen; nach dem letzten Feld endet die Schleife
        }
        return fields;
    }

    public static void StartLink(IWin32Window? iWin, string url)
    {
        try
        {
            // Nur http/https (und die fest eingebauten ms-settings-Seiten): Die Shell öffnet sonst auch file://-Pfade,
            // Netzwerkfreigaben und Protokolle wie search-ms: – gefährlich bei Adressen aus fremden Quellen (radio-browser.info)
            if (IsWebUrl(url) || url.StartsWith("ms-settings:", StringComparison.OrdinalIgnoreCase))
            {
                ProcessStartInfo psi = new(url) { UseShellExecute = true };
                Process.Start(psi);
            }
            else { MsgTaskDialog(iWin, Lng.T("Invalid link!"), string.Format(Lng.T("'{0}' is not a valid URL."), url), TaskDialogIcon.ShieldWarningYellowBar); }
        }
        catch (Exception ex) when (ex is Win32Exception || ex is InvalidOperationException) { ErrTaskDialog(iWin, ex); }
    }

    public static async Task<bool> PingGoogleSuccessAsync(int timeout)
    {
        try
        {
            if (!NativeMethods.InternetGetConnectedState(out _, 0)) { return false; }
            using var ping = new Ping();
            var address = new IPAddress([8, 8, 8, 8]);
            var reply = await ping.SendPingAsync(address, timeout);
            return reply.Status == IPStatus.Success;
        }
        catch { return false; }
    }

    public static void SetClipboardUnicodeText(string text)
    {
        if (string.IsNullOrEmpty(text)) { return; }
        for (var attempt = 0; attempt < 3; attempt++)
        {
            try { Clipboard.SetText(text, TextDataFormat.UnicodeText); return; }
            catch (ExternalException) when (attempt < 2) { Thread.Sleep(100); }
            catch (ExternalException) { }  // 3. Versuch fehlgeschlagen, Fehler wird ignoriert
        }
    }

    public static StringFormat GetStringFormat(HorizontalAlignment ha)
    {
        var align = ha switch
        {
            HorizontalAlignment.Right => StringAlignment.Far,
            HorizontalAlignment.Center => StringAlignment.Center,
            _ => StringAlignment.Near,
        };
        return new StringFormat() { Alignment = align, LineAlignment = StringAlignment.Center };
    }

    public static string StationLong(string? caption, bool button = false)
    {
        if (string.IsNullOrEmpty(caption)) { return string.Empty; }
        caption = LongCaptionRegex().Replace(caption, "$1");
        caption = caption.Replace("[", string.Empty).Replace("]", string.Empty);
        caption = caption.Replace("{", string.Empty).Replace("}", string.Empty);
        if (button) { caption = caption.Replace("&", "&&"); }  // & wird sonst als Akzelerator interpretiert (nächstes Zeichen wird unterstrichen)
        return MultipleSpacesRegex().Replace(caption, " "); // doppelte Leerzeichen entfernen
    }

    /// <summary>Text als Teil eines Dateinamens: ungültige Zeichen werden zu „_“, Leerzeichen und Punkte am Rand entfallen,
    /// höchstens <paramref name="maxLength"/> Zeichen. Leer bleibt leer.</summary>
    public static string FileNamePart(string? text, int maxLength = 60)
    {
        if (string.IsNullOrWhiteSpace(text)) { return string.Empty; }
        var invalid = System.IO.Path.GetInvalidFileNameChars();
        var chars = text.ToCharArray();
        for (var i = 0; i < chars.Length; i++) { if (Array.IndexOf(invalid, chars[i]) >= 0) { chars[i] = '_'; } }
        var result = new string(chars).Trim().Trim('.').Trim();
        return result.Length > maxLength ? result[..maxLength].TrimEnd(' ', '.') : result;
    }

    public static string StationShort(string? s, bool button = false)
    {
        if (string.IsNullOrEmpty(s)) { return string.Empty; }
        s = ShortCaptionPart1Regex().Replace(s, "$1"); // innerhalb geschweifter Klammern wird Part1 genommen
        s = RemoveBracketsRegex().Replace(s, string.Empty); // Text innerhalb eckiger Klammern wird entfernt
        s = MultipleSpacesRegex().Replace(s, " "); // doppelte Leerzeichen entfernen
        if (button) { s = s.Replace("&", "&&"); }  // & wird sonst als Akzelerator interpretiert (nächstes Zeichen wird unterstrichen)
        var m = TruncateAfterSecondSpaceRegex().Match(s);
        if (m.Success) { s = m.Groups[1].Value; }  // Text nach dem 2. Leerzeichen wird abgeschnitten
        return s.Trim();
    }

    internal static string GetErrorDescription(BASSError error)
    {
        return Lng.T(error switch // übersetzt werden nur die praxisrelevanten Netz-/Gerätefehler, der Rest fällt auf Englisch zurück
        {
            BASSError.BASS_ERROR_INIT => "BASS_Init has not been successfully called.",
            BASSError.BASS_ERROR_NOTAVAIL => "The BASS_STREAM_AUTOFREE flag cannot be combined with the BASS_STREAM_DECODE flag.",
            BASSError.BASS_ERROR_PROTOCOL => "The protocol in url is not supported",
            BASSError.BASS_ERROR_SSL => "SSL/HTTPS support is not available.See BASS_CONFIG_LIBSSL",
            BASSError.BASS_ERROR_DENIED => "A valid username/ password is required.",
            BASSError.BASS_ERROR_FILEOPEN => "The file could not be opened.",
            BASSError.BASS_ERROR_FILEFORM => "The file's format is not recognised/supported.",
            BASSError.BASS_ERROR_UNSTREAMABLE => "The file cannot be streamed. This could be because an MP4 file's 'mdat' atom comes before its 'moov' atom.",
            BASSError.BASS_ERROR_NOTAUDIO => "The file does not contain audio, or it also contains video and videos are disabled.",
            BASSError.BASS_ERROR_CODEC => "The file uses a codec that is not available/supported.", // This can apply to WAV and AIFF files.
            BASSError.BASS_ERROR_FORMAT => "The specified format is not supported by the device. Try changing the freq and flags parameters.",
            BASSError.BASS_ERROR_SPEAKER => "The specified SPEAKER flags are invalid.",
            BASSError.BASS_ERROR_MEM => "There is insufficient memory.",
            BASSError.BASS_ERROR_NO3D => "Could not initialize 3D support. The device has no 3D support.",
            BASSError.BASS_ERROR_NONET => "No internet connection could be opened.",
            BASSError.BASS_ERROR_TIMEOUT => "The server did not respond to the request.",// within the timeout period.";
            BASSError.BASS_ERROR_ILLPARAM => "Illegal Parameter. Url is not a valid URL.",
            BASSError.BASS_ERROR_UNKNOWN => "Unknown Error!",
            BASSError.BASS_ERROR_DRIVER => "There is no available device driver... the device may already be in use.",
            BASSError.BASS_ERROR_BUFLOST => "The sample buffer was lost",
            BASSError.BASS_ERROR_HANDLE => "Invalid handle",
            BASSError.BASS_ERROR_POSITION => "Invalid playback position",
            BASSError.BASS_ERROR_START => "BASS_Start has not been successfully called",
            BASSError.BASS_ERROR_REINIT => "device needs to be reinitialized",
            BASSError.BASS_ERROR_ALREADY => "The device has already been initialized. You must call BASS_Free() before you can initialize it again.",
            BASSError.BASS_ERROR_NOPAUSE => "Not paused",
            BASSError.BASS_ERROR_NOCHAN => "Can't get a free channel",
            BASSError.BASS_ERROR_ILLTYPE => "An illegal type was specified",
            BASSError.BASS_ERROR_NOEAX => "No EAX support",
            BASSError.BASS_ERROR_DEVICE => "Illegal device number",
            BASSError.BASS_ERROR_NOPLAY => "Not playing",
            BASSError.BASS_ERROR_FREQ => "Illegal sample rate",
            BASSError.BASS_ERROR_NOTFILE => "The stream is not a file stream",
            BASSError.BASS_ERROR_NOHW => "No hardware voices available",
            BASSError.BASS_ERROR_EMPTY => "The MOD music has no sequence data",
            BASSError.BASS_ERROR_CREATE => "Couldn't create the file",
            BASSError.BASS_ERROR_NOFX => "Effects are not available",
            BASSError.BASS_ERROR_PLAYING => "The channel is playing",
            BASSError.BASS_ERROR_DECODE => "The channel is a 'decoding channel'",
            BASSError.BASS_ERROR_DX => "A sufficient DirectX version is not installed",
            BASSError.BASS_ERROR_VERSION => "Invalid BASS version (used by add-ons)",
            BASSError.BASS_ERROR_ENDED => "The channel/file has ended",
            BASSError.BASS_ERROR_BUSY => "The device is busy (eg. in exclusive use by another process)",
            BASSError.BASS_ERROR_SERVER_CERT => "missing/invalid certificate",
            _ => "Unknown Error",
        });
    }

    public static string GetFileSize(long byteCount)
    {
        var size = "0 Bytes";
        if (byteCount >= 1073741824.0) { size = string.Format("{0:##.##}", byteCount / 1073741824.0) + " GB"; }
        else if (byteCount >= 1048576.0) { size = string.Format("{0:##.##}", byteCount / 1048576.0) + " MB"; }
        else if (byteCount >= 1024.0) { size = string.Format("{0:##.##}", byteCount / 1024.0) + " KB"; }
        else if (byteCount > 0 && byteCount < 1024.0) { size = byteCount.ToString() + " Bytes"; }
        return size;
    }

    /// <summary>Ersetzt einen Autostart-Eintrag, der genau <paramref name="oldValue"/> lautet, durch <paramref name="newValue"/>.
    /// Einträge mit anderem Inhalt (anderer Pfad, z. B. portable Version oder VS-Start aus bin) bleiben unberührt.</summary>
    /// <returns>true, wenn umgestellt wurde.</returns>
    public static bool MigrateAutoStart(string appName, string oldValue, string newValue)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(runLocation, writable: true);
            if (key?.GetValue(appName) is not string value || !string.Equals(value, oldValue, StringComparison.OrdinalIgnoreCase)) { return false; }
            key.SetValue(appName, newValue);
            return true;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or System.IO.IOException) { return false; } // dann bleibt der alte Eintrag einfach bestehen
    }

    public static void SetAutoStart(string appName, string assemblyLocation)
    {
        using var key = Registry.CurrentUser.CreateSubKey(runLocation);
        key.SetValue(appName, assemblyLocation);
    }

    public static bool IsAllLower(string input)
    {
        for (var i = 0; i < input.Length; i++)
        {
            if (char.IsLetter(input[i]) && !char.IsLower(input[i])) { return false; }
        }
        return true;
    }

    public static bool IsAutoStartEnabled(string appName, string assemblyLocation)
    {
        using var key = Registry.CurrentUser.OpenSubKey(runLocation);
        if (key == null) { return false; }

        var value = (string?)key.GetValue(appName);
        if (value == null) { return false; }
        else if (Debugger.IsAttached) { return true; } // run by Visual Studio
        else { return value == assemblyLocation; }
    }

    public static bool IsInnoSetupValid(string assemblyLocation)
    {
        using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\NetRadio_is1");
        if (key == null) { return false; }
        var value = (string?)key.GetValue("UninstallString");
        if (value == null) { return false; }
        else if (Debugger.IsAttached) { return true; } // run by Visual Studio
        else { return assemblyLocation.Equals(RemoveFromEnd(value.Trim('"'), "\\unins000.exe"), StringComparison.OrdinalIgnoreCase); } // "C:\Program Files\NetRadio\unins000.exe"
    }

    public static void UnSetAutoStart(string appName)
    {
        using var key = Registry.CurrentUser.CreateSubKey(runLocation);
        key.DeleteValue(appName);
    }

    public static DateTime GetBuildDate()
    {   //s. <SourceRevisionId>build$([System.DateTime]::UtcNow.ToString("yyyyMMddHHmmss"))</SourceRevisionId> in ClipMenu.csproj
        const string BuildVersionMetadataPrefix = "+build";
        var attribute = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>();
        if (attribute?.InformationalVersion != null)
        {
            var value = attribute.InformationalVersion;
            var index = value.IndexOf(BuildVersionMetadataPrefix);
            if (index > 0)
            {
                value = value[(index + BuildVersionMetadataPrefix.Length)..];
                if (DateTime.TryParseExact(value, "yyyyMMddHHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var result)) { return result; }
            }
        }
        return default;
    }

    public static string RemoveFromEnd(string str, string toRemove) => str.EndsWith(toRemove) ? str[..^toRemove.Length] : str;

    public static void SortHistoryNormal(ListView historyListView, CListViewItemComparer lviComparer, string[] lvSortOrderArray)
    {
        historyListView.ListViewItemSorter = lviComparer;
        lviComparer.SortColumn = 0;
        lviComparer.Order = SortOrder.Descending;
        historyListView.Refresh(); // Arrows auf anderen ColumnHeader-Buttons werden entfernt
        historyListView.Sort(); // MessageBox.Show(historyListView.TopItem.Tag.ToString()); // 2023-04-14T12:59:06.3463796Z
        lvSortOrderArray[0] = "Descending";
    }

    public static bool IsDGVEmpty(DataGridView gridView)
    {
        var isEmpty = true;
        for (var row = 0; row < gridView.RowCount - 1; row++)
        {
            for (var col = 0; col < gridView.Columns.Count; col++)
            {
                if (gridView.Rows[row].Cells[col].Value != null && !string.IsNullOrEmpty(gridView.Rows[row].Cells[col].Value?.ToString())) { isEmpty = false; break; }
            }
        }
        return isEmpty;
    }

    public static bool IsDGVRowEmpty(DataGridViewRow row)
    {
        for (var i = 0; i < row.Cells.Count; i++)
        {
            if (row.Cells[i].Value != null)
            {
                if (!string.IsNullOrWhiteSpace(row.Cells[i].Value?.ToString())) { return false; }
            }
        }
        return true;
    }

    public static void ResizeColumns(ListView lv, bool bBlockUIUpdate)
    {   // KeePass\UI\UIUtil.cs
        if (lv == null) { return; }
        var nColumns = 0;
        foreach (ColumnHeader ch in lv.Columns)
        {
            if (ch.Width > 0) { ++nColumns; }
        }
        if (nColumns == 0) { return; }
        var cx = (lv.ClientSize.Width - 1) / nColumns;
        var cx0 = lv.ClientSize.Width - 1 - cx * (nColumns - 1);
        if (cx0 <= 0 || cx <= 0) { return; }
        if (bBlockUIUpdate) { lv.BeginUpdate(); }

        var bFirst = true;
        foreach (ColumnHeader ch in lv.Columns)
        {
            var nCurWidth = ch.Width;
            if (nCurWidth == 0) { continue; }
            if (bFirst && nCurWidth == cx0) { bFirst = false; continue; }
            if (!bFirst && nCurWidth == cx) { continue; }
            ch.Width = bFirst ? cx0 : cx;
            bFirst = false;
        }
        if (bBlockUIUpdate) { lv.EndUpdate(); }
    }

}

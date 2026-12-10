using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading; // Mutex
using System.Windows.Forms;
using NetRadio.cls;

namespace NetRadio;

internal static class Program
{
    private static Mutex? _singleMutex; // hält die Single-Instance-Sperre bis zum Prozessende (das OS räumt das Handle beim Beenden ab)

    /// <summary>Gibt den Single-Instance-Mutex frei — nötig vor Application.Restart(), denn die neue
    /// Instanz startet, bevor der alte Prozess (und damit der Mutex) verschwunden ist; sie würde sich
    /// sonst für eine Zweitinstanz halten und sofort wieder beenden.</summary>
    internal static void ReleaseSingleInstanceMutex()
    {
        _singleMutex?.Dispose();
        _singleMutex = null;
    }

    /// <summary>Zentraler Fehlerfänger: Nirgends abgefangene Ausnahmen landen mit Ort (Stacktrace), Windows- und .NET-Version im
    /// Protokoll der Sitzung (NetRadio.log). So genügt bei Fehlermeldungen von Anwendern die Protokolldatei.
    /// <list type="bullet">
    /// <item>UI-Thread (auch async-void-Methoden wie StartPlaying): protokollieren und den bekannten Fehlerdialog mit
    /// „Details kopieren“ zeigen; das Programm läuft weiter, wie beim bisherigen Standarddialog von WinForms mit „Weiter“.</item>
    /// <item>Andere Threads (z. B. BASS-Callbacks): nur protokollieren – .NET beendet den Prozess danach ohnehin.</item>
    /// <item>Nicht beobachtete Fehler in Tasks: protokollieren und als beobachtet markieren.</item>
    /// </list></summary>
    private static void InstallCrashLogging()
    {
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += OnThreadException;
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
        System.Threading.Tasks.TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
    }

    private static void OnThreadException(object sender, ThreadExceptionEventArgs e)
    {
        LogException("UI-Thread", e.Exception);
        try { Utilities.ErrTaskDialog(Form.ActiveForm, e.Exception); }
        catch (Exception dialogEx) { LogException("Fehlerdialog", dialogEx); } // ein Fehler im Fehlerdialog darf keine Schleife auslösen
    }

    private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
        => LogException(e.IsTerminating ? "Hintergrund-Thread, Programm wird beendet" : "Hintergrund-Thread", e.ExceptionObject as Exception);

    private static void OnUnobservedTaskException(object? sender, System.Threading.Tasks.UnobservedTaskExceptionEventArgs e)
    {
        LogException("Task", e.Exception);
        e.SetObserved();
    }

    private static void LogException(string source, Exception? ex)
        => FrmMain.LogStatic($"UNHANDLED ({source}): {ex?.ToString() ?? "unbekannter Fehler"}{Environment.NewLine}" +
            $"    Version {Application.ProductVersion} | {Environment.OSVersion} | {RuntimeInformation.FrameworkDescription}");

    [STAThread]
    private static void Main()
    {
        _singleMutex = new Mutex(true, "{8F4J0AC4-WH29-57GD-A8CF-72F04E6BDE8F}", out var isNewInstance);
        if (isNewInstance)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            InstallCrashLogging(); // vor dem ersten Fenster: SetUnhandledExceptionMode ist danach nicht mehr erlaubt
            var dllPath = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) + "\\bass.dll";
            try
            {
                if (File.Exists(dllPath))
                {
                    if (Bass.HiWord(Bass.BASS_GetVersion()) < Bass.BASSVERSION) { Utilities.MsgTaskDialog(null, "Wrong Bass Version!"); }
                    Application.Run(new FrmMain());
                }
                else
                {
                    Utilities.MsgTaskDialog(null, dllPath, "The required BASS library file is missing from the application folder." + Environment.NewLine + "Please reinstall NetRadio to fix this issue.", TaskDialogIcon.Error);
                }
            }
            catch (Exception ex) // z. B. ein Fehler im Konstruktor von FrmMain, bevor die Nachrichtenschleife läuft – das Programm endet danach
            {
                LogException("Start", ex);
                Utilities.ErrTaskDialog(null, ex);
            }
        }
        else
        {
            var args = Environment.GetCommandLineArgs().Skip(1).ToArray();
            if (args.Length > 0)
            {
                var ptrCopyData = IntPtr.Zero;
                var arguments = string.Join('|', args);
                try
                {
                    NativeMethods.COPYDATASTRUCT copyData = new()
                    {
                        dwData = new IntPtr(2),
                        cbData = (arguments.Length + 1) * 2,
                        lpData = Marshal.StringToHGlobalUni(arguments)
                    };
                    ptrCopyData = Marshal.AllocCoTaskMem(Marshal.SizeOf(copyData));
                    Marshal.StructureToPtr(copyData, ptrCopyData, false);

                    var entryAssembly = Assembly.GetEntryAssembly();
                    if (entryAssembly != null)
                    {
                        var otherProcess = Process.GetProcessesByName(entryAssembly.GetName().Name).FirstOrDefault(p => p.Id != Environment.ProcessId);
                        if (otherProcess != null)
                        {
                            foreach (var handle in NativeMethods.EnumerateWinHandles(otherProcess.Id)) { NativeMethods.SendMessage(handle, NativeMethods.WM_COPYDATA, IntPtr.Zero, ptrCopyData); }
                        }
                    }
                }
                catch { }
                finally
                {
                    if (ptrCopyData != IntPtr.Zero) { Marshal.FreeCoTaskMem(ptrCopyData); }
                }
            }
            else { NativeMethods.PostMessage(NativeMethods.HWND_BROADCAST, NativeMethods.WM_SHOWNETRADIO, IntPtr.Zero, IntPtr.Zero); }
        }
    }
}

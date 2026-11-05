using System;
using System.Runtime.InteropServices;

namespace NetRadio.cls;

// Eigener, schlanker .NET-Zugang zur BASS-Audiobibliothek (bass.dll von un4seen.com), ersetzt Bass.Net.
// Enthalten ist nur, was NetRadio braucht. Funktions- und Konstantennamen folgen der C-API (bass.h),
// damit sich der Code mit der BASS-Dokumentation (www.un4seen.com/doc/) lesen lässt.

#region Konstanten

internal enum BASSActive
{
    BASS_ACTIVE_STOPPED = 0,
    BASS_ACTIVE_PLAYING = 1,
    BASS_ACTIVE_STALLED = 2,
    BASS_ACTIVE_PAUSED = 3,
    BASS_ACTIVE_PAUSED_DEVICE = 4,
}

internal enum BASSAttribute
{
    BASS_ATTRIB_VOL = 2,
    BASS_ATTRIB_BITRATE = 12,
}

internal enum BASSChannelType
{
    BASS_CTYPE_UNKNOWN = 0,
    BASS_CTYPE_STREAM = 0x10000,
    BASS_CTYPE_STREAM_OGG = 0x10002,
    BASS_CTYPE_STREAM_MP1 = 0x10003,
    BASS_CTYPE_STREAM_MP2 = 0x10004,
    BASS_CTYPE_STREAM_MP3 = 0x10005,
    BASS_CTYPE_STREAM_AIFF = 0x10006,
    BASS_CTYPE_STREAM_CA = 0x10007,
    BASS_CTYPE_STREAM_MF = 0x10008,
    BASS_CTYPE_STREAM_HLS = 0x10300, // basshls
    BASS_CTYPE_STREAM_FLAC = 0x10900,
    BASS_CTYPE_STREAM_FLAC_OGG = 0x10901,
    BASS_CTYPE_STREAM_AAC = 0x10B00,
    BASS_CTYPE_STREAM_MP4 = 0x10B01,
    BASS_CTYPE_STREAM_OPUS = 0x11200,
    BASS_CTYPE_STREAM_WAV = 0x40000,
    BASS_CTYPE_STREAM_WAV_PCM = 0x50001,
    BASS_CTYPE_STREAM_WAV_FLOAT = 0x50003,
}

internal enum BASSConfig
{
    BASS_CONFIG_BUFFER = 0,
    BASS_CONFIG_UPDATEPERIOD = 1,
    BASS_CONFIG_NET_TIMEOUT = 11,
    BASS_CONFIG_NET_BUFFER = 12,
    BASS_CONFIG_NET_PREBUF = 15,
    BASS_CONFIG_NET_AGENT = 16,
    BASS_CONFIG_NET_PLAYLIST = 21,
    BASS_CONFIG_UPDATETHREADS = 24,
    BASS_CONFIG_DEV_DEFAULT = 36,
    BASS_CONFIG_UNICODE = 42,
    BASS_CONFIG_HLS_DOWNLOAD_TAGS = 0x10900,
}

internal enum BASSData
{
    BASS_DATA_FFT2048 = unchecked((int)0x80000003),
}

[Flags]
internal enum BASSDeviceInfo
{
    BASS_DEVICE_NONE = 0,
    BASS_DEVICE_ENABLED = 1,
    BASS_DEVICE_DEFAULT = 2,
    BASS_DEVICE_INIT = 4,
}

internal enum BASSError
{
    BASS_OK = 0,
    BASS_ERROR_MEM = 1,
    BASS_ERROR_FILEOPEN = 2,
    BASS_ERROR_DRIVER = 3,
    BASS_ERROR_BUFLOST = 4,
    BASS_ERROR_HANDLE = 5,
    BASS_ERROR_FORMAT = 6,
    BASS_ERROR_POSITION = 7,
    BASS_ERROR_INIT = 8,
    BASS_ERROR_START = 9,
    BASS_ERROR_SSL = 10,
    BASS_ERROR_REINIT = 11,
    BASS_ERROR_ALREADY = 14,
    BASS_ERROR_NOPAUSE = 16,
    BASS_ERROR_NOTAUDIO = 17,
    BASS_ERROR_NOCHAN = 18,
    BASS_ERROR_ILLTYPE = 19,
    BASS_ERROR_ILLPARAM = 20,
    BASS_ERROR_NO3D = 21,
    BASS_ERROR_NOEAX = 22,
    BASS_ERROR_DEVICE = 23,
    BASS_ERROR_NOPLAY = 24,
    BASS_ERROR_FREQ = 25,
    BASS_ERROR_NOTFILE = 27,
    BASS_ERROR_NOHW = 29,
    BASS_ERROR_EMPTY = 31,
    BASS_ERROR_NONET = 32,
    BASS_ERROR_CREATE = 33,
    BASS_ERROR_NOFX = 34,
    BASS_ERROR_PLAYING = 35,
    BASS_ERROR_NOTAVAIL = 37,
    BASS_ERROR_DECODE = 38,
    BASS_ERROR_DX = 39,
    BASS_ERROR_TIMEOUT = 40,
    BASS_ERROR_FILEFORM = 41,
    BASS_ERROR_SPEAKER = 42,
    BASS_ERROR_VERSION = 43,
    BASS_ERROR_CODEC = 44,
    BASS_ERROR_ENDED = 45,
    BASS_ERROR_BUSY = 46,
    BASS_ERROR_UNSTREAMABLE = 47,
    BASS_ERROR_PROTOCOL = 48,
    BASS_ERROR_DENIED = 49,
    BASS_ERROR_FREEING = 50,
    BASS_ERROR_CANCEL = 51,
    BASS_ERROR_SERVER_CERT = 2101,
    BASS_ERROR_UNKNOWN = -1,
}

[Flags]
internal enum BASSFlag : uint
{
    BASS_DEFAULT = 0,
    BASS_STREAM_AUTOFREE = 0x40000,
    BASS_STREAM_BLOCK = 0x100000,
    BASS_STREAM_DECODE = 0x200000,
    BASS_STREAM_STATUS = 0x800000,
    BASS_UNICODE = 0x80000000,
}

[Flags]
internal enum BASSInit
{
    BASS_DEVICE_DEFAULT = 0,
}

internal enum BASSStreamFilePosition
{
    BASS_FILEPOS_CURRENT = 0,
    BASS_FILEPOS_DOWNLOAD = 1,
    BASS_FILEPOS_END = 2,
}

[Flags]
internal enum BASSSync : uint
{
    BASS_SYNC_META = 4,
    BASS_SYNC_DOWNLOAD = 7,
    BASS_SYNC_OGG_CHANGE = 12,
    BASS_SYNC_DEV_FAIL = 14,
    BASS_SYNC_ONETIME = 0x80000000,
}

internal enum BASSTag
{
    BASS_TAG_ID3 = 0,
    BASS_TAG_ID3V2 = 1,
    BASS_TAG_OGG = 2,
    BASS_TAG_HTTP = 3,
    BASS_TAG_ICY = 4,
    BASS_TAG_META = 5,
    BASS_TAG_APE = 6,
    BASS_TAG_MP4 = 7,
    BASS_TAG_WAVEFORMAT = 14,
    BASS_TAG_HLS_EXTINF = 0x14000,
}

internal enum WAVEFormatTag : short
{
    MPEG_HEAAC = 0x1610,
}

#endregion

#region Strukturen und Callbacks

/// <summary>Callback für BASS_ChannelSetSync. Die Delegate-Instanz muss so lange leben wie der Sync (in einem Feld halten).</summary>
[UnmanagedFunctionPointer(CallingConvention.StdCall)]
internal delegate void SYNCPROC(int handle, int channel, int data, IntPtr user);

/// <summary>Callback für BASS_StreamCreateURL (heruntergeladene Rohdaten). Die Delegate-Instanz muss so lange leben wie der Stream.</summary>
[UnmanagedFunctionPointer(CallingConvention.StdCall)]
internal delegate void DOWNLOADPROC(IntPtr buffer, int length, IntPtr user);

/// <summary>Kopf des Wave-Formats (BASS_TAG_WAVEFORMAT), z. B. zum Erkennen von HE-AAC. Als Klasse, damit
/// <c>Marshal.PtrToStructure&lt;WAVEFORMATEX&gt;(IntPtr.Zero)</c> null liefert statt eine Ausnahme zu werfen.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 2)]
internal sealed class WAVEFORMATEX
{
    public WAVEFormatTag wFormatTag;
    public short nChannels;
    public int nSamplesPerSec;
    public int nAvgBytesPerSec;
    public short nBlockAlign;
    public short wBitsPerSample;
    public short cbSize;
}

/// <summary>Kanalinformationen (BASS_ChannelGetInfo).</summary>
internal sealed class BASS_CHANNELINFO
{
    public int freq;
    public int chans;
    public BASSFlag flags;
    public BASSChannelType ctype;
    public int origres;
    public int plugin;
    public int sample;
    public string filename = string.Empty;

    private const int BASS_ORIGRES_FLOAT = 0x10000;

    /// <summary>Kurzbeschreibung wie „MP3, 48000Hz, Stereo“ oder „FLAC, 44100Hz, Stereo, 24bit“; frmMain formatiert daraus
    /// „48 kHz“ und „24 bit“. Die Bittiefe erscheint nur, wenn BASS eine Ursprungsauflösung meldet – also bei verlustfreien
    /// Formaten wie FLAC. Verlustbehaftete Formate (MP3, AAC, Vorbis, Opus) haben keine Bittiefe; die frühere Angabe
    /// „16bit“ war nur die Ausgabe des Decoders. Unbekannte Typen erscheinen als „???“ – frmMain setzt dort den Formatnamen ein.</summary>
    public override string ToString()
    {
        var channels = chans switch { 1 => "Mono", 2 => "Stereo", _ => chans + " Channels" };
        var bits = origres & 0xFFFF; // unteres Wort: Bits je Sample; 0 = nicht definiert
        var resolution = bits > 0 ? $", {bits}bit" + ((origres & BASS_ORIGRES_FLOAT) != 0 ? " float" : string.Empty) : string.Empty;
        return $"{TypeName(ctype)}, {freq}Hz, {channels}{resolution}";
    }

    private static string TypeName(BASSChannelType type) => type switch
    {
        BASSChannelType.BASS_CTYPE_STREAM_MP1 => "MP1",
        BASSChannelType.BASS_CTYPE_STREAM_MP2 => "MP2",
        BASSChannelType.BASS_CTYPE_STREAM_MP3 => "MP3",
        BASSChannelType.BASS_CTYPE_STREAM_OGG => "Vorbis", // OGG ist nur der Container; BASS meldet diesen Typ für Vorbis
        BASSChannelType.BASS_CTYPE_STREAM_OPUS => "Opus",
        BASSChannelType.BASS_CTYPE_STREAM_MF => "MF",
        BASSChannelType.BASS_CTYPE_STREAM_AIFF => "AIFF",
        BASSChannelType.BASS_CTYPE_STREAM_CA => "CA",
        BASSChannelType.BASS_CTYPE_STREAM_WAV or BASSChannelType.BASS_CTYPE_STREAM_WAV_PCM or BASSChannelType.BASS_CTYPE_STREAM_WAV_FLOAT => "WAV",
        _ => "???",
    };
}

/// <summary>Ausgabegerät (BASS_GetDeviceInfo). <see cref="ToString"/> liefert den Gerätenamen – so wird er auch in den Einstellungen gespeichert.</summary>
internal sealed class BASS_DEVICEINFO
{
    public string name = string.Empty;
    public string driver = string.Empty;
    public BASSDeviceInfo flags;

    public bool IsEnabled => (flags & BASSDeviceInfo.BASS_DEVICE_ENABLED) != 0;
    public bool IsDefault => (flags & BASSDeviceInfo.BASS_DEVICE_DEFAULT) != 0;
    public bool IsInitialized => (flags & BASSDeviceInfo.BASS_DEVICE_INIT) != 0;

    public override string ToString() => name;
}

#endregion

/// <summary>Die von NetRadio genutzten Funktionen der bass.dll.</summary>
internal static partial class Bass
{
    private const string Dll = "bass.dll";

    /// <summary>BASS-Hauptversion, gegen die NetRadio gebaut ist (2.4) – vergleichbar mit <c>HiWord(BASS_GetVersion())</c>.</summary>
    public const int BASSVERSION = 0x0204;

    #region Rohdeklarationen (bass.h)

    [StructLayout(LayoutKind.Sequential)]
    private struct ChannelInfoNative
    {
        public int freq, chans, flags, ctype, origres, plugin, sample;
        public IntPtr filename;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DeviceInfoNative
    {
        public IntPtr name, driver;
        public int flags;
    }

    [LibraryImport(Dll, EntryPoint = "BASS_SetConfig")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetConfigNative(int option, int value);

    [LibraryImport(Dll, EntryPoint = "BASS_GetConfig")]
    private static partial int GetConfigNative(int option);

    [LibraryImport(Dll, EntryPoint = "BASS_SetConfigPtr")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetConfigPtrNative(int option, IntPtr value);

    [LibraryImport(Dll, EntryPoint = "BASS_GetVersion")]
    private static partial int GetVersionNative();

    [LibraryImport(Dll, EntryPoint = "BASS_ErrorGetCode")]
    private static partial int ErrorGetCodeNative();

    [LibraryImport(Dll, EntryPoint = "BASS_GetDeviceInfo")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetDeviceInfoNative(int device, out DeviceInfoNative info);

    [LibraryImport(Dll, EntryPoint = "BASS_Init")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool InitNative(int device, int freq, int flags, IntPtr win, IntPtr dsguid);

    [LibraryImport(Dll, EntryPoint = "BASS_Free")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool FreeNative();

    [LibraryImport(Dll, EntryPoint = "BASS_Stop")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool StopNative();

    [LibraryImport(Dll, EntryPoint = "BASS_GetDevice")]
    private static partial int GetDeviceNative();

    [LibraryImport(Dll, EntryPoint = "BASS_PluginLoad", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int PluginLoadNative(string file, uint flags);

    [LibraryImport(Dll, EntryPoint = "BASS_PluginFree")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PluginFreeNative(int handle);

    [LibraryImport(Dll, EntryPoint = "BASS_StreamCreateURL", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int StreamCreateURLNative(string url, int offset, uint flags, IntPtr proc, IntPtr user);

    [LibraryImport(Dll, EntryPoint = "BASS_StreamFree")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool StreamFreeNative(int handle);

    [LibraryImport(Dll, EntryPoint = "BASS_StreamGetFilePosition")]
    private static partial long StreamGetFilePositionNative(int handle, int mode);

    [LibraryImport(Dll, EntryPoint = "BASS_ChannelIsActive")]
    private static partial int ChannelIsActiveNative(int handle);

    [LibraryImport(Dll, EntryPoint = "BASS_ChannelGetInfo")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ChannelGetInfoNative(int handle, out ChannelInfoNative info);

    [LibraryImport(Dll, EntryPoint = "BASS_ChannelGetTags")]
    private static partial IntPtr ChannelGetTagsNative(int handle, int tags);

    [LibraryImport(Dll, EntryPoint = "BASS_ChannelPlay")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ChannelPlayNative(int handle, [MarshalAs(UnmanagedType.Bool)] bool restart);

    [LibraryImport(Dll, EntryPoint = "BASS_ChannelStop")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ChannelStopNative(int handle);

    [LibraryImport(Dll, EntryPoint = "BASS_ChannelPause")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ChannelPauseNative(int handle);

    [LibraryImport(Dll, EntryPoint = "BASS_ChannelSetAttribute")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ChannelSetAttributeNative(int handle, int attrib, float value);

    [LibraryImport(Dll, EntryPoint = "BASS_ChannelGetAttribute")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ChannelGetAttributeNative(int handle, int attrib, out float value);

    [LibraryImport(Dll, EntryPoint = "BASS_ChannelGetData")]
    private static unsafe partial int ChannelGetDataNative(int handle, float* buffer, uint length);

    [LibraryImport(Dll, EntryPoint = "BASS_ChannelGetLevel")]
    private static partial int ChannelGetLevelNative(int handle);

    [LibraryImport(Dll, EntryPoint = "BASS_ChannelGetDevice")]
    private static partial int ChannelGetDeviceNative(int handle);

    [LibraryImport(Dll, EntryPoint = "BASS_ChannelSetSync")]
    private static partial int ChannelSetSyncNative(int handle, uint type, long param, IntPtr proc, IntPtr user);

    #endregion

    #region Konfiguration und Gerät

    public static bool BASS_SetConfig(BASSConfig option, int value) => SetConfigNative((int)option, value);

    public static int BASS_GetConfig(BASSConfig option) => GetConfigNative((int)option);

    /// <summary>Zeiger-Option (z. B. BASS_CONFIG_NET_AGENT mit einem ANSI-String). Der Speicher muss gültig bleiben, solange BASS ihn nutzt.</summary>
    public static bool BASS_SetConfigPtr(BASSConfig option, IntPtr value) => SetConfigPtrNative((int)option, value);

    /// <summary>Version der geladenen bass.dll, z. B. 0x02041200 für 2.4.18.0.</summary>
    public static int BASS_GetVersion() => GetVersionNative();

    /// <summary>Version der geladenen bass.dll als <see cref="Version"/> mit 1 bis 4 Stellen (für die Anzeige im Info-Tab).</summary>
    public static Version BASS_GetVersion(int fieldCount)
    {
        var v = GetVersionNative();
        var full = new Version((v >> 24) & 0xFF, (v >> 16) & 0xFF, (v >> 8) & 0xFF, v & 0xFF);
        return fieldCount switch
        {
            <= 1 => new Version(full.Major, 0),
            2 => new Version(full.Major, full.Minor),
            3 => new Version(full.Major, full.Minor, full.Build),
            _ => full,
        };
    }

    public static BASSError BASS_ErrorGetCode() => (BASSError)ErrorGetCodeNative();

    /// <summary>Informationen zu einem Ausgabegerät (0 = „No sound“) oder null, wenn es das Gerät nicht gibt.
    /// Die Namen kommen als UTF-8, weil NetRadio BASS_CONFIG_UNICODE vor BASS_Init einschaltet.</summary>
    public static BASS_DEVICEINFO? BASS_GetDeviceInfo(int device)
    {
        if (!GetDeviceInfoNative(device, out var raw)) { return null; }
        return new BASS_DEVICEINFO
        {
            name = Marshal.PtrToStringUTF8(raw.name) ?? string.Empty,
            driver = Marshal.PtrToStringUTF8(raw.driver) ?? string.Empty,
            flags = (BASSDeviceInfo)raw.flags,
        };
    }

    /// <summary>Anzahl der Geräteeinträge einschließlich „No sound“ (Gerät 0).</summary>
    public static int BASS_GetDeviceCount()
    {
        var count = 0;
        while (GetDeviceInfoNative(count, out _)) { count++; }
        return count;
    }

    public static bool BASS_Init(int device, int freq, BASSInit flags, IntPtr win) => InitNative(device, freq, (int)flags, win, IntPtr.Zero);

    public static bool BASS_Free() => FreeNative();

    public static bool BASS_Stop() => StopNative();

    public static int BASS_GetDevice() => GetDeviceNative();

    /// <summary>Lädt ein Plugin (Dateiname relativ zum Programmordner oder absolut).</summary>
    public static int BASS_PluginLoad(string file) => PluginLoadNative(file, (uint)BASSFlag.BASS_UNICODE);

    public static bool BASS_PluginFree(int handle) => PluginFreeNative(handle);

    #endregion

    #region Streams und Kanäle

    /// <summary>Öffnet einen Internet-Stream. <paramref name="proc"/> muss vom Aufrufer in einem Feld gehalten werden.</summary>
    public static int BASS_StreamCreateURL(string url, int offset, BASSFlag flags, DOWNLOADPROC? proc, IntPtr user)
    {
        var procPtr = proc is null ? IntPtr.Zero : Marshal.GetFunctionPointerForDelegate(proc);
        return StreamCreateURLNative(url, offset, (uint)(flags | BASSFlag.BASS_UNICODE), procPtr, user);
    }

    public static bool BASS_StreamFree(int handle) => StreamFreeNative(handle);

    public static long BASS_StreamGetFilePosition(int handle, BASSStreamFilePosition mode) => StreamGetFilePositionNative(handle, (int)mode);

    public static BASSActive BASS_ChannelIsActive(int handle) => (BASSActive)ChannelIsActiveNative(handle);

    /// <summary>Kanalinformationen oder null bei ungültigem Handle.</summary>
    public static BASS_CHANNELINFO? BASS_ChannelGetInfo(int handle)
    {
        if (!ChannelGetInfoNative(handle, out var raw)) { return null; }
        var flags = (BASSFlag)raw.flags;
        return new BASS_CHANNELINFO
        {
            freq = raw.freq,
            chans = raw.chans,
            flags = flags,
            ctype = (BASSChannelType)raw.ctype,
            origres = raw.origres,
            plugin = raw.plugin,
            sample = raw.sample,
            // Mit BASS_UNICODE erzeugte Streams liefern den Dateinamen als UTF-16 (so öffnet NetRadio alle Streams)
            filename = (raw.filename == IntPtr.Zero ? null : (flags & BASSFlag.BASS_UNICODE) != 0 ? Marshal.PtrToStringUni(raw.filename) : Marshal.PtrToStringAnsi(raw.filename)) ?? string.Empty,
        };
    }

    /// <summary>Füllt ein vorhandenes <see cref="BASS_CHANNELINFO"/>; false bei ungültigem Handle.</summary>
    public static bool BASS_ChannelGetInfo(int handle, BASS_CHANNELINFO info)
    {
        if (BASS_ChannelGetInfo(handle) is not { } read) { return false; }
        info.freq = read.freq;
        info.chans = read.chans;
        info.flags = read.flags;
        info.ctype = read.ctype;
        info.origres = read.origres;
        info.plugin = read.plugin;
        info.sample = read.sample;
        info.filename = read.filename;
        return true;
    }

    /// <summary>Zeiger auf die Rohdaten eines Tags (Format je nach Tag-Typ, siehe BASS-Doku) oder IntPtr.Zero.</summary>
    public static IntPtr BASS_ChannelGetTags(int handle, BASSTag tags) => ChannelGetTagsNative(handle, (int)tags);

    public static bool BASS_ChannelPlay(int handle, bool restart) => ChannelPlayNative(handle, restart);

    public static bool BASS_ChannelStop(int handle) => ChannelStopNative(handle);

    public static bool BASS_ChannelPause(int handle) => ChannelPauseNative(handle);

    public static bool BASS_ChannelSetAttribute(int handle, BASSAttribute attrib, float value) => ChannelSetAttributeNative(handle, (int)attrib, value);

    /// <summary>Liest ein Attribut; bei Fehler bleibt <paramref name="value"/> unverändert (wie bisher mit Bass.Net).</summary>
    public static bool BASS_ChannelGetAttribute(int handle, BASSAttribute attrib, ref float value)
    {
        if (!ChannelGetAttributeNative(handle, (int)attrib, out var result)) { return false; }
        value = result;
        return true;
    }

    /// <summary>FFT- oder Sampledaten in <paramref name="buffer"/>; Rückgabe -1 bei Fehler. Prüft vorher, ob der Puffer groß genug
    /// ist – BASS schreibt sonst ungebremst hinter das Array-Ende (Speicherbeschädigung mit späterem, unklarem Absturz).</summary>
    public static unsafe int BASS_ChannelGetData(int handle, float[] buffer, int length)
    {
        var needed = FloatsNeeded(handle, unchecked((uint)length));
        if (buffer.Length < needed) { throw new ArgumentException($"BASS_ChannelGetData: Puffer mit {buffer.Length} Werten, benötigt werden {needed}.", nameof(buffer)); }
        fixed (float* p = buffer) { return ChannelGetDataNative(handle, p, unchecked((uint)length)); }
    }

    /// <summary>Anzahl float-Werte, die BASS_ChannelGetData für <paramref name="length"/> schreibt (bass.h: BASS_DATA_FFT…).</summary>
    private static long FloatsNeeded(int handle, uint length)
    {
        const uint fftFlag = 0x80000000, fftIndividual = 0x10, fftComplex = 0x80, fftNyquist = 0x100;
        if ((length & fftFlag) == 0) { return ((length & 0x0FFFFFFF) + 3) / 4; } // Sampledaten: Länge in Bytes
        var size = length & 0xF;
        var count = size switch { <= 6 => 128L << (int)size, 10 => 16384, _ => throw new ArgumentOutOfRangeException(nameof(length), "unbekannte FFT-Größe") };
        if ((length & fftNyquist) != 0) { count++; }
        if ((length & fftComplex) != 0) { count *= 4; } // Real- und Imaginärteil des vollständigen Ergebnisses: vierfache Menge (BASS-Doku)
        if ((length & fftIndividual) != 0) { count *= Math.Max(1, BASS_ChannelGetInfo(handle)?.chans ?? 1); }
        return count;
    }

    /// <summary>Pegel: linker Kanal im unteren, rechter im oberen 16-Bit-Wort (0…32768); -1 bei Fehler.</summary>
    public static int BASS_ChannelGetLevel(int handle) => ChannelGetLevelNative(handle);

    public static int BASS_ChannelGetDevice(int handle) => ChannelGetDeviceNative(handle);

    /// <summary>Richtet einen Sync ein. <paramref name="proc"/> muss vom Aufrufer in einem Feld gehalten werden.</summary>
    public static int BASS_ChannelSetSync(int handle, BASSSync type, long param, SYNCPROC proc, IntPtr user)
        => ChannelSetSyncNative(handle, (uint)type, param, Marshal.GetFunctionPointerForDelegate(proc), user);

    #endregion

    #region Hilfsfunktionen

    /// <summary>Oberes 16-Bit-Wort (z. B. Hauptversion aus BASS_GetVersion oder rechter Pegel).</summary>
    public static int HiWord(int value) => (value >> 16) & 0xFFFF;

    /// <summary>Unteres 16-Bit-Wort (z. B. linker Pegel aus BASS_ChannelGetLevel).</summary>
    public static int LoWord(int value) => value & 0xFFFF;

    #endregion
}

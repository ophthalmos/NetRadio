using System;
using System.Collections.Generic;
using System.Threading;
using Un4seen.Bass.AddOn.Tags;

namespace NetRadio.cls;

/// <summary>NUR FÜR DIE VERGLEICHSPHASE beim Umstieg von Bass.Net auf den eigenen Wrapper: Bass.Net (TAG_INFO) wertet
/// dieselben Tags parallel aus, das Ergebnis wird mit <see cref="StreamTags"/> verglichen und ins NetRadio-Log geschrieben:
/// <list type="bullet">
/// <item>„TagCompare … OK“ – beide gleich</item>
/// <item>„TagCompare … BEWUSST“ – Abweichung erklärt sich durch eine bekannte Bass.Net-Eigenheit, die StreamTags absichtlich nicht übernimmt</item>
/// <item>„TagCompare … ABWEICHUNG“ – unerklärter Unterschied, bitte prüfen</item>
/// </list>
/// Angezeigt wird ausschließlich das Ergebnis von StreamTags. Nach der Testphase wird diese Datei samt Bass.Net
/// (Referenz in der csproj, Bass.Net.dll, Program.Secrets.cs, Zeilen in der NetRadio.iss) gelöscht.</summary>
internal static class LegacyTagCompare
{
    private static readonly Lock Sync = new();
    private static readonly Dictionary<int, TAG_INFO> Legacy = []; // je Stream-Handle

    /// <summary>Version der Bass.Net.dll für den Info-Tab (entfällt mit Bass.Net).</summary>
    public static string BassNetVersion => Un4seen.Bass.Utils.GetVersion().ToString();

    /// <summary>Nach dem ersten Auslesen eines neuen Streams (StartPlaying).</summary>
    public static void AfterStart(int handle, StreamTags mine, bool mineResult, Action<string> log)
        => Run("Start", log, () =>
        {
            var legacy = new TAG_INFO(mine.Url);
            Legacy[handle] = legacy;
            var legacyResult = BassTags.BASS_TAG_GetFromURL(handle, legacy);
            // Die ersten Metadaten treffen oft erst Millisekunden nach dem Öffnen ein – also womöglich zwischen beiden Leseversuchen.
            // Dann hat StreamTags sie noch nicht gesehen, Bass.Net schon; der Meta-Sync reicht sie in NetRadio nach.
            var metaArrivedLater = !mine.HadMeta && Bass.BASS_ChannelGetTags(handle, BASSTag.BASS_TAG_META) != IntPtr.Zero;
            Compare("Start", legacy, legacyResult, mine, mineResult, previousArtist: string.Empty, log, metaArrivedLater);
        });

    /// <summary>Nach einem Titelwechsel in OGG-Streams (BASS_SYNC_OGG_CHANGE).</summary>
    public static void AfterOggChange(int handle, StreamTags mine, bool mineResult, Action<string> log)
        => Run("Ogg", log, () =>
        {
            if (!Legacy.TryGetValue(handle, out var legacy)) { return; }
            var previousArtist = legacy.artist ?? string.Empty;
            var legacyResult = BassTags.BASS_TAG_GetFromURL(handle, legacy);
            Compare("Ogg", legacy, legacyResult, mine, mineResult, previousArtist, log);
        });

    /// <summary>Nach neuen Shoutcast-Metadaten (BASS_SYNC_META), mit demselben Zeiger wie StreamTags.UpdateFromMeta.</summary>
    public static void AfterMeta(int handle, IntPtr meta, StreamTags mine, bool mineResult, Action<string> log)
        => Run("Meta", log, () =>
        {
            if (meta == IntPtr.Zero || !Legacy.TryGetValue(handle, out var legacy)) { return; }
            var previousArtist = legacy.artist ?? string.Empty;
            var legacyResult = legacy.UpdateFromMETA(meta, TAGINFOEncoding.Utf8OrLatin1, true);
            Compare("Meta", legacy, legacyResult, mine, mineResult, previousArtist, log);
        });

    private static void Run(string where, Action<string> log, Action action)
    {
        try { lock (Sync) { action(); } }
        catch (Exception ex) { log($"TagCompare [{where}] Fehler im Vergleich: {ex.GetType().Name} - {ex.Message}"); } // reine Diagnose, darf die Wiedergabe nie stören
    }

    private static void Compare(string where, TAG_INFO legacy, bool legacyResult, StreamTags mine, bool mineResult, string previousArtist, Action<string> log, bool metaArrivedLater = false)
    {
        var diffs = new List<string>();
        void Check(string field, string mineValue, string legacyValue)
        {
            if (mineValue != legacyValue) { diffs.Add($"{field}: neu=\"{mineValue}\" Bass.Net=\"{legacyValue}\""); }
        }

        Check("Ergebnis", mineResult.ToString(), legacyResult.ToString());
        // Gewollt: ohne Titel zeigt NetRadio den Sendernamen, Bass.Net den Dateinamen aus der URL („stream“)
        var stationNameShown = mine.ShowsStationName && legacy.ToString() == mine.Title;
        if (!stationNameShown) { Check("Anzeige", mine.ToString(), legacy.ToString()); }
        Check("Titel", mine.Title, legacy.title ?? string.Empty);
        Check("Interpret", mine.Artist, legacy.artist ?? string.Empty);
        var bitrateMeasured = false;
        if (mineResult && legacyResult && where != "Meta" && mine.Bitrate != legacy.bitrate)
        {
            if (legacy.bitrate == 0) { bitrateMeasured = true; } // StreamTags misst die Bitrate, wenn der Server keine meldet
            else { Check("Bitrate", mine.Bitrate.ToString(), legacy.bitrate.ToString()); }
        }
        if (where == "Start") { Check("Kanalinfo", mine.ChannelInfo?.ToString() ?? string.Empty, legacy.channelinfo?.ToString() ?? string.Empty); }

        if (diffs.Count == 0)
        {
            log($"TagCompare [{where}] OK: \"{mine}\""
                + (stationNameShown ? $" (Sendername statt „{legacy}“)" : string.Empty)
                + (bitrateMeasured ? $" (Bitrate neu gemessen: {mine.Bitrate} kbit/s, Bass.Net: keine)" : string.Empty));
            return;
        }

        var reason = metaArrivedLater ? "zeitbedingt: Metadaten kamen erst nach dem Auslesen, der Meta-Sync liefert sie nach" : ExplainByLegacyQuirks(legacy, mine, previousArtist);
        var label = reason.Length > 0 ? $"BEWUSST ({reason})" : "ABWEICHUNG";
        log($"TagCompare [{where}] {label}: " + string.Join("; ", diffs));
    }

    /// <summary>Rechnet nach, was Bass.Net aus dem rohen StreamTitle machen würde. Stimmt das mit dem Bass.Net-Ergebnis
    /// überein, ist die Abweichung durch dessen bekannte Eigenheiten erklärt; zurück kommt dann die Begründung.</summary>
    private static string ExplainByLegacyQuirks(TAG_INFO legacy, StreamTags mine, string previousArtist)
    {
        var reasons = new List<string>();
        var raw = mine.RawStreamTitle;
        if (raw.Length > 0)
        {
            // Bass.Net: nur der Teil vor dem ersten Komma, dann „Interpret - Titel“; ohne Trenner bleibt der alte Interpret stehen
            var firstPart = raw.Split(',')[0];
            string expectedArtist, expectedTitle;
            var sep = firstPart.IndexOf(" - ", StringComparison.Ordinal);
            if (sep >= 0 && firstPart[..sep].Trim().Length > 0 && firstPart[(sep + 3)..].Trim().Length > 0)
            {
                expectedArtist = firstPart[..sep].Trim();
                expectedTitle = firstPart[(sep + 3)..].Trim();
            }
            else
            {
                expectedArtist = previousArtist;
                expectedTitle = firstPart;
            }
            if ((legacy.title ?? string.Empty) == expectedTitle && (legacy.artist ?? string.Empty) == expectedArtist)
            {
                if (firstPart.Length < raw.Length) { reasons.Add("Bass.Net schneidet den Titel am ersten Komma ab"); }
                if (expectedArtist.Length > 0 && expectedArtist == previousArtist && mine.Artist.Length == 0) { reasons.Add("Bass.Net behält den Interpreten des vorigen Titels"); }
            }
        }
        if (HasOnlyC1Differences(mine.ToString(), legacy.ToString())) { reasons.Add("Windows-1252 statt Latin-1"); }
        return string.Join(", ", reasons);
    }

    private static bool HasOnlyC1Differences(string mineValue, string legacyValue)
    {
        if (mineValue.Length != legacyValue.Length || mineValue == legacyValue) { return false; }
        for (var i = 0; i < mineValue.Length; i++)
        {
            if (mineValue[i] != legacyValue[i] && legacyValue[i] is < '\u0080' or > '\u009F') { return false; }
        }
        return true;
    }
}

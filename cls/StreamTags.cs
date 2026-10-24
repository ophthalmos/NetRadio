using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace NetRadio.cls;

/// <summary>Titel- und Senderangaben eines Internet-Streams, ausgelesen aus den Rohdaten von BASS_ChannelGetTags
/// (ersetzt TAG_INFO/BASS_TAG_GetFromURL aus Bass.Net).
/// <list type="bullet">
/// <item>ICY-/HTTP-Header (Shoutcast/Icecast): icy-name, icy-genre, icy-url, icy-br</item>
/// <item>Shoutcast-Metadaten (BASS_TAG_META): <c>StreamTitle='Interpret - Titel';StreamUrl='…';</c></item>
/// <item>OGG-Kommentare (BASS_TAG_OGG): <c>TITLE=…</c>, <c>ARTIST=…</c></item>
/// </list>
/// Texte werden als UTF-8 gelesen, bei ungültigem UTF-8 als Windows-1252.</summary>
internal sealed class StreamTags(string url)
{
    private static readonly Encoding Utf8Strict = new UTF8Encoding(false, true);
    private static readonly Encoding Ansi = CreateAnsiEncoding();

    /// <summary>Die URL, mit der der Stream geöffnet wurde.</summary>
    public string Url { get; } = url;

    /// <summary>Titel; ohne Metadaten der Dateiname aus der URL (z. B. „stream“) – wie bisher mit Bass.Net.</summary>
    public string Title { get; private set; } = DefaultTitle(url);

    public string Artist { get; private set; } = string.Empty;

    /// <summary>Sendername aus icy-name/ice-name.</summary>
    public string StationName { get; private set; } = string.Empty;

    public string Genre { get; private set; } = string.Empty;

    /// <summary>Webseite des Senders aus icy-url.</summary>
    public string StationUrl { get; private set; } = string.Empty;

    /// <summary>StreamUrl aus den Shoutcast-Metadaten (oft leer).</summary>
    public string MetaUrl { get; private set; } = string.Empty;

    /// <summary>Unbearbeiteter StreamTitle der letzten Shoutcast-Metadaten (für Diagnose und Vergleich).</summary>
    public string RawStreamTitle { get; private set; } = string.Empty;

    /// <summary>true, wenn beim letzten <see cref="ReadFromChannel"/> schon Shoutcast-Metadaten vorlagen (für Diagnose und Vergleich).</summary>
    public bool HadMeta { get; private set; }

    /// <summary>Bitrate in kbit/s aus icy-br, sonst von BASS gemessen; 0 = unbekannt.</summary>
    public int Bitrate { get; private set; }

    public BASS_CHANNELINFO? ChannelInfo { get; private set; }

    private bool _hasTagTitle; // Titel stammt aus Metadaten/OGG-Kommentaren, nicht aus der URL

    /// <summary>Platzhalter-Namen, die manche Server statt eines echten Sendernamens schicken.</summary>
    private static readonly string[] PlaceholderNames = ["no name", "unspecified name", "unknown", "stream"];

    /// <summary>true, wenn <see cref="ToString"/> mangels Titel den Sendernamen zeigt statt des Dateinamens aus der URL.</summary>
    public bool ShowsStationName => Artist.Length == 0 && !_hasTagTitle && StationName.Length > 0
        && Array.IndexOf(PlaceholderNames, StationName.ToLowerInvariant()) < 0;

    /// <summary>„Interpret - Titel“, nur der Titel oder – solange der Sender keinen Titel liefert – der Sendername
    /// (z. B. „NDR 1 SH KI“ statt „stream“). Ohne Sendernamen bleibt es beim Dateinamen aus der URL.</summary>
    public override string ToString() => Artist.Length > 0 ? Artist + " - " + Title : ShowsStationName ? StationName : Title;

    /// <summary>Liest alle verfügbaren Angaben des Kanals. Ergebnis wie BASS_TAG_GetFromURL: true, wenn die letzte
    /// ausgewertete Quelle verwertbare Angaben lieferte (Metadaten mit leerem StreamTitle ergeben false).</summary>
    public bool ReadFromChannel(int handle)
    {
        ChannelInfo = Bass.BASS_ChannelGetInfo(handle);

        var found = false;
        foreach (var header in ReadStringList(Bass.BASS_ChannelGetTags(handle, BASSTag.BASS_TAG_ICY)))
        {
            found |= ApplyHeader(header);
        }
        foreach (var header in ReadStringList(Bass.BASS_ChannelGetTags(handle, BASSTag.BASS_TAG_HTTP)))
        {
            found |= ApplyHeader(header);
        }
        if (Bitrate == 0)
        {
            var measured = 0f;
            if (Bass.BASS_ChannelGetAttribute(handle, BASSAttribute.BASS_ATTRIB_BITRATE, ref measured) && measured > 0) { Bitrate = (int)Math.Round(measured); }
        }

        var meta = Bass.BASS_ChannelGetTags(handle, BASSTag.BASS_TAG_META);
        HadMeta = meta != IntPtr.Zero;
        if (HadMeta) { return UpdateFromMeta(meta); }

        var comments = ReadStringList(Bass.BASS_ChannelGetTags(handle, BASSTag.BASS_TAG_OGG));
        if (comments.Count > 0) { return ApplyOggComments(comments); }

        return found;
    }

    /// <summary>Wertet Shoutcast-Metadaten aus (Zeiger von BASS_ChannelGetTags mit BASS_TAG_META).
    /// true, wenn ein Titel oder eine StreamUrl gefunden wurde.</summary>
    public bool UpdateFromMeta(IntPtr meta)
    {
        if (meta == IntPtr.Zero) { return false; }
        var changed = false;
        // Felder sind durch ';' getrennt, Werte meist in einfache Anführungszeichen gesetzt: StreamTitle='…';StreamUrl='…';
        foreach (var field in ReadString(meta).Split(';'))
        {
            var eq = field.IndexOf('=');
            if (eq <= 0) { continue; }
            var key = field[..eq].Trim();
            var value = field[(eq + 1)..].Trim().Trim('\'');
            if (key.Equals("StreamTitle", StringComparison.OrdinalIgnoreCase)) { RawStreamTitle = value; }
            if (value.Length == 0) { continue; }
            if (key.Equals("StreamTitle", StringComparison.OrdinalIgnoreCase))
            {
                SetArtistAndTitle(value);
                changed = true;
            }
            else if (key.Equals("StreamUrl", StringComparison.OrdinalIgnoreCase))
            {
                MetaUrl = value;
                changed = true;
            }
        }
        return changed;
    }

    #region Auswertung

    /// <summary>Teilt „Interpret - Titel“ am ersten „ - “. Ohne Trenner wird der Interpret geleert – Bass.Net behielt
    /// hier den Interpreten des vorigen Titels, sodass etwa ein Jingle als „Alter Interpret - Jingle“ erschien.</summary>
    private void SetArtistAndTitle(string value)
    {
        _hasTagTitle = true;
        var sep = value.IndexOf(" - ", StringComparison.Ordinal);
        if (sep >= 0)
        {
            var artist = value[..sep].Trim();
            var title = value[(sep + 3)..].Trim();
            if (artist.Length > 0 && title.Length > 0)
            {
                Artist = artist;
                Title = title;
                return;
            }
        }
        Artist = string.Empty;
        Title = value;
    }

    private bool ApplyHeader(string header)
    {
        var colon = header.IndexOf(':');
        if (colon <= 0) { return false; }
        var key = header[..colon].Trim().ToLowerInvariant();
        var value = header[(colon + 1)..].Trim();
        if (value.Length == 0) { return false; }
        switch (key)
        {
            case "icy-name" or "ice-name": StationName = value; return true;
            case "icy-genre" or "ice-genre": Genre = value; return true;
            case "icy-url" or "ice-url": StationUrl = value; return true;
            case "icy-br" or "ice-bitrate":
                // manche Server senden mehrere Werte („128,128“) – der erste zählt
                var digits = value.Split(',', ';')[0].Trim();
                if (int.TryParse(digits, out var br) && br > 0)
                {
                    if (Bitrate == 0) { Bitrate = br; }
                    return true;
                }
                return false;
            default: return false;
        }
    }

    /// <summary>Vorbis-Kommentare „SCHLÜSSEL=Wert“ (Schlüssel ohne Rücksicht auf Groß-/Kleinschreibung).
    /// Der Titel wird hier nicht am „ - “ geteilt – Icecast liefert Interpret und Titel getrennt, falls bekannt.</summary>
    private bool ApplyOggComments(List<string> comments)
    {
        string? title = null, artist = null;
        foreach (var comment in comments)
        {
            var eq = comment.IndexOf('=');
            if (eq <= 0) { continue; }
            var key = comment[..eq];
            var value = comment[(eq + 1)..].Trim();
            if (key.Equals("TITLE", StringComparison.OrdinalIgnoreCase)) { title = value; }
            else if (key.Equals("ARTIST", StringComparison.OrdinalIgnoreCase)) { artist = value; }
        }
        if (string.IsNullOrEmpty(title) && string.IsNullOrEmpty(artist)) { return false; }
        _hasTagTitle = !string.IsNullOrEmpty(title);
        Title = _hasTagTitle ? title! : DefaultTitle(Url);
        Artist = artist ?? string.Empty;
        return true;
    }

    private static string DefaultTitle(string url)
    {
        try { return Path.GetFileNameWithoutExtension(url); }
        catch (ArgumentException) { return url; }
    }

    #endregion

    #region Rohdaten lesen

    /// <summary>Liest eine Folge nullterminierter Zeichenketten, die mit einer doppelten Null endet (ICY, HTTP, OGG).</summary>
    private static List<string> ReadStringList(IntPtr ptr)
    {
        var list = new List<string>();
        if (ptr == IntPtr.Zero) { return list; }
        while (true)
        {
            var bytes = ReadBytes(ptr);
            if (bytes.Length == 0) { break; }
            list.Add(Decode(bytes));
            ptr += bytes.Length + 1;
        }
        return list;
    }

    private static string ReadString(IntPtr ptr) => ptr == IntPtr.Zero ? string.Empty : Decode(ReadBytes(ptr));

    private static byte[] ReadBytes(IntPtr ptr)
    {
        var length = 0;
        while (Marshal.ReadByte(ptr, length) != 0) { length++; }
        var bytes = new byte[length];
        Marshal.Copy(ptr, bytes, 0, length);
        return bytes;
    }

    /// <summary>UTF-8, wenn die Bytes gültiges UTF-8 sind, sonst Windows-1252 (das „ANSI“ westlicher Sender).</summary>
    private static string Decode(byte[] bytes)
    {
        try { return Utf8Strict.GetString(bytes); }
        catch (DecoderFallbackException) { return Ansi.GetString(bytes); }
    }

    private static Encoding CreateAnsiEncoding()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        try { return Encoding.GetEncoding(1252); }
        catch (ArgumentException) { return Encoding.Latin1; }
    }

    #endregion
}

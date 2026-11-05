using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace NetRadio.cls;

/// <summary>Titel- und Senderangaben eines Internet-Streams, ausgelesen aus den Rohdaten von BASS_ChannelGetTags
/// (ersetzt TAG_INFO/BASS_TAG_GetFromURL aus Bass.Net).
/// <list type="bullet">
/// <item>ICY-/HTTP-Header (Shoutcast/Icecast): icy-name, icy-genre, icy-url, icy-br</item>
/// <item>Shoutcast-Metadaten (BASS_TAG_META): <c>StreamTitle='Interpret - Titel';StreamUrl='…';</c></item>
/// <item>OGG-Kommentare (BASS_TAG_OGG): <c>TITLE=…</c>, <c>ARTIST=…</c></item>
/// </list>
/// Texte werden als UTF-8 gelesen, bei ungültigem UTF-8 als Windows-1252.
/// Thread-sicher: BASS ruft die Syncs (MetaSync/OggSync) aus eigenen Threads auf, während der UI-Thread liest. Rohdaten
/// werden deshalb ohne Sperre von BASS geholt und nur unter Sperre übernommen; <see cref="ToString"/> liest unter derselben Sperre.</summary>
internal sealed class StreamTags(string url)
{
    private static readonly Encoding Utf8Strict = new UTF8Encoding(false, true);
    private static readonly Encoding Ansi = CreateAnsiEncoding();

    /// <summary>Platzhalter-Namen, die manche Server statt eines echten Sendernamens schicken.</summary>
    private static readonly string[] PlaceholderNames = ["no name", "unspecified name", "unknown", "stream"];

    private readonly Lock _sync = new();
    private bool _hasTagTitle; // Titel stammt aus Metadaten/OGG-Kommentaren, nicht aus der URL

    /// <summary>Die URL, mit der der Stream geöffnet wurde.</summary>
    public string Url { get; } = url;

    /// <summary>Titel; ohne Metadaten der Name aus der URL (z. B. „stream“).</summary>
    public string Title { get; private set; } = DefaultTitle(url);

    public string Artist { get; private set; } = string.Empty;

    /// <summary>Sendername aus icy-name/ice-name.</summary>
    public string StationName { get; private set; } = string.Empty;

    public string Genre { get; private set; } = string.Empty;

    /// <summary>Webseite des Senders aus icy-url.</summary>
    public string StationUrl { get; private set; } = string.Empty;

    /// <summary>StreamUrl aus den Shoutcast-Metadaten (oft leer).</summary>
    public string MetaUrl { get; private set; } = string.Empty;

    /// <summary>Bitrate in kbit/s aus icy-br, sonst von BASS gemessen; 0 = unbekannt.</summary>
    public int Bitrate { get; private set; }

    public BASS_CHANNELINFO? ChannelInfo { get; private set; }

    /// <summary>true, wenn <see cref="ToString"/> mangels Titel den Sendernamen zeigt statt des Namens aus der URL.</summary>
    public bool ShowsStationName { get { lock (_sync) { return ShowsStationNameUnlocked(); } } }

    /// <summary>„Interpret - Titel“, nur der Titel oder – solange der Sender keinen Titel liefert – der Sendername
    /// (z. B. „NDR 1 SH KI“ statt „stream“). Ohne Sendernamen bleibt es beim Namen aus der URL.</summary>
    public override string ToString()
    {
        lock (_sync) { return Artist.Length > 0 ? Artist + " - " + Title : ShowsStationNameUnlocked() ? StationName : Title; }
    }

    /// <summary>Liest alle verfügbaren Angaben des Kanals. Ergebnis wie BASS_TAG_GetFromURL: true, wenn die letzte
    /// ausgewertete Quelle verwertbare Angaben lieferte (Metadaten mit leerem StreamTitle ergeben false).</summary>
    public bool ReadFromChannel(int handle)
    {
        // Rohdaten ohne Sperre holen – so wartet kein Thread unter der Sperre auf BASS
        var channelInfo = Bass.BASS_ChannelGetInfo(handle);
        var headers = ReadStringList(Bass.BASS_ChannelGetTags(handle, BASSTag.BASS_TAG_ICY));
        headers.AddRange(ReadStringList(Bass.BASS_ChannelGetTags(handle, BASSTag.BASS_TAG_HTTP)));
        var measured = 0f;
        var hasMeasured = Bass.BASS_ChannelGetAttribute(handle, BASSAttribute.BASS_ATTRIB_BITRATE, ref measured) && measured > 0;
        var metaPtr = Bass.BASS_ChannelGetTags(handle, BASSTag.BASS_TAG_META);
        var meta = metaPtr != IntPtr.Zero ? ReadString(metaPtr) : null;
        var comments = meta is null ? ReadStringList(Bass.BASS_ChannelGetTags(handle, BASSTag.BASS_TAG_OGG)) : [];

        lock (_sync)
        {
            ChannelInfo = channelInfo;
            var found = false;
            foreach (var header in headers) { found |= ApplyHeader(header); }
            if (Bitrate == 0 && hasMeasured) { Bitrate = (int)Math.Round(measured); }
            if (meta is not null) { return ApplyMeta(meta); }
            if (comments.Count > 0) { return ApplyOggComments(comments); }
            return found;
        }
    }

    /// <summary>Wertet Shoutcast-Metadaten aus (Zeiger von BASS_ChannelGetTags mit BASS_TAG_META).
    /// true, wenn ein Titel oder eine StreamUrl gefunden wurde.</summary>
    public bool UpdateFromMeta(IntPtr meta)
    {
        if (meta == IntPtr.Zero) { return false; }
        var text = ReadString(meta);
        lock (_sync) { return ApplyMeta(text); }
    }

    /// <summary>Wert eines Felds aus Shoutcast-Metadaten (<c>StreamTitle='…';StreamUrl='…';</c>) oder null, wenn es fehlt.
    /// Ein Wert in Anführungszeichen endet erst bei <c>';</c> – so bleiben Semikolons und Apostrophe im Titel erhalten
    /// (z. B. „Live; Remastered“, „Don't“, „Lovin'“). Ohne Anführungszeichen endet er beim nächsten Semikolon.</summary>
    internal static string? ParseMetaValue(string meta, string key)
    {
        var search = 0;
        while (true)
        {
            var k = meta.IndexOf(key, search, StringComparison.OrdinalIgnoreCase);
            if (k < 0) { return null; }
            search = k + key.Length;
            if (k > 0 && meta[k - 1] != ';' && !char.IsWhiteSpace(meta[k - 1])) { continue; } // nur am Feldanfang, nicht mitten in einem Wert
            var i = k + key.Length;
            while (i < meta.Length && char.IsWhiteSpace(meta[i])) { i++; }
            if (i >= meta.Length || meta[i] != '=') { continue; }
            i++;
            while (i < meta.Length && char.IsWhiteSpace(meta[i])) { i++; }
            if (i < meta.Length && meta[i] == '\'')
            {
                var start = i + 1;
                var end = meta.IndexOf("';", start, StringComparison.Ordinal);
                if (end < 0) // letztes Feld ohne abschließendes Semikolon
                {
                    end = meta.Length;
                    while (end > start && (meta[end - 1] == ';' || char.IsWhiteSpace(meta[end - 1]))) { end--; }
                    if (end > start && meta[end - 1] == '\'') { end--; }
                }
                return meta[start..end];
            }
            var semicolon = meta.IndexOf(';', i);
            return meta[i..(semicolon < 0 ? meta.Length : semicolon)].Trim();
        }
    }

    #region Auswertung (nur unter _sync aufrufen)

    private bool ShowsStationNameUnlocked() => Artist.Length == 0 && !_hasTagTitle && StationName.Length > 0
        && Array.IndexOf(PlaceholderNames, StationName.ToLowerInvariant()) < 0;

    private bool ApplyMeta(string meta)
    {
        var changed = false;
        if (ParseMetaValue(meta, "StreamTitle") is { Length: > 0 } title)
        {
            SetArtistAndTitle(title);
            changed = true;
        }
        if (ParseMetaValue(meta, "StreamUrl") is { Length: > 0 } metaUrl)
        {
            MetaUrl = metaUrl;
            changed = true;
        }
        return changed;
    }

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
    /// Der Titel wird hier nicht am „ - “ geteilt – Icecast liefert Interpret und Titel getrennt, falls bekannt.
    /// Fehlt TITLE, wird der Interpret allein angezeigt (statt „Interpret - stream“).</summary>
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
        _hasTagTitle = true;
        if (string.IsNullOrEmpty(title))
        {
            Title = artist!;
            Artist = string.Empty;
        }
        else
        {
            Title = title;
            Artist = artist ?? string.Empty;
        }
        return true;
    }

    /// <summary>Name aus der URL als Titel, solange nichts Besseres vorliegt: letzter Pfadteil ohne Endung und ohne
    /// Abfrage („…/stream.mp3?x=1“ → „stream“), bei „…/live/“ der Ordner („live“), ohne Pfad der Servername.</summary>
    private static string DefaultTitle(string url)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            var path = uri.AbsolutePath.TrimEnd('/');
            var name = Path.GetFileNameWithoutExtension(path[(path.LastIndexOf('/') + 1)..]);
            return name.Length > 0 ? Uri.UnescapeDataString(name) : uri.Host;
        }
        try { return Path.GetFileNameWithoutExtension(url.TrimEnd('/')) is { Length: > 0 } fileName ? fileName : url; }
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

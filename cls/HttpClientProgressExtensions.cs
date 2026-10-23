using System;
using System.Buffers;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace NetRadio.cls;

/// <summary>Download per HttpClient mit Fortschrittsanzeige in Prozent (0–100), z. B. für das Setup-Update.</summary>
public static class HttpClientProgressExtensions
{
    private const int ChunkSize = 81920; // gleiche Blockgröße wie Stream.CopyToAsync

    /// <summary>Lädt <paramref name="requestUrl"/> nach <paramref name="destination"/> und meldet den Fortschritt
    /// in ganzen Prozentschritten. Ohne bekannte Dateigröße (kein Content-Length) wird nur kopiert, ohne Meldungen.
    /// Wirft bei HTTP-Fehlern (404, 500 …) eine HttpRequestException.</summary>
    public static async Task DownloadDataAsync(this HttpClient client, string requestUrl, Stream destination, IProgress<float>? progress = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(destination);

        // Nur die Header abwarten, damit der Inhalt gestreamt statt erst komplett in den Speicher geladen wird
        using var response = await client.GetAsync(requestUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        var totalBytes = response.Content.Headers.ContentLength ?? 0;
        await using var source = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);

        if (progress is null || totalBytes <= 0)
        {
            await source.CopyToAsync(destination, cancellationToken).ConfigureAwait(false);
            return;
        }

        var buffer = ArrayPool<byte>.Shared.Rent(ChunkSize);
        try
        {
            long received = 0;
            var lastPercent = -1;
            int count;
            while ((count = await source.ReadAsync(buffer.AsMemory(0, ChunkSize), cancellationToken).ConfigureAwait(false)) > 0)
            {
                await destination.WriteAsync(buffer.AsMemory(0, count), cancellationToken).ConfigureAwait(false);
                received += count;

                // Nur bei Änderung um ganze Prozentpunkte melden (spart UI-Aufrufe); gedeckelt auf 100,
                // falls der Server mehr liefert als angekündigt (ProgressBar.Maximum ist 100)
                var percent = (int)Math.Min(100, received * 100 / totalBytes);
                if (percent != lastPercent)
                {
                    lastPercent = percent;
                    progress.Report(percent);
                }
            }
        }
        finally { ArrayPool<byte>.Shared.Return(buffer); }
    }
}

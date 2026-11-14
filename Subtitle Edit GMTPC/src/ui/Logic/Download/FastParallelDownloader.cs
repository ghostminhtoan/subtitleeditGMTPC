using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Nikse.SubtitleEdit.UiLogic.Http;

namespace Nikse.SubtitleEdit.Logic.Download;

/// <summary>
/// Trình tải xuống đa luồng siêu tốc (16 connections song song) tương tự Internet Download Manager (IDM) / aria2.
/// Tự động chia file thành N phân đoạn độc lập (HTTP Range requests), tải đồng thời và ghi trực tiếp vào đĩa.
/// </summary>
public static class FastParallelDownloader
{
    public const int DefaultConnections = 16;
    private const int BufferSize = 65536; // 64KB buffer per stream
    private const int MaxChunkRetries = 5;

    public record DownloadProgressReport(
        long BytesDownloaded,
        long TotalBytes,
        double ProgressPercentage,
        double SpeedBytesPerSec,
        int ActiveConnections,
        double RemainingSeconds);

    private sealed class DownloadChunk
    {
        public int Id { get; }
        public long StartOffset { get; }
        public long EndOffset { get; }
        public long BytesDownloaded { get; set; }
        public long TotalLength => EndOffset - StartOffset + 1;
        public long CurrentOffset => StartOffset + BytesDownloaded;
        public bool IsCompleted => BytesDownloaded >= TotalLength;

        public DownloadChunk(int id, long startOffset, long endOffset)
        {
            Id = id;
            StartOffset = startOffset;
            EndOffset = endOffset;
            BytesDownloaded = 0;
        }
    }

    public static async Task DownloadFileAsync(
        string url,
        string destinationPath,
        IProgress<DownloadProgressReport>? progress = null,
        CancellationToken cancellationToken = default,
        int connections = DefaultConnections,
        HttpClient? customHttpClient = null)
    {
        if (string.IsNullOrWhiteSpace(url))
            throw new ArgumentException("Download URL cannot be null or empty", nameof(url));
        if (string.IsNullOrWhiteSpace(destinationPath))
            throw new ArgumentException("Destination path cannot be null or empty", nameof(destinationPath));

        var dir = Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var partPath = destinationPath + ".part";
        using var client = customHttpClient ?? HttpClientFactoryWithProxy.CreateHttpClientWithProxy();

        // 1. Gửi request HEAD/GET ban đầu để lấy Content-Length, URL thực tế (sau redirect) và kiểm tra hỗ trợ Range
        var (totalBytes, resolvedUrl, supportsRange) = await ProbeUrlAsync(client, url, cancellationToken).ConfigureAwait(false);

        // Nếu file nhỏ (< 2MB) hoặc máy chủ không hỗ trợ Range -> Tải 1 luồng thông thường
        if (!supportsRange || totalBytes < 2 * 1024 * 1024 || connections <= 1)
        {
            await DownloadSingleStreamAsync(client, resolvedUrl, partPath, totalBytes, progress, cancellationToken).ConfigureAwait(false);
            if (File.Exists(destinationPath)) File.Delete(destinationPath);
            File.Move(partPath, destinationPath, true);
            return;
        }

        // Điều chỉnh số luồng tối ưu: tối đa `connections` (mặc định 16), mỗi luồng tối thiểu 512KB
        var numConnections = Math.Max(1, Math.Min(connections, (int)(totalBytes / (512 * 1024))));
        var chunkSize = totalBytes / numConnections;

        var chunks = new List<DownloadChunk>(numConnections);
        for (int i = 0; i < numConnections; i++)
        {
            var start = i * chunkSize;
            var end = (i == numConnections - 1) ? totalBytes - 1 : ((i + 1) * chunkSize - 1);
            chunks.Add(new DownloadChunk(i, start, end));
        }

        // Pre-allocate file đĩa NTFS (chống phân mảnh đĩa, tối đa hóa I/O giống IDM)
        await using (var fs = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.ReadWrite, 4096, false))
        {
            fs.SetLength(totalBytes);
        }

        long totalDownloadedBytes = 0;
        var activeConnectionsCount = numConnections;
        var sw = Stopwatch.StartNew();
        var lastReportBytes = 0L;
        var lastReportTime = sw.ElapsedMilliseconds;
        double currentSpeed = 0;

        // Timer/task phụ để cập nhật tốc độ và tiến độ IDM mượt mà lên UI (mỗi 150ms)
        using var progressCts = new CancellationTokenSource();
        var progressTask = Task.Run(async () =>
        {
            while (!progressCts.Token.IsCancellationRequested)
            {
                await Task.Delay(150, progressCts.Token).ConfigureAwait(false);
                var now = sw.ElapsedMilliseconds;
                var dt = (now - lastReportTime) / 1000.0;
                var curDownloaded = Interlocked.Read(ref totalDownloadedBytes);
                if (dt >= 0.2)
                {
                    var dBytes = curDownloaded - lastReportBytes;
                    currentSpeed = Math.Max(0.0, dBytes / dt);
                    lastReportBytes = curDownloaded;
                    lastReportTime = now;
                }

                var pct = totalBytes > 0 ? (double)curDownloaded / totalBytes * 100.0 : 0.0;
                var remainingSec = (currentSpeed > 1000) ? Math.Max(0.0, (totalBytes - curDownloaded) / currentSpeed) : 0.0;

                progress?.Report(new DownloadProgressReport(
                    curDownloaded,
                    totalBytes,
                    Math.Min(100.0, pct),
                    currentSpeed,
                    Volatile.Read(ref activeConnectionsCount),
                    remainingSec));
            }
        }, progressCts.Token);

        try
        {
            // Chạy song song 16 luồng kết nối đồng thời
            var downloadTasks = new Task[numConnections];
            for (int i = 0; i < numConnections; i++)
            {
                var chunk = chunks[i];
                downloadTasks[i] = DownloadChunkWithRetryAsync(
                    client,
                    resolvedUrl,
                    partPath,
                    chunk,
                    read => Interlocked.Add(ref totalDownloadedBytes, read),
                    () => Interlocked.Decrement(ref activeConnectionsCount),
                    cancellationToken);
            }

            await Task.WhenAll(downloadTasks).ConfigureAwait(false);
        }
        finally
        {
            progressCts.Cancel();
            try { await progressTask.ConfigureAwait(false); } catch { }
        }

        // Báo cáo hoàn tất 100%
        progress?.Report(new DownloadProgressReport(totalBytes, totalBytes, 100.0, currentSpeed, 0, 0.0));

        // Hoàn tất an toàn
        if (File.Exists(destinationPath))
        {
            File.Delete(destinationPath);
        }
        File.Move(partPath, destinationPath, true);
    }

    private static async Task<(long TotalBytes, string ResolvedUrl, bool SupportsRange)> ProbeUrlAsync(
        HttpClient client,
        string url,
        CancellationToken cancellationToken)
    {
        // Gửi thử request Range: bytes=0-0 để vừa lấy redirect URL thực tế vừa kiểm tra Range support và Content-Length
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Range = new RangeHeaderValue(0, 0);

            using var resp = await client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            var resolvedUrl = resp.RequestMessage?.RequestUri?.ToString() ?? url;

            if (resp.StatusCode == HttpStatusCode.PartialContent && resp.Content.Headers.ContentRange?.Length is { } len)
            {
                return (len, resolvedUrl, true);
            }

            // Fallback: nếu server không chấp nhận 206 nhưng trả 200 kèm Content-Length
            if (resp.IsSuccessStatusCode)
            {
                var total = resp.Content.Headers.ContentLength ?? -1;
                var acceptRanges = resp.Headers.AcceptRanges?.Contains("bytes") == true;
                return (total, resolvedUrl, acceptRanges);
            }
        }
        catch
        {
            // Bỏ qua lỗi probe, sẽ thử tiếp bằng GET tiêu chuẩn
        }

        // Thử lại bằng request HEAD đơn giản
        try
        {
            using var headReq = new HttpRequestMessage(HttpMethod.Head, url);
            using var headResp = await client.SendAsync(headReq, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            var resolvedUrl = headResp.RequestMessage?.RequestUri?.ToString() ?? url;
            var total = headResp.Content.Headers.ContentLength ?? -1;
            var acceptRanges = headResp.Headers.AcceptRanges?.Contains("bytes") == true;
            return (total, resolvedUrl, acceptRanges);
        }
        catch
        {
            return (-1, url, false);
        }
    }

    private static async Task DownloadChunkWithRetryAsync(
        HttpClient client,
        string url,
        string filePath,
        DownloadChunk chunk,
        Action<int> onBytesRead,
        Action onConnectionFinished,
        CancellationToken cancellationToken)
    {
        try
        {
            var attempt = 0;
            while (!chunk.IsCompleted)
            {
                attempt++;
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    using var req = new HttpRequestMessage(HttpMethod.Get, url);
                    req.Headers.Range = new RangeHeaderValue(chunk.CurrentOffset, chunk.EndOffset);

                    using var resp = await client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);

                    if (resp.StatusCode != HttpStatusCode.PartialContent && resp.StatusCode != HttpStatusCode.OK)
                    {
                        resp.EnsureSuccessStatusCode();
                    }

                    await using var contentStream = await resp.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);

                    // Mở luồng ghi trực tiếp vào vị trí tương ứng trong file chung
                    await using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Write, FileShare.ReadWrite, BufferSize, useAsync: true);
                    fs.Seek(chunk.CurrentOffset, SeekOrigin.Begin);

                    var buffer = new byte[BufferSize];
                    while (chunk.BytesDownloaded < chunk.TotalLength)
                    {
                        var maxToRead = (int)Math.Min(buffer.Length, chunk.TotalLength - chunk.BytesDownloaded);
                        var read = await contentStream.ReadAsync(buffer.AsMemory(0, maxToRead), cancellationToken).ConfigureAwait(false);
                        if (read <= 0) break;

                        await fs.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                        chunk.BytesDownloaded += read;
                        onBytesRead(read);
                    }

                    if (chunk.IsCompleted)
                    {
                        break;
                    }
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception)
                {
                    if (attempt >= MaxChunkRetries)
                    {
                        throw;
                    }
                    var delayMs = 500 * (int)Math.Pow(2, attempt - 1);
                    await Task.Delay(delayMs, cancellationToken).ConfigureAwait(false);
                }
            }
        }
        finally
        {
            onConnectionFinished();
        }
    }

    private static async Task DownloadSingleStreamAsync(
        HttpClient client,
        string url,
        string destinationPartPath,
        long totalBytes,
        IProgress<DownloadProgressReport>? progress,
        CancellationToken cancellationToken)
    {
        using var resp = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();

        var resolvedTotal = resp.Content.Headers.ContentLength ?? totalBytes;
        await using var contentStream = await resp.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await using var fs = new FileStream(destinationPartPath, FileMode.Create, FileAccess.Write, FileShare.None, BufferSize, true);

        var buffer = new byte[BufferSize];
        long totalRead = 0;
        var sw = Stopwatch.StartNew();
        var lastReportTime = 0L;
        var lastReportBytes = 0L;
        double speed = 0;

        int read;
        while ((read = await contentStream.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken).ConfigureAwait(false)) > 0)
        {
            await fs.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
            totalRead += read;

            var now = sw.ElapsedMilliseconds;
            if (now - lastReportTime >= 150)
            {
                var dt = (now - lastReportTime) / 1000.0;
                if (dt > 0)
                {
                    speed = (totalRead - lastReportBytes) / dt;
                    lastReportBytes = totalRead;
                    lastReportTime = now;
                }

                var pct = resolvedTotal > 0 ? (double)totalRead / resolvedTotal * 100.0 : 0.0;
                var remainingSec = (speed > 1000 && resolvedTotal > 0) ? (resolvedTotal - totalRead) / speed : 0.0;

                progress?.Report(new DownloadProgressReport(
                    totalRead,
                    resolvedTotal,
                    Math.Min(100.0, pct),
                    speed,
                    1,
                    remainingSec));
            }
        }
    }

    public static string FormatSpeed(double bytesPerSec)
    {
        if (bytesPerSec >= 1024 * 1024)
            return $"{bytesPerSec / (1024 * 1024):0.0} MB/s";
        if (bytesPerSec >= 1024)
            return $"{bytesPerSec / 1024:0.0} KB/s";
        return $"{bytesPerSec:0} B/s";
    }

    public static string FormatRemainingTime(double remainingSeconds)
    {
        if (remainingSeconds <= 0 || double.IsInfinity(remainingSeconds) || double.IsNaN(remainingSeconds))
            return "--";
        var ts = TimeSpan.FromSeconds(remainingSeconds);
        if (ts.TotalHours >= 1)
            return $"{ts.Hours}h {ts.Minutes}m";
        if (ts.TotalMinutes >= 1)
            return $"{ts.Minutes}m {ts.Seconds}s";
        return $"{ts.Seconds}s";
    }
}

using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Net;

namespace VanaportalPatcher;

internal sealed class PatchService
{
    private static readonly Uri ManifestUri = new("https://vana-portal.com/api/v1/downloads");
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(30) };
    private readonly string _cacheRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VanaPortal", "Patcher", "downloads");

    public async Task<IReadOnlyList<DownloadItem>> GetAvailableAsync(CancellationToken cancellationToken)
    {
        using var response = await Http.GetAsync(ManifestUri, cancellationToken);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        var items = new List<DownloadItem>();
        ReadItems(document.RootElement, items);
        return items.Where(x => x.Available && x.Kind.Equals("full", StringComparison.OrdinalIgnoreCase) && x.Id.StartsWith("ffxi-", StringComparison.OrdinalIgnoreCase)).ToArray();
    }

    private static void ReadItems(JsonElement element, List<DownloadItem> items)
    {
        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in element.EnumerateArray()) ReadItems(child, items);
        }
        else if (element.ValueKind == JsonValueKind.Object)
        {
            if (element.TryGetProperty("id", out _))
            {
                try { var item = element.Deserialize<DownloadItem>(); if (item is not null) items.Add(item); } catch (JsonException) { }
            }
            else foreach (var property in element.EnumerateObject()) ReadItems(property.Value, items);
        }
    }

    public async Task<string> DownloadAsync(DownloadItem item, IProgress<double> progress, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_cacheRoot);
        var safeName = Path.GetFileName(item.Filename);
        if (string.IsNullOrWhiteSpace(safeName)) throw new InvalidDataException("The manifest did not provide a valid filename.");
        if (!Uri.TryCreate(item.DownloadPath, UriKind.Absolute, out var downloadUri) || downloadUri.Scheme != Uri.UriSchemeHttps)
            throw new InvalidDataException("The manifest download URL is invalid or is not HTTPS.");
        var file = Path.Combine(_cacheRoot, safeName);
        var partial = file + ".download";
        try
        {
            using (var response = await Http.GetAsync(downloadUri, HttpCompletionOption.ResponseHeadersRead, cancellationToken))
            {
                if (!response.IsSuccessStatusCode)
                    throw new HttpRequestException($"Download server returned {(int)response.StatusCode} ({response.ReasonPhrase}).", null, response.StatusCode);
                var total = response.Content.Headers.ContentLength ?? item.SizeBytes;
                await using var input = await response.Content.ReadAsStreamAsync(cancellationToken);
                await using var output = new FileStream(partial, FileMode.Create, FileAccess.Write, FileShare.None, 131072, true);
                var buffer = new byte[131072]; long readTotal = 0; int read;
                progress.Report(total > 0 ? 0 : -1);
                var lastReportedBytes = 0L;
                while ((read = await input.ReadAsync(buffer, cancellationToken)) != 0)
                {
                    await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                    readTotal += read;
                    if (total <= 0 || readTotal - lastReportedBytes >= 1024 * 1024 || readTotal == total)
                    {
                        progress.Report(total > 0 ? Math.Min(1, (double)readTotal / total) : -1);
                        lastReportedBytes = readTotal;
                    }
                }
                await output.FlushAsync(cancellationToken);
                if (item.SizeBytes > 0 && readTotal != item.SizeBytes)
                    throw new InvalidDataException($"Download ended early: received {readTotal:N0} of {item.SizeBytes:N0} bytes.");
            }
            var algorithm = item.ChecksumAlgorithm.ToUpperInvariant().Replace("-", "");
            if (algorithm is "SHA256" or "SHA512")
            {
                progress.Report(-2);
                var actual = await Task.Run(async () =>
                {
                    await using var verify = File.OpenRead(partial);
                    return algorithm == "SHA256"
                        ? Convert.ToHexString(await SHA256.HashDataAsync(verify, cancellationToken))
                        : Convert.ToHexString(await SHA512.HashDataAsync(verify, cancellationToken));
                }, cancellationToken);
                if (!actual.Equals(item.Checksum, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("The downloaded file failed its SHA checksum check.");
            }
            else if (!string.IsNullOrEmpty(item.Checksum)) throw new InvalidDataException($"Unsupported checksum algorithm: {item.ChecksumAlgorithm}");
            File.Move(partial, file, true);
            progress.Report(1);
            return file;
        }
        catch
        {
            try { if (File.Exists(partial)) File.Delete(partial); } catch { }
            throw;
        }
    }

    public static async Task InstallAsync(DownloadItem item, string archive, string gamePath, IProgress<double> progress, CancellationToken cancellationToken)
    {
        var stage = Path.Combine(Path.GetDirectoryName(archive)!, "staging-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        try
        {
            await Task.Run(() => ZipFile.ExtractToDirectory(archive, stage, true), cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            var root = stage;
            var dirs = Directory.GetDirectories(stage);
            if (!Directory.Exists(Path.Combine(root, "ROM")) && dirs.Length == 1) root = dirs[0];
            var files = Directory.GetFiles(root, "*", SearchOption.AllDirectories);
            if (files.Length == 0) throw new InvalidDataException("The patch archive contains no files.");
            foreach (var sourceDirectory in Directory.GetDirectories(root, "*", SearchOption.AllDirectories))
            {
                cancellationToken.ThrowIfCancellationRequested();
                Directory.CreateDirectory(Path.Combine(gamePath, Path.GetRelativePath(root, sourceDirectory)));
            }
            for (var index = 0; index < files.Length; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                File.Copy(files[index], Path.Combine(gamePath, Path.GetRelativePath(root, files[index])), true);
                progress.Report((double)(index + 1) / files.Length);
            }
        }
        finally { try { Directory.Delete(stage, true); } catch { } }
    }
}

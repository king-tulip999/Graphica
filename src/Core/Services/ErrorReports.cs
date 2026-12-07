using System.IO;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Core.Config;

namespace Core.Services;

internal static class ErrorReports
{
    public const string TimeHeader = "X-Report-Time";
    public const string SignatureHeader = "X-Report-Signature";
    private const int QueueCap = 20;
    private const int SendsPerRun = 10;
    private const int TextCap = 16 * 1024;
    public const string TargetUrl = "https://distrotv.pages.dev/error-reports.json";
    private static readonly TimeSpan KeepFor = TimeSpan.FromDays(30);
    private static readonly TimeSpan RetryTargetAfter = TimeSpan.FromMinutes(10);

    private static ErrorReportSettings? _settings;
    private static ErrorReportSettings? _target;
    private static DateTime _targetTried = DateTime.MinValue;
    private static bool _on;
    private static readonly HashSet<string> Seen = new(StringComparer.Ordinal);
    private static readonly object Gate = new();
    private static readonly SemaphoreSlim Sending = new(1, 1);
    private static int _sent;
    private static HttpClient? _http;

    public static bool Supported => (AppIdentity.IsTecnica || AppIdentity.IsVelocita) && !AppIdentity.SimHub;

    public static string Folder => Path.Combine(ConfigStore.Folder, "error-reports");

    public static void Use(ErrorReportSettings settings)
    {
        if (!Supported) return;
        _settings = settings;
        _on = true;
        Task.Run(async () =>
        {
            await Task.Delay(TimeSpan.FromSeconds(15)).ConfigureAwait(false);
            await SendPendingAsync().ConfigureAwait(false);
        });
    }

    public static bool Configured(ErrorReportSettings? s) =>
        s is not null && Endpoint(s.Address) is not null && !string.IsNullOrWhiteSpace(s.Key);

    public static void Record(Exception ex, bool crash)
    {
        try
        {
            if (!_on || Ignored(ex)) return;
            string signature = ex.GetType().FullName + "|" + FirstFrame(ex);
            lock (Gate)
                if (!Seen.Add(signature)) return;
            string json = Build(ex, crash ? "crash" : "error", Guid.NewGuid(), DateTime.UtcNow);
            Enqueue(json);
            if (!crash) Task.Run(SendPendingAsync);
        }
        catch
        {
        }
    }

    internal static bool Ignored(Exception ex) =>
        ex.GetBaseException() is OperationCanceledException or HttpRequestException or SocketException;

    internal static string Build(Exception ex, string kind, Guid id, DateTime utc)
    {
        var report = new Dictionary<string, string>
        {
            ["id"] = id.ToString("N"),
            ["app"] = AppIdentity.Name,
            ["version"] = UpdateService.Show(UpdateService.Current),
            ["build"] = AppIdentity.DevBuild ? "dev" : "release",
            ["windows"] = DiagnosticReport.WindowsVersion(),
            ["time"] = utc.ToString("O", System.Globalization.CultureInfo.InvariantCulture),
            ["kind"] = kind,
            ["type"] = ex.GetType().FullName ?? ex.GetType().Name,
            ["message"] = Cap(Clean(ex.Message), 2048),
            ["details"] = Cap(Clean(ex.ToString()), TextCap),
        };
        return JsonSerializer.Serialize(report);
    }

    private static readonly Regex AnyPath = new(@"(?i)(?:[a-z]:|\\\\[^\\\s""']+)\\(?:[^\\\r\n""'<>|:*?]+\\)*", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    internal static string Clean(string text)
    {
        text = DiagnosticReport.Scrub(text, Environment.UserName, Environment.MachineName, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        return AnyPath.Replace(text, @"<path>\");
    }

    private static string Cap(string text, int max) => text.Length <= max ? text : text[..max] + " …";

    private static string FirstFrame(Exception ex)
    {
        string trace = ex.GetBaseException().StackTrace ?? "";
        int end = trace.IndexOf('\n');
        return (end < 0 ? trace : trace[..end]).Trim();
    }

    internal static Uri? Endpoint(string? address)
    {
        if (string.IsNullOrWhiteSpace(address)) return null;
        string text = address.Trim();
        if (!text.Contains("://", StringComparison.Ordinal)) text = "http://" + text;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) || uri.Host.Length == 0)
            return null;
        return new Uri(uri.GetLeftPart(UriPartial.Authority) + uri.AbsolutePath.TrimEnd('/') + "/report");
    }

    internal static string Sign(string key, string time, string body)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(key.Trim()));
        return Convert.ToHexStringLower(hmac.ComputeHash(Encoding.UTF8.GetBytes(time + "\n" + body)));
    }

    private static void Enqueue(string json)
    {
        lock (Gate)
        {
            Directory.CreateDirectory(Folder);
            var files = new DirectoryInfo(Folder).GetFiles("*.json").OrderByDescending(f => f.Name, StringComparer.Ordinal).ToList();
            foreach (var file in files.Skip(QueueCap - 1).Concat(files.Take(QueueCap - 1).Where(f => DateTime.UtcNow - f.LastWriteTimeUtc > KeepFor)))
                file.Delete();
            string name = DateTime.UtcNow.ToString("yyyyMMddHHmmssfff", System.Globalization.CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N")[..8] + ".json";
            string temp = Path.Combine(Folder, name + ".tmp");
            File.WriteAllText(temp, json);
            File.Move(temp, Path.Combine(Folder, name));
        }
    }

    public static async Task SendPendingAsync()
    {
        if (!_on || !Directory.Exists(Folder) || !await Sending.WaitAsync(0).ConfigureAwait(false)) return;
        try
        {
            var target = await TargetAsync().ConfigureAwait(false);
            if (!Configured(target)) return;
            foreach (var file in Directory.GetFiles(Folder, "*.json").Order(StringComparer.Ordinal))
            {
                if (_sent >= SendsPerRun) return;
                string body = await File.ReadAllTextAsync(file).ConfigureAwait(false);
                var result = await PostAsync(target!, body).ConfigureAwait(false);
                if (result == SendResult.Failed) return;
                _sent++;
                File.Delete(file);
            }
        }
        catch
        {
        }
        finally
        {
            Sending.Release();
        }
    }

    private static async Task<ErrorReportSettings?> TargetAsync()
    {
        if (Configured(_settings)) return _settings;
        if (_target is not null || DateTime.UtcNow - _targetTried < RetryTargetAfter) return _target;
        _targetTried = DateTime.UtcNow;
        try
        {
            using var response = await Http.GetAsync(TargetUrl).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
                _target = ParseTarget(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
        }
        catch
        {
        }
        return _target;
    }

    internal static ErrorReportSettings? ParseTarget(string json)
    {
        try
        {
            var target = JsonSerializer.Deserialize<ErrorReportSettings>(json.TrimStart('﻿'), new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            return Configured(target) ? target : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static HttpClient Http => _http ??= new HttpClient { Timeout = TimeSpan.FromSeconds(10) };

    public enum SendResult { Sent, Rejected, Failed }

    public static async Task<SendResult> PostAsync(ErrorReportSettings settings, string body)
    {
        if (Endpoint(settings.Address) is not { } url || string.IsNullOrWhiteSpace(settings.Key)) return SendResult.Failed;
        try
        {
            string time = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture);
            using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
            request.Headers.Add(TimeHeader, time);
            request.Headers.Add(SignatureHeader, Sign(settings.Key, time, body));
            using var response = await Http.SendAsync(request).ConfigureAwait(false);
            int code = (int)response.StatusCode;
            return response.IsSuccessStatusCode ? SendResult.Sent : code is 400 or 413 ? SendResult.Rejected : SendResult.Failed;
        }
        catch
        {
            return SendResult.Failed;
        }
    }

    public static Task<SendResult> SendTestAsync(ErrorReportSettings settings) =>
        PostAsync(settings, Build(new InvalidOperationException("Test report"), "test", Guid.NewGuid(), DateTime.UtcNow));
}

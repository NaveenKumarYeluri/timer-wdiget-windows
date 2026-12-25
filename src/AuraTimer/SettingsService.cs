using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace AuraTimer;

public static class SettingsService
{
    public const int MaxSettingsFileBytes = 1024 * 1024; // 1 MB
    public const int MaxChimeFileBytes = 5 * 1024 * 1024; // 5 MB
    public const int MaxTimers = 50;
    public const int MaxQuickStarts = 20;
    public const int MaxLabelLength = 120;
    public const int MaxQuickMinutes = 1440; // 24 hours
    public const double MaxTimerSeconds = 999 * 3600 + 59 * 60 + 59; // 999:59:59
    public const double MinWindowWidth = 340;
    public const double MinWindowHeight = 420;
    public const double MaxWindowDimension = 4096;

    public static readonly HashSet<string> ValidAccents = new(StringComparer.OrdinalIgnoreCase)
    {
        "Blue", "Orange", "Red", "Green", "Purple", "Teal"
    };

    private static readonly string Folder =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AuraTimer");

    private static readonly string FilePath = Path.Combine(Folder, "settings.json");

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        MaxDepth = 8
    };

    public static AppSettings Load()
    {
        try
        {
            if (IsReparsePoint(Folder) || IsReparsePoint(FilePath))
                return new AppSettings();

            using var stream = new FileStream(
                FilePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read);

            // Read bounded bytes directly from the open stream to avoid TOCTOU races.
            var buffer = new byte[MaxSettingsFileBytes + 1];
            var totalRead = 0;
            while (totalRead < buffer.Length)
            {
                var read = stream.Read(buffer, totalRead, buffer.Length - totalRead);
                if (read == 0) break;
                totalRead += read;
            }

            if (totalRead == 0 || totalRead > MaxSettingsFileBytes)
                return new AppSettings();

            var settings = JsonSerializer.Deserialize<AppSettings>(
                buffer.AsSpan(0, totalRead),
                Options);
            return Sanitize(settings ?? new AppSettings());
        }
        catch
        {
            return new AppSettings();
        }
    }

    public static void Save(AppSettings settings)
    {
        string? tempPath = null;
        try
        {
            Directory.CreateDirectory(Folder);
            if (IsReparsePoint(Folder) || IsReparsePoint(FilePath))
                return;

            var jsonBytes = JsonSerializer.SerializeToUtf8Bytes(Sanitize(settings), Options);
            if (jsonBytes.Length > MaxSettingsFileBytes)
                return;

            tempPath = Path.Combine(Folder, $"settings.{Guid.NewGuid():N}.tmp");
            using (var stream = new FileStream(
                tempPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 4096,
                options: FileOptions.WriteThrough))
            {
                stream.Write(jsonBytes);
                stream.Flush(flushToDisk: true);
            }

            File.Move(tempPath, FilePath, overwrite: true);
        }
        catch
        {
            if (tempPath != null)
            {
                try { File.Delete(tempPath); } catch { }
            }
            // Saving is best-effort; the app should keep working without it.
        }
    }

    public static bool IsReparsePoint(string path)
    {
        try
        {
            if (!File.Exists(path) && !Directory.Exists(path)) return false;
            return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
        }
        catch
        {
            return true;
        }
    }

    public static string SanitizeLabel(string? label)
    {
        if (string.IsNullOrWhiteSpace(label)) return string.Empty;
        var sb = new StringBuilder(Math.Min(label.Length, MaxLabelLength));
        foreach (var ch in label.Trim())
        {
            if (sb.Length >= MaxLabelLength) break;
            if (char.IsControl(ch) || IsBidiControl(ch)) continue;
            sb.Append(ch);
        }
        return sb.ToString().Trim();
    }

    private static bool IsBidiControl(char ch) =>
        ch is '\u200E' or '\u200F'
            or (>= '\u202A' and <= '\u202E')
            or (>= '\u2066' and <= '\u2069');

    public static AppSettings Sanitize(AppSettings settings)
    {
        settings.BaseTheme = settings.BaseTheme == "Black" ? "Black" : "White";
        settings.Accent = !string.IsNullOrWhiteSpace(settings.Accent) && ValidAccents.Contains(settings.Accent)
            ? settings.Accent
            : "Blue";

        settings.FullWidth = SanitizeDimension(settings.FullWidth, 460, MinWindowWidth, MaxWindowDimension);
        settings.FullHeight = SanitizeDimension(settings.FullHeight, 720, MinWindowHeight, MaxWindowDimension);
        settings.WidgetWidth = SanitizeDimension(settings.WidgetWidth, 380, MinWindowWidth, MaxWindowDimension);
        settings.WidgetHeight = SanitizeDimension(settings.WidgetHeight, 640, MinWindowHeight, MaxWindowDimension);

        var quick = settings.WidgetQuickSeconds?
            .Where(s => s >= 1 && s <= MaxQuickMinutes * 60)
            .Order()
            .Take(MaxQuickStarts)
            .ToList();
        settings.WidgetQuickSeconds = quick is { Count: > 0 }
            ? quick
            : new List<int> { 20 * 60, 25 * 60, 30 * 60 };

        settings.Timers = settings.Timers?
            .Where(t => t != null && double.IsFinite(t.DurationSeconds) && t.DurationSeconds >= 1 && t.DurationSeconds <= MaxTimerSeconds)
            .Take(MaxTimers)
            .Select(t =>
            {
                var remaining = double.IsFinite(t.RemainingSeconds)
                    ? Math.Clamp(t.RemainingSeconds, 0, t.DurationSeconds)
                    : t.DurationSeconds;
                var isCompleted = t.IsCompleted || remaining <= 0;
                return new SavedTimer
                {
                    DurationSeconds = t.DurationSeconds,
                    RemainingSeconds = isCompleted ? 0 : remaining,
                    Label = SanitizeLabel(t.Label),
                    IsCompleted = isCompleted,
                    WasRunning = !isCompleted && t.WasRunning
                };
            })
            .ToList() ?? new List<SavedTimer>();

        return settings;
    }

    public static double SanitizeDimension(double value, double fallback, double min, double max) =>
        double.IsFinite(value) ? Math.Clamp(value, min, max) : fallback;
}

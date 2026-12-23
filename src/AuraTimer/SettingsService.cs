using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace AuraTimer;

public static class SettingsService
{
    public const int MaxSettingsFileBytes = 1024 * 1024; // 1 MB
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
        AllowTrailingCommas = true
    };

    public static AppSettings Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return new AppSettings();
            var info = new FileInfo(FilePath);
            if (info.Length > MaxSettingsFileBytes) return new AppSettings();

            var json = File.ReadAllText(FilePath);
            var settings = JsonSerializer.Deserialize<AppSettings>(json, Options);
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
            var json = JsonSerializer.Serialize(Sanitize(settings), Options);
            tempPath = Path.Combine(Folder, $"settings.{Guid.NewGuid():N}.tmp");
            File.WriteAllText(tempPath, json);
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

    public static string SanitizeLabel(string? label)
    {
        if (string.IsNullOrWhiteSpace(label)) return string.Empty;
        var trimmed = label.Trim();
        return trimmed.Length > MaxLabelLength ? trimmed[..MaxLabelLength] : trimmed;
    }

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
            .Select(t => new SavedTimer
            {
                DurationSeconds = t.DurationSeconds,
                RemainingSeconds = double.IsFinite(t.RemainingSeconds)
                    ? Math.Clamp(t.RemainingSeconds, 0, t.DurationSeconds)
                    : t.DurationSeconds,
                Label = SanitizeLabel(t.Label),
                IsCompleted = t.IsCompleted,
                WasRunning = t.WasRunning
            })
            .ToList() ?? new List<SavedTimer>();

        return settings;
    }

    private static double SanitizeDimension(double value, double fallback, double min, double max) =>
        double.IsFinite(value) ? Math.Clamp(value, min, max) : fallback;
}

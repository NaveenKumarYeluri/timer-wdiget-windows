# AGENTS.md

Guidance for AI coding agents and contributors working in **Aura Timer**.

## Project Overview

- **Type:** Windows 11/10 WPF desktop timer widget (`net11.0-windows10.0.19041.0`).
- **Entry point:** `src/AuraTimer/App.xaml` -> `MainWindow.xaml`.
- **Single-project repo:** no test project or external backend; all state is stored locally in `%AppData%\AuraTimer\settings.json`.
- **Current version:** defined in `src/AuraTimer/AuraTimer.csproj` (`<Version>`).

## Repository Map

| Path | Responsibility |
| --- | --- |
| `src/AuraTimer/AuraTimer.csproj` | SDK-style WPF project targeting .NET 11, app metadata, assets, NuGet dependency (`CommunityToolkit.WinUI.Notifications`). |
| `src/AuraTimer/App.xaml` / `App.xaml.cs` | Application resource dictionary (default White theme brushes and shared button/toggle styles). |
| `src/AuraTimer/AppSettings.cs` | Serialization models (`AppSettings`, `SavedTimer`). |
| `src/AuraTimer/SettingsService.cs` | Atomic JSON persistence (`%AppData%\AuraTimer\settings.json`), file-size cap, and input sanitization/clamping limits. |
| `src/AuraTimer/MainWindow.xaml` | Main window layout: header, theme/accent/pin/widget controls, presets, custom timer inputs, quick-start panel, timer list. |
| `src/AuraTimer/MainWindow.xaml.cs` | Runtime theming, widget mode, shared drift-free timer loop, debounced window-resize saving, cached chime playback, toast + in-app alert dialogs, `TimerEntry` model. |
| `src/AuraTimer/Assets/` | `app.ico`, `icon-256.png`, `icon.svg`, `chime.wav` (copied to output directory). |
| `.github/workflows/build.yml` | CI build/vulnerability check + dual `win-x64` publish artifacts + tag-triggered `release` job. |
| `.editorconfig` | Repository formatting rules. |
| `SECURITY.md` | Security posture and vulnerability reporting notes. |

## Build, Publish & Audit Commands

```powershell
# Restore dependencies
dotnet restore src/AuraTimer/AuraTimer.csproj

# Build (Release)
dotnet build src/AuraTimer/AuraTimer.csproj -c Release

# Check for vulnerable or outdated packages
dotnet list src/AuraTimer/AuraTimer.csproj package --vulnerable --include-transitive
dotnet list src/AuraTimer/AuraTimer.csproj package --outdated

# Publish framework-dependent (win-x64)
dotnet publish src/AuraTimer/AuraTimer.csproj -c Release -r win-x64 --self-contained false -o artifacts/AuraTimer-win-x64-framework-dependent

# Publish self-contained (win-x64)
dotnet publish src/AuraTimer/AuraTimer.csproj -c Release -r win-x64 --self-contained true -o artifacts/AuraTimer-win-x64-self-contained
```

> **Environment note:** On Windows machines where `dotnet` on `PATH` resolves to a runtime-only install (`C:\Program Files\dotnet\dotnet.exe`), a user-level .NET 11 SDK may live at `%USERPROFILE%\.dotnet\dotnet.exe`. Check `& "$env:USERPROFILE\.dotnet\dotnet.exe" --list-sdks` if `dotnet build` reports no SDK found.

## Conventions & Invariants

1. **Zero compiler warnings:** Always verify `dotnet build src/AuraTimer/AuraTimer.csproj -c Release` succeeds with `0 Warning(s)` and `0 Error(s)`.
2. **Timer accuracy & CPU usage:** Use the single shared `_clockTimer` (`DispatcherTimer`) in `MainWindow.xaml.cs` and wall-clock UTC end times (`DateTimeOffset.UtcNow`) inside `TimerEntry`. Do **not** add per-timer `DispatcherTimer` instances. The timer must stop when no timers are active.
3. **Settings safety:** All persisted state flows through `SettingsService.Sanitize` and atomic temp-file replacement (`File.Move(..., overwrite: true)`). Preserve bounds checks (`MaxSettingsFileBytes`, `MaxTimers`, `MaxQuickStarts`, `MaxLabelLength`, `MaxQuickMinutes`, `MaxTimerSeconds`, `double.IsFinite` checks).
4. **Disk I/O throttling:** Debounce high-frequency UI events (like `SizeChanged`) with `_saveDebounceTimer` and flush immediately in `Closing`.
5. **Theming:** Switch themes/accents by updating unfrozen `SolidColorBrush` instances in `Application.Current.Resources` so `DynamicResource` bindings update in place. Keep accent names in sync with `SettingsService.ValidAccents`.
6. **Resource disposal:** Reuse and dispose `_chimePlayer` (`SoundPlayer`) in `Closing`.
7. **Dependencies:** `CommunityToolkit.WinUI.Notifications` `7.1.2` is the final release of that package (deprecated upstream in favor of `Microsoft.WindowsAppSDK`). It is intentionally retained to avoid bundling the full Windows App SDK runtime for an optional toast notification; in-app alerts and the chime always work regardless of toast support.
8. **CI permissions:** Keep top-level workflow `permissions: contents: read` and scope `contents: write` strictly to the tag-triggered `release` job.

## Releases

Push a version tag matching `v*` (e.g., `v1.1.0`) after updating `<Version>` in `src/AuraTimer/AuraTimer.csproj`. The GitHub Actions workflow builds both `win-x64` variants, zips them, and creates the GitHub Release with generated notes.

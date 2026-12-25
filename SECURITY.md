# Security Policy

## Security Posture

Aura Timer is a local-only Windows desktop application:

- **No network calls or telemetry** are performed by the application.
- **Settings persistence** is stored locally in `%AppData%\AuraTimer\settings.json` using reparse-point/symlink rejection, bounded single-stream reads (1 MB limit, JSON `MaxDepth = 8`), atomic temp-file replacement (`FileMode.CreateNew` + `WriteThrough`), and strict value sanitization/clamping (finite numeric checks, dimension bounds, control/bidi character stripping, label length caps, and timer/quick-start limits).
- **UI & asset safeguards** cap concurrent in-app alert dialogs (`MaxOpenAlerts = 5`) and reject reparse-point or oversized chime audio files (`MaxChimeFileBytes = 5 MB`).
- **CI/CD** uses least-privilege GitHub Actions permissions (`contents: read` at workflow level; `contents: write` scoped strictly to the tag-triggered `release` job), `persist-credentials: false` on checkout, MSBuild `NuGetAuditMode=all` (`low` severity), `dotnet list package --vulnerable --include-transitive`, and publishes `SHA256SUMS.txt` alongside release zips.

## Reporting a Vulnerability

If you discover a security issue, please report it privately to the repository owner via GitHub Security Advisories or direct contact rather than opening a public issue with exploit details.

## Supported Versions

Only the latest release targeting **.NET 11** receives updates and security fixes.

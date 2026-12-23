# Security Policy

## Security Posture

Aura Timer is a local-only Windows desktop application:

- **No network calls or telemetry** are performed by the application.
- **Settings persistence** is stored locally in `%AppData%\AuraTimer\settings.json` using atomic temp-file replacement, a 1 MB read limit, and strict value sanitization/clamping (finite numeric checks, dimension bounds, label length caps, and timer/quick-start limits).
- **CI/CD** uses least-privilege GitHub Actions permissions (`contents: read` at workflow level; `contents: write` scoped strictly to the tag-triggered `release` job) and runs `dotnet list package --vulnerable --include-transitive` on every build.

## Reporting a Vulnerability

If you discover a security issue, please report it privately to the repository owner via GitHub Security Advisories or direct contact rather than opening a public issue with exploit details.

## Supported Versions

Only the latest release targeting **.NET 11** receives updates and security fixes.

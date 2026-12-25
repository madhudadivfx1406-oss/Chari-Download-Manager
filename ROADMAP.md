# Roadmap

Chari is an early-stage Windows project. Items below are goals, not promises or claims that a feature has shipped.

## 1. Reliable core downloads
- Verify clean-machine install on supported x64 Windows releases.
- Reproduce HTTP range, pause/quit/relaunch/resume, redirects, changing links, and single-connection fallback.
- Document browser handoff setup and recovery; make failure reasons actionable.
- Test legal public magnet links and local torrent fixtures.
- Publish representative benchmark methods, file hashes, and actual results. No blanket speed multiplier claims.

## 2. Friendly first contributions
- **Beginner:** Add a troubleshooting table for native messaging/extension version mismatches.
- **Beginner:** Write a clear desktop-only Windows 11 installation and SHA-256 verification walkthrough; report any broken steps.
- **Intermediate:** Add a regression test that validates interrupted local HTTP transfer resume and SHA-256 equality after relaunch.
- **Intermediate:** Improve a user-facing error state for duplicate destination or expired URLs, without exposing credentials.

## 3. Distribution and trust
- Keep source, third-party notices, privacy policy, release notes and reproducible hashes together.
- Improve installer/extension setup and collect independent clean-machine validation.
- Seek official code signing once the project has established genuine external adoption. Current unsigned releases must remain clearly disclosed.

Use [Issues](https://github.com/madhudadivfx1406-oss/Chari-Download-Manager/issues) to propose a change or report a reproducible problem. A first independent test report is a valuable contribution.

# Chari Download Manager

**An open-source Windows x64 download manager for direct files, BitTorrent magnet links and supported media.** Chari aims to make interrupted transfers recoverable, browser handoff predictable and installation transparent.

[Releases](https://github.com/madhudadivfx1406-oss/Chari-Download-Manager/releases) · [Report a bug](https://github.com/madhudadivfx1406-oss/Chari-Download-Manager/issues/new/choose) · [Contribute](CONTRIBUTING.md) · [Roadmap](ROADMAP.md) · [Privacy](PRIVACY.md)

> Early-stage project. The current installer is unsigned. Download only from GitHub Releases, verify its published SHA-256, and review the security prompt before running it. The project welcomes reproducible feedback from independent testers.

### Why try Chari?
- One desktop queue for resumable HTTP/HTTPS downloads and BitTorrent.
- Edge/Chrome integration with an unpacked extension; the desktop app also works for direct links without browser integration.
- Source code, build instructions and repeatable transfer tests are available below. Real-world speed depends on the network, server range support, storage and peers. We do not claim a universal speed advantage.

**[Download Chari 2.2.2 for Windows x64](https://github.com/madhudadivfx1406-oss/Chari-Download-Manager/releases/download/v2.2.2/Chari-Setup-2.2.2-Ext1.7.3.exe)** · [Release notes and checksums](https://github.com/madhudadivfx1406-oss/Chari-Download-Manager/releases/tag/v2.2.2)

## Install

1. Download the setup EXE from the release above. The installer is unsigned. Compare its SHA-256 hash with the release checksum before running it.
2. Run setup. Select the media tools if you want video and audio downloads. Setup downloads those tools separately and needs internet access for that step.
3. To connect your browser, open `edge://extensions` or `chrome://extensions`, enable **Developer mode**, choose **Load unpacked** and select the installed folder below.

   ```text
   %LOCALAPPDATA%\Programs\Chari Download Manager\extension
   ```

4. Check that the extension shows **1.7.3**. Disable any older copy loaded from Downloads. Reload open video pages. When updating an extension already loaded from the installed folder, use its **Reload** button.

## Desktop-only quick start

Open Chari, choose Add URL, paste a downloadable HTTP/HTTPS link you have permission to retrieve, select a destination, and start. Pause and resume from the queue. To test with a large file, use a public authorized source or your own file; do not share private links or cookies in bug reports. Browser integration is optional.

Confirm the file completed and compare its SHA-256 against the publisher’s checksum when available:

```powershell
Get-FileHash -Algorithm SHA256 -LiteralPath 'C:\Path\To\DownloadedFile'
```

## Use Chari

- **Direct downloads** support multiple connections, queue persistence and resume when the server supports ranges. Chari falls back to a single stream where needed.
- **Torrents** can start from a magnet link or a local `.torrent` file. The browser's magnet grabber works independently of ordinary file capture. BitTorrent transfers share your IP address with peers.
- **Video and audio** downloads start from the in-player **Download** button. Pick an available format and quality to save a standalone file. Format availability depends on the source and media tools.

Only download content you have permission to save. Private, live and DRM-protected videos are unsupported.

## Build from source

Use 64-bit Windows with Windows PowerShell and the .NET Framework 4.x C# compiler. Run these commands from the repository root.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\build.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File installer\make.ps1
```

The first build fetches the official aria2 Windows archive and verifies the ZIP and executable hashes. For offline builds, put `aria2-1.37.0-win-64bit-build1.zip` in `.deps` and pass `-Offline` to the build script. The outputs are `build\ChariDownloadManager.exe` and `installer\Chari-Setup-2.2.2-Ext1.7.3.exe`.

## Test

Install Node.js for the browser and media checks. Run these after building. The transfer tests use local HTTP servers and BitTorrent peers.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\test.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\test-media.ps1
powershell -STA -NoProfile -ExecutionPolicy Bypass -File installer\verify.ps1
node tests/browser-warning-test.js
node tests/media-utils-test.js
node tests/youtube-player-test.js
```

### Verified controlled reliability test

The [local transfer and resume test report](docs/TRANSFER_TEST.md) documents byte-identical 32 MiB fixture transfers, including a persisted range split and migration of an existing partial queue. This is engine regression evidence, not a public internet speed benchmark or independent installation test.

## Licensing

The original Chari code is licensed under the [MIT License](LICENSE). The installer includes unmodified aria2 1.37.0 as a separate executable under GPL-2.0-or-later. Its [upstream source archive](https://github.com/aria2/aria2/releases/download/release-1.37.0/aria2-1.37.0.tar.xz) is also provided with the release. See [third-party notices](THIRD_PARTY.txt) and [license files](notices/) for details. Optional media tools retain their respective licenses.


## Privacy Policy

Read the [Chari Download Manager Privacy Policy](PRIVACY.md).

## Help build Chari

If you've successfully installed Chari, please share a short, sanitized report of your Windows version, browser integration status and what worked or failed. Try a first-contributor task in the [roadmap](ROADMAP.md), read [CONTRIBUTING.md](CONTRIBUTING.md), and use the issue templates. If the project is useful to you, a genuine GitHub star helps others discover it.

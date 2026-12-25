# Contributing to Chari Download Manager

Thanks for helping make a free, open-source Windows download manager more reliable. Test reports, documentation, translations and code all count.

## Start here
- Search existing [issues](https://github.com/madhudadivfx1406-oss/Chari-Download-Manager/issues) before opening one.
- Look for `good first issue` or `help wanted`. Comment on an issue with your proposed approach before investing significant time.
- Try [the Windows x64 release](https://github.com/madhudadivfx1406-oss/Chari-Download-Manager/releases/latest) on a test machine or build from source. The current release's installer is unsigned; verify the release SHA-256. Do not bypass security warnings or upload a suspicious binary.
- No paid dependencies or user account are needed for basic desktop transfers.

## Build and verify
On 64-bit Windows, use Windows PowerShell and the .NET Framework 4.x C# compiler; install Node.js for extension and media tests. Fork the repo, clone your fork, and create a focused branch.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\build.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\test.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\test-media.ps1
node tests/browser-warning-test.js
node tests/media-utils-test.js
node tests/youtube-player-test.js
```

For installer changes run `installer\make.ps1` then `installer\verify.ps1` as described in the README. For transfer benchmarks, `scripts\test.ps1 -Benchmark` adds the longer HTTP test. Tests use local fixtures and peers; do not use a private or copyrighted file as a public test fixture.

## Submit a useful pull request
1. Explain the problem, implementation, and any limitations.
2. Add or update regression tests; include actual results and your Windows/browser versions.
3. Keep unrelated refactors and binary artifacts out of the change.
4. Respect upstream licenses, including aria2 and optional media tooling. Do not add mechanisms to defeat DRM, authentication, or browser safety checks.
5. Review the [privacy policy](PRIVACY.md). Never include cookies, account tokens, signed download URLs, private filenames or personal logs.

Contributions to original Chari code are under the repository's MIT license. Maintain third-party notices where relevant. Be kind, factual and constructive. Disagreement is welcome; harassment is not.

## Security issues
Do not post credentials, exploit instructions, private download links or personal data in public issues. Use the repository's private security reporting if available; otherwise open a sanitized issue asking the maintainer for a private reporting channel.

# Chari File Handoff — Microsoft Edge Store companion 2.3.0

Separate Windows x64 direct-file companion for the Edge Add-ons extension 1.8.2. This is the pre-certification edition, not the general-purpose Chari Download Manager. The regular download manager and its browser extension are unchanged.

## Installation
Download [Chari-File-Handoff-2.3.0-Setup.exe](./Chari-File-Handoff-2.3.0-Setup.exe), check the SHA-256 below, and run it. It asks for local installation permission, then installs per-user and registers only the dedicated Edge native host for the assigned catalog CRX ID. It uses a separate installation folder and queue. The extension will be available through Edge Add-ons after Microsoft completes certification; it is not published there yet. The standalone EXE is unsigned; code signing and Edge certification are separate. Do not bypass Windows security warnings.

## Verified
Engine regression tests passed. The version 1.8.2 extension was tested in isolated real Edge using the actual Microsoft catalog public key and exact companion executable: default off, explicit opt-in, successful 16 MiB generated fixture transfer and canceled browser duplicate; removing the temporary host allowed the browser fallback download to finish. Both downloads matched SHA-256. Native protocol tests rejected wrong origins, unsupported commands and restricted links. The signed Store installation and standalone setup wizard have not yet been tested end-to-end. External protected or tokenized links and streaming extraction are not supported by this edition.

## Downloads
- [Windows companion](./Chari-File-Handoff-2.3.0-Setup.exe) — SHA-256 `2E3D4D7CDD37E15F2DB760C1AA84E57D7CF5F766134D0C0C4BEEA562101A0068`
- [MIT source and build script](./Chari-File-Handoff-2.3.0-source.zip) — SHA-256 `561A75B35552D2270BB5930F8DD4B8673F412C4DBC6422AE3B7571E40392A481`
- [Privacy policy](https://github.com/madhudadivfx1406-oss/Chari-Download-Manager/blob/main/docs/privacy-edge-store-1.8.2.md)
- [Support](https://github.com/madhudadivfx1406-oss/Chari-Download-Manager/issues)

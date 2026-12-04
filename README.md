<p align="center"><img src="docs/images/icon.png" width="112" alt="Led Slicer icon"></p>
<h1 align="center">Led Slicer</h1>
<p align="center">LED content mapping studio · Windows x64 · RU / ENG</p>
<p align="center"><a href="https://github.com/knvnano/led-slicer/releases/latest">Download / Скачать</a> · <a href="README.ru.md">Русский</a> · <a href="docs/USER_GUIDE.md">User guide</a></p>

[![Build](https://github.com/knvnano/led-slicer/actions/workflows/desktop.yml/badge.svg)](https://github.com/knvnano/led-slicer/actions/workflows/desktop.yml)
[![License: GPL-3.0](https://img.shields.io/badge/license-GPL--3.0--or--later-blue)](LICENSE)

Slice a long video or photo into arbitrary regions, rearrange them on an output canvas and export the assembled frame. Designed for LED processors that require long strips packed into a standard video frame.

![English interface](docs/images/editor-en.png)

## Install

Download **LedSlicer-0.2.0-win-x64-Setup.exe** from [Releases](https://github.com/knvnano/led-slicer/releases/latest). Choose English or Russian in the installer. Installation is per user; administrator rights, Visual Studio and a separate .NET installation are not required. The installer includes FFmpeg, ffprobe and libmpv, creates a Start menu entry and supports uninstall. The optional portable ZIP must be extracted in full; keep `tools` and the adjacent DLLs beside the EXE.

Windows 10/11 x64. The installer is not code-signed. Hardware decoding depends on the codec, resolution, driver and GPU. Windows playback is implemented; Linux/macOS playback adapters are not included in this release.

## Features

- Batch video export (0.3.0 source/local build): one layout, a reorderable queue, sequential rendering, stop/resume, retry and per-file progress.
- Per-part horizontal/vertical mirroring (0.2.1+), shared by preview, output and direction markers.
- Shared source/output preview from one persistent libmpv decoder; hardware decoding when supported.
- Lightweight preview scaled on the GPU, up to 1920×1080; no full proxy-video render. Full source resolution is used for export.
- Fast seeking, exact frame on release, loop playback and Space play/pause.
- Mouse crop/placement/resize, snapping and shared-edge adjustment; card drag-and-drop ordering.
- Per-part 0° / 90° / 180° / 270° rotation, lock, duplicate and delete.
- Direction markers burned into every part when enabled; default arrows point up and follow rotation.
- PNG/JPEG, H.264 MP4 and lossless FFV1 MKV; CPU/GPU load charts during conversion.
- Live RU/ENG switch, editable numerical fields, undo/redo and JSON projects.
- Open export folder automatically after successful conversion (enabled by default).

## Quick start

1. Open a photo/video. Use Equal parts, the 5616×468 preset or the pencil tool to draw regions.
2. Set source crops on the upper canvas and destinations on the lower canvas. Use the angle button in a layer card to rotate.
3. Use Play or Space to preview both canvases. Use ↻ to repeat. Toggle Direction marker beside Fit views when orientation arrows are needed.
4. Open Export, choose a profile and destination. The source and existing destination files are never overwritten.

For a series, choose **Batch processing** in Export, add videos with the same frame dimensions as the layout source, choose an output folder and start the queue. Each video keeps its own duration, source timing and selected audio policy. See the [batch workflow](docs/USER_GUIDE.md#batch-export--пакетный-экспорт-030). The latest public release remains 0.2.0; newer features are currently available in source/local builds.

Arrow markers change the exported pixels intentionally. With markers off, PNG/FFV1 at 1:1 preserve the supported 8-bit RGB content. HDR and deeper exact-color workflows require explicit preprocessing. H.264 requires even output dimensions. Preview is silent; exported audio is selectable. Maximum 128 parts, 32768 pixels per side, 100 MP per source/canvas; actual decoder/encoder limits may be lower.

## Documentation and development

- [User guide — English / Русский](docs/USER_GUIDE.md)
- [Build, tests and installer](docs/BUILDING.md)
- [Architecture and localization](docs/ARCHITECTURE.md)
- [Changelog](CHANGELOG.md) · [Contributing](CONTRIBUTING.md) · [Security](SECURITY.md)
- [Third-party notices](THIRD_PARTY_NOTICES.md) · [Native source references](docs/SOURCES.md)

```powershell
./scripts/Get-Mpv.ps1
dotnet restore LedSlicer.sln
dotnet build LedSlicer.sln
dotnet run --project src/LedSlicer.Desktop
```

.NET SDK 10 is required for development. FFmpeg 9.1 is supplied in the published Windows package. For source builds install FFmpeg/ffprobe or set their paths in Settings. Tests use `LEDSLICER_FFMPEG` and `LEDSLICER_FFPROBE` when specified. No API key, account or telemetry service is required by the app.

## Developer

**Nikolay Kozyr / Николай Козыр** · [Telegram @digitalbudda](https://t.me/digitalbudda)

[www.ledbell.ru](https://www.ledbell.ru) · [www.ledbell.com](https://www.ledbell.com) · [ледбелл.рф](https://ледбелл.рф)

Led Slicer source is available under **GPL-3.0-or-later**. Native and managed third-party components retain their own licenses. See [LICENSE](LICENSE) and [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

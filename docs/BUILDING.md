# Building and release / Сборка и релиз

## Requirements / Требования

Windows x64, .NET SDK 10 (global.json), Git, PowerShell, FFmpeg/ffprobe with PNG/JPEG/libx264/FFV1 and -/filter_complex support (bundled build: 9.1). Inno Setup 6.7.3 is used for the installer. Runtime components are not committed to Git.

Windows x64, .NET SDK 10, Git, PowerShell, FFmpeg/ffprobe с нужными кодеками и -/filter_complex. Инсталлятор собирается Inno Setup 6.7.3. Бинарные движки не хранятся в Git.

```powershell
./scripts/Get-Mpv.ps1
dotnet restore LedSlicer.sln
dotnet build LedSlicer.sln -c Release
$env:LEDSLICER_FFMPEG = 'C:/ffmpeg/bin/ffmpeg.exe'
$env:LEDSLICER_FFPROBE = 'C:/ffmpeg/bin/ffprobe.exe'
dotnet test tests/LedSlicer.Tests -c Release --no-build
dotnet run --project tests/LedSlicer.UiSmoke -c Release --no-build -- artifacts/ui
./scripts/Publish.ps1 -Runtime win-x64 -FfmpegDirectory C:/ffmpeg
./scripts/Build-Installer.ps1 -PublishDirectory artifacts/packages/<generated-folder> -Compiler 'C:/Program Files (x86)/Inno Setup 6/ISCC.exe'
```

Get-Mpv downloads the pinned Windows x64 library and verifies SHA-256. Publish creates a self-contained folder and portable ZIP with engines/notices. Build-Installer verifies the required files and produces an English/Russian, per-user installer under artifacts/releases. Executables are unsigned unless a maintainer separately signs them. Update the version in Directory.Build.props, Publish.ps1, installer/LedSlicer.iss and the version label together.

Get-Mpv проверяет SHA-256 закреплённой библиотеки. Publish создаёт самостоятельную папку и ZIP с движками и уведомлениями. Build-Installer проверяет комплектность и собирает двуязычный инсталлятор в artifacts/releases. Подпись сертификатом не включена. При смене версии обновляйте Directory.Build.props, Publish.ps1, installer/LedSlicer.iss и подпись версии в окне.

The test runner has a 45-second UI watchdog. It verifies live localization, source/output synchronization, seeking/looping, keyboard shortcuts, card selection/reorder, export markers and load charts. Hardware acceleration is detected rather than assumed; software fallback is valid on machines without a supported GPU.

The hosted Windows CI skips native WGL playback with LEDSLICER_SKIP_NATIVE_PLAYBACK=1 because a GPU context is not guaranteed. Native playback is tested locally during release verification; the CI still covers UI/locales and export.

Интерфейсные тесты имеют watchdog 45 секунд и проверяют язык, два холста, перемотку, цикл, клавиатуру, карточки, маркеры и графики. Аппаратное ускорение определяется фактически; программный fallback допустим.

На hosted Windows CI нативное WGL-воспроизведение явно пропускается через LEDSLICER_SKIP_NATIVE_PLAYBACK=1. Локальная проверка релиза выполняется без этого флага; CI продолжает проверять интерфейс, локали и экспорт.

Batch coverage includes sequential execution, snapshot/order freezing, preflight and source replacement, conflicting names, stop/resume, cancel and retry. A real FFV1 integration test compares both transformed outputs pixel by pixel. The UI runner exercises mouse ordering/insertion indication, live language changes during a run, locked queue edits, one output-folder request and all queue controls.

Пакетные проверки охватывают последовательность, неизменность схемы/порядка, валидацию и замену файла во время ожидания, конфликты имён, остановку/продолжение, отмену и повтор. Интеграционный тест кодирует два FFV1-ролика и сравнивает каждый пиксель результата. UI runner проверяет перестановку мышью, линию вставки, язык во время обработки, блокировку очереди и однократное открытие папки.

Release helpers use Git Credential Manager and never save tokens in the repository. Publish a Git tag only after tests and installer checks, upload installer/portable ZIP/SHA256SUMS and the applicable source archives. See docs/SOURCES.md and THIRD_PARTY_NOTICES.md for native provenance.

Для GitHub используется Git Credential Manager; токены не записываются в репозиторий. Перед тегом проверьте тесты и установщик, приложите installer/ZIP/контрольные суммы и исходники компонентов.

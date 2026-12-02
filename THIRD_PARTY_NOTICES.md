# Third-party notices / Сторонние компоненты

Led Slicer 0.2.0 is GPL-3.0-or-later; see LICENSE. Components below retain their own copyright and license terms. The application does not claim ownership of them. Full license files collected from packages and vendors are shipped in licenses/; the .NET runtime may include its own THIRD-PARTY-NOTICES.TXT.

Led Slicer 0.2.0 распространяется под GPL-3.0-or-later. Сторонние компоненты сохраняют собственные права и условия. Тексты лицензий поставляются в licenses/, runtime .NET содержит собственные уведомления.

| Component | Version | License / source |
|---|---|---|
| .NET runtime | 10 | MIT and runtime notices; https://github.com/dotnet/runtime |
| Avalonia, Desktop, Fluent | 12.1.4 | MIT; https://github.com/AvaloniaUI/Avalonia |
| CommunityToolkit.Mvvm | 8.4.2 | MIT; https://github.com/CommunityToolkit/dotnet |
| Microsoft.Extensions.DependencyInjection | 10.0.8 | MIT; https://github.com/dotnet/runtime |
| log4net | 3.6.0 | Apache-2.0; https://logging.apache.org/log4net/ |
| SkiaSharp / HarfBuzzSharp / ANGLE | see licenses/dependencies.json | package license texts in licenses/managed/ |
| FFmpeg / ffprobe | 9.1 essentials (Gyan) | GPLv3; licenses/FFmpeg-GPLv3.txt and FFmpeg-build.txt |
| libmpv | bcde6b93cc, shinchiro 20261111 | GPL-compatible upstream build; licenses/mpv-Copyright.txt and mpv-GPL.txt |

Native tool provenance and source references: docs/SOURCES.md. libmpv is loaded dynamically; FFmpeg/ffprobe are separate processes. The installer and portable package include these unmodified native Windows x64 binaries. Their source versions/build configuration are identified in the source-reference archive accompanying the release. FFmpeg licensing information: https://ffmpeg.org/legal.html . mpv licensing: https://github.com/mpv-player/mpv/blob/master/Copyright .

Источники нативных сборок и ссылки: docs/SOURCES.md. libmpv подключается динамически, FFmpeg/ffprobe запускаются отдельно. В установщик и ZIP входят неизменённые Windows x64 бинарники. Версии исходников и рецепты приведены в архиве исходных ссылок рядом с релизом.

The generated Led Slicer icon and application source are included under the application's license. Test dependencies (xUnit, Microsoft.NET.Test.Sdk and Avalonia.Headless) are not shipped with the application. Inno Setup 6.7.3 is used to compile the installer; its compiler is not included in the repository or application payload.

Иконка и код приложения включены под лицензией приложения. xUnit, Microsoft.NET.Test.Sdk и Avalonia.Headless используются только для проверок. Компилятор Inno Setup 6.7.3 не входит в исходный репозиторий или полезную нагрузку приложения.

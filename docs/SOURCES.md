# Native sources / Исходники нативных компонентов

This release is built from Led Slicer source at the matching Git tag. Its native tools are unmodified upstream Windows builds. Source references are provided beside the binary downloads; component copyrights and license texts are included under `licenses/`.

Релиз собирается из исходников Led Slicer соответствующего тега. Нативные движки — неизменённые сторонние Windows-сборки. Ссылки на исходники приведены рядом с бинарными файлами; тексты лицензий включены в `licenses/`.

| Component | Binary provenance | Source / build references |
|---|---|---|
| FFmpeg/ffprobe 9.1 essentials | [Gyan builds](https://www.gyan.dev/ffmpeg/builds/) | [FFmpeg 74e4393595](https://github.com/FFmpeg/FFmpeg/commit/74e4393595); complete supplied dependency revision list and configuration: [FFmpeg-build.txt](../licenses/FFmpeg-build.txt) |
| libmpv | [shinchiro 20261111](https://github.com/shinchiro/mpv-winbuild-cmake/releases/tag/20261111), mpv-dev-x86_64-20261111-git-bcde6b93cc.7z | [mpv bcde6b93cc](https://github.com/mpv-player/mpv/commit/bcde6b93cc); [build recipes 7e36e1ea](https://github.com/shinchiro/mpv-winbuild-cmake/tree/7e36e1eab5094a642c5a3c1771551f06b5ec3224) |
| Inno Setup compiler | [6.7.3](https://github.com/jrsoftware/issrc/releases/tag/is-6_7_3) | [Compiler source](https://github.com/jrsoftware/issrc/tree/is-6_7_3), used only to build the installer |

`scripts/Collect-NativeSources.ps1` retrieves the pinned FFmpeg/mpv core source archives and the libmpv build recipes, and records their SHA-256 hashes. The build recipes identify upstream sources and configuration for their native dependencies. The release's native-source reference archive contains these core sources/recipes; it is not a claim that every transitive dependency tarball is present. For upstream build questions use the provider links and their complete build documentation.

`scripts/Collect-NativeSources.ps1` загружает закреплённые исходники FFmpeg/mpv, рецепты сборки libmpv и записывает SHA-256. Рецепты содержат источники и конфигурацию нативных зависимостей. Архив ссылочных исходников релиза содержит эти основные исходники/рецепты и не заявляется как полный набор всех транзитивных tarball-зависимостей. Полная документация сборщиков доступна по ссылкам поставщиков.

The application's own complete source is available through the repository/tag and GitHub's generated source archives. Managed dependency versions are pinned in project files and listed in the generated dependency manifest shipped with the release. All contributors retain their respective copyrights.

Полный собственный исходный код приложения доступен в репозитории/теге и автоматически создаваемом GitHub архиве. Версии управляемых зависимостей закреплены в проектах и перечислены в манифесте релиза. Авторские права на сторонние компоненты сохраняются за их разработчиками.

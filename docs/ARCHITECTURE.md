# Architecture / Архитектура

| Module | Responsibility / Назначение |
|---|---|
| Domain | Immutable project/slice geometry, validation, direction markers, localization catalogs / данные, правила и общий язык |
| Application | Service contracts, project history / контракты и история проекта |
| Infrastructure | Settings/JSON, log4net, system load / хранение, журнал и измерения |
| Infrastructure.FFmpeg | Probe, image preview, composition/export / анализ и рендер |
| Infrastructure.Mpv | Persistent decoder and dedicated OpenGL render thread / декодер и GPU-предпросмотр |
| Desktop | Avalonia controls, MVVM, native storage/launcher / интерфейс |

## Localization / Локализация

Catalogs: src/LedSlicer.Domain/Localization/ru.json and en.json. Add the same key and formatting placeholders to both. C# uses Localizer.T/F; XAML uses {i18n:Loc Key}. Localizer publishes Item/Item[] changes. The view model re-evaluates computed labels and translates current status text without rewriting user data. Language is persisted in AppSettings.Language.

Каталоги должны содержать одинаковые ключи и форматные поля. C# использует Localizer.T/F, XAML — {i18n:Loc Key}. Индексатор уведомляет открытые контролы; VM обновляет подписи и текущие статусы, сохраняя пользовательские данные. Язык хранится в AppSettings.Language.

## Playback / Воспроизведение

One libmpv session decodes once; a dedicated render thread scales to an offscreen WGL framebuffer. The reduced BGRA frame is shared by both canvases. A bounded delivery prevents a UI backlog. Copy-back hardware decoding and GPU readback are used; this is not zero-copy. Native render calls are separated from blocking client calls to avoid deadlocks. Linux/macOS need a surface adapter before playback can be enabled.

Одна сессия декодирует ролик, отдельный поток масштабирует кадр в WGL. Оба холста получают один уменьшенный BGRA-кадр. Очередь ограничена; zero-copy не заявляется. Управление libmpv отделено от render API. Для Linux/macOS требуется адаптер поверхности.

## Export / Экспорт

Snapshot → validate → crop → rotate → optional scale → optional marker → ordered overlay over black → encode to temporary output → atomic move. UTF-8 filter files avoid Windows command-line limits. Coordinates always refer to full source/output pixels. Cancellation cleans temporary outputs/filter files. No telemetry or remote media processing is used.

Снимок проекта → проверка → вырезание → поворот → масштаб → маркер → слои на чёрном → временный результат → атомарное перемещение. Схема фильтров передаётся файлом; координаты относятся к полным пикселям. Отмена очищает временные данные. Облачной обработки и телеметрии нет.

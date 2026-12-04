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

## Batch queue / Пакетная очередь

Application defines IBatchExportService, BatchRequest/Progress/ItemResult and BatchControl. Infrastructure.BatchExportService freezes the layout/order, preflights all sources and rechecks each before its turn, then awaits the existing IExportService sequentially. Only same-size videos and H.264/FFV1 profiles are accepted. It allocates nonconflicting output names and returns individual results; one encoding failure does not abort later jobs. Cancellation and stop-after-current are distinct. Existing atomic export owns partial-file cleanup.

Desktop owns the observable, session-only queue and dispatches progress to Avalonia with a run-generation guard. A single cancellation token and load monitor cover the run; output-folder opening happens once. Run snapshots do not change when the editor changes. Completed rows are not rerendered by resume/retry. Queue operations and export-profile controls are disabled during rendering; localization preserves mode/profile selections. No parallel encoders or persisted queue are introduced.

Application задаёт контракт очереди, статусы и потокобезопасный BatchControl. Сервис в Infrastructure фиксирует схему/порядок, проверяет все исходники, повторно проверяет каждый перед обработкой и последовательно вызывает существующий IExportService. Поддерживаются видео одного размера и H.264/FFV1. Имена защищены от конфликтов, ошибки отдельных файлов не прерывают серию. Удаление временного результата остаётся ответственностью атомарного экспорта.

Очередь в Desktop хранится только в сеансе. Обновления идут через UI dispatcher с номером запуска против устаревших событий. Один токен отмены и монитор загрузки обслуживают всю серию, папка открывается один раз. Изменения редактора не меняют текущий снимок, завершённые задания пропускаются при продолжении/повторе. Отмена всей очереди отличается от остановки после текущего. Параллельные кодировщики и сохранение очереди между запусками не предусмотрены.

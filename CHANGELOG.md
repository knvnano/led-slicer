# Changelog / Изменения

## 0.3.1

- Opening or dropping new media in an existing project replaces the source while preserving the output canvas, parts, transformations, selection, name and export settings.
- Source replacement supports undo/redo with preview and timeline synchronization. Relinking no longer clears project history.
- Smaller sources keep exact crop coordinates and show a localized warning for out-of-bounds crops. Opening another project retains the unsaved-changes confirmation.
- Открытие нового медиа или перетаскивание файла заменяет исходник с сохранением холста, частей, преобразований, выделения, имени и параметров экспорта.
- Отмена/повтор замены синхронизируют предпросмотр и шкалу времени; поиск исходника больше не очищает историю.
- Для меньших исходников координаты сохраняются, выход за границы сопровождается предупреждением RU/EN. Подтверждение несохранённых изменений сохранено для открытия другого проекта.

## 0.3.0 — 2026-12-04

- Sequential video queue using one frozen slicing/rotation/mirroring/marker layout and common export settings.
- Multi-file import/drop, mouse ordering with an insertion line, per-file status/errors/progress, output-folder selection and automatic safe names.
- Stop after current, resume waiting/canceled jobs, cancel immediately or retry failed/incompatible jobs; completed outputs are retained.
- Preflight requires matching frame dimensions and video inputs; sources are checked again before each encode. Existing files are never overwritten.
- RU/ENG live switching, total progress and one CPU/GPU monitor for the series; output folder opens once.
- Последовательная очередь видео с общей зафиксированной схемой нарезки, поворотов, отражений и маркеров.
- Добавление нескольких файлов и drag-and-drop, перестановка мышью, статусы/ошибки/прогресс, общая папка и безопасные имена.
- Остановка после текущего, продолжение ожидающих/отменённых, немедленная отмена и повтор ошибок без пересчёта завершённых.
- Проверка одинаковых размеров кадра до серии и перед каждым заданием, сохранение существующих файлов.
- Мгновенное RU/ENG, общий прогресс и CPU/GPU-графики; папка открывается один раз.

## 0.2.1 — local build / локальная сборка — 2026-12-04

- Mirror icon beside each part's angle: horizontal → vertical → normal, with active-state highlighting.
- Reflections use output-canvas axes after rotation, work in preview/photo/video export, and are saved with projects and undo/redo.
- Direction markers follow mirroring; tooltips switch live between Russian and English.
- Кнопка-пиктограмма рядом с углом: отражение по ширине → по высоте → обычный вид, с подсветкой активного режима.
- Отражение по осям выходной части после поворота, одинаковое в предпросмотре и экспорте фото/видео; хранится в проекте и истории.
- Стрелки-маркеры также отражаются; подсказки доступны на русском и английском.

## 0.2.0 — 2026-12-02

### English

- First public Windows x64 installer and portable release; self-contained .NET, FFmpeg/ffprobe and libmpv.
- Generated application icon; instant RU/ENG localization including controls, tooltips, dialogs and validation messages.
- Developer/contact links in About.
- Persistent hardware-assisted libmpv preview, shared canvases, smooth seeking, looping and Space play/pause.
- Per-part rotation, direction arrows burned into output, layer card drag ordering and selection reveal.
- Exact RGB export profiles, source presets, project history, CPU/GPU charts and export-folder opening.
- Long filter graphs use a temporary UTF-8 file; concurrent app instances can share the log safely.

### Русский

- Первый публичный Windows x64 релиз с установщиком и переносимым ZIP; .NET и движки включены.
- Новая иконка, мгновенное RU/ENG всех контролов, подсказок, диалогов и проверок.
- Разработчик и кликабельные контакты в «О программе».
- Постоянный libmpv-предпросмотр, общий кадр двух холстов, быстрая перемотка, цикл и пробел.
- Поворот частей, стрелки в рендере, перетаскивание карточек и показ выбранного слоя.
- Точный RGB-экспорт, пресеты, история, графики загрузки и открытие папки результата.
- Длинные схемы фильтров вынесены во временный файл; несколько окон могут совместно писать журнал.

Earlier 0.1.0 builds were local development snapshots. / Ранее 0.1.0 распространялась как локальная тестовая сборка.

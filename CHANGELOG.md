# Changelog / Изменения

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

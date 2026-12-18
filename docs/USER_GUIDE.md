# User guide / Руководство

## Batch export / Пакетный экспорт (0.3.0)

### English

1. Open a representative source or saved project and finish the slicing layout. All queued videos must have exactly the same decoded frame width and height as this source; different durations and frame rates are supported.
2. In Export, choose **Batch processing**. Select H.264 MP4 or lossless FFV1 MKV and set quality/FPS/audio. FPS 0 retains each source's timing. Rotations, mirroring, scaling and direction markers follow the common layout.
3. Use **Add videos…** (multiple selection) or drop files into the Export tab. Duplicate paths are ignored. Drag cards to set the order; the orange line marks insertion. Remove unwanted rows with ×.
4. Choose the output folder and **Start queue**. Settings are frozen for this run, including the source crop coordinates and output canvas. Videos are encoded one at a time. Each keeps its own duration and chosen audio policy; preview is not switched to every job.
5. **Stop after current** finishes the current file and leaves later files waiting. **Start queue** resumes waiting/canceled rows. **Cancel queue** stops immediately and removes the current partial result; completed files remain. **Retry failed jobs** revalidates failed/incompatible rows and processes valid ones. An error in one video does not block the rest.

Results are named `<source>_sliced.mp4` or `.mkv`. Existing names receive `_2`, `_3`, etc.; source and output files are never overwritten. Invalid rows explain missing files, non-video inputs or mismatched dimensions. Fix/relink the files or change the common layout, then retry. Sources are rechecked just before encoding in case they changed during a long queue. Queue progress is based on completed job count plus the current file's fraction, not weighted by duration. CPU/GPU charts cover the entire run. The folder opens once if at least one file succeeded and the run was not canceled, when the folder-opening option is enabled.

The queue and destination folder are held for the current app session. Save the slicing project separately; the queue is not restored after closing the app. A new run/retry takes a fresh snapshot of the current layout/settings.

### Русский

1. Откройте типовой исходник или проект и настройте нарезку. Все видео очереди должны иметь точно такие же ширину и высоту декодированного кадра. Длительность и FPS могут отличаться.
2. На вкладке «Экспорт» выберите **Пакетная обработка**. Задайте H.264 MP4 или FFV1 MKV без потерь, качество, FPS и звук. FPS 0 сохраняет исходные метки времени каждого ролика. Повороты, отражения, масштаб и стрелки берутся из общей схемы.
3. Нажмите **Добавить ролики…** с множественным выбором или перетащите файлы на вкладку экспорта. Повторные пути игнорируются. Переставляйте карточки мышью; оранжевая линия показывает место вставки. Кнопка × удаляет строку.
4. Выберите папку и нажмите **Запустить очередь**. Схема вырезок, выходной холст и настройки фиксируются на весь запуск. Обрабатывается один файл за раз, с его длительностью и выбранной политикой звука. Предпросмотр не переключается на каждое задание.
5. **Остановить после текущего** завершает текущий файл, оставляя остальные ожидающими. **Запустить очередь** продолжает ожидающие/отменённые. **Отменить очередь** немедленно прерывает обработку и удаляет незавершённый результат; готовые файлы сохраняются. **Повторить ошибочные** заново проверяет ошибочные/несовместимые строки и обрабатывает допустимые. Ошибка одного ролика не блокирует остальные.

Имена результатов: `<исходник>_sliced.mp4` или `.mkv`. При совпадении добавляются `_2`, `_3` и далее. Существующие файлы и исходники не перезаписываются. Строки с отсутствующим файлом, фотографией или неверными размерами показывают причину. Исправьте/верните исходник или измените общую схему и повторите ошибки. Перед кодированием файл проверяется ещё раз на случай замены за время ожидания. Общий прогресс рассчитывается по количеству заданий с учётом доли текущего, без взвешивания по длительности. CPU/GPU-графики охватывают всю серию. Папка открывается один раз при наличии успешных результатов, если запуск не отменён и включена опция открытия папки.

Очередь и папка назначения хранятся в текущем сеансе. Схему нарезки сохраняйте отдельным проектом; после закрытия приложения очередь не восстанавливается. Каждый новый запуск/повтор фиксирует актуальную схему и настройки.

## English

**Mirroring (0.2.1):** The small icon beside a card's angle cycles horizontal flip → vertical flip → normal. The active mode is highlighted and its tooltip describes the next click. Mirroring follows the visible output axes after rotation. Crop coordinates and dimensions are unchanged. Preview, export, direction markers, project saving and undo/redo all use the same mode.

**Language:** RU/ENG in the upper-left corner changes the open interface immediately and is remembered. User layer names and past log entries are retained.

**Import:** Open media or drop a file. Source resolution is preserved. The preview is reduced on the fly, by default to a maximum width of 1600 px, capped at 1920×1080 for video. Full decoding may still be necessary; large or unsupported codecs can fall back to CPU.

Opening media in an existing project replaces only the source: the output canvas, part coordinates/order, rotation, mirroring, locks, project name and export settings are preserved. Undo/redo also restores the source, preview and timeline. If crops extend outside a smaller source, the layout is retained and validation explains what needs adjustment before export. Opening another project still replaces the project after the unsaved-changes prompt.

**Regions:** Pencil toggles draw mode on the source canvas. Drag to create a crop. Equal parts cuts the source into vertical strips and stacks them. The 5616 preset produces a 2496×1404 canvas: A 2496×468 at (0,0), B 2288×468 at (0,468), C 832×468 at (0,936).

**Layers:** Source X/Y/W/H are original pixel coordinates; destination X/Y/W/H describe output placement. Without Scale, rotated source dimensions are kept 1:1. Numeric edits apply on Enter/focus loss. Wheel: 4 px, Shift: 8, Ctrl: 1. Drag the handle to reorder cards; the orange line marks insertion. Clicking a canvas part centers its card in the sidebar. Lock prevents editing. The angle button rotates clockwise and swaps output W/H.

**Canvases:** Wheel zooms, middle drag pans, double-click fits. Arrow keys move a selected part by one pixel; Shift by ten. Resize handles snap to nearby edges. A shared-edge handle adjusts two adjoining source crops in one undo step. Ctrl+Z/Ctrl+Y undo/redo.

**Playback:** Play/Space, Pause/Space, first/last frame and locator update both canvases. ↻ repeats. Seeking uses keyframes while dragging and exact positioning on release. Space does not control playback inside text/number fields. Preview is silent.

**Direction marker:** The main-toolbar checkbox burns a yellow arrow onto every exported part. Angles 0/90/180/270 point up/right/down/left. This option is stored in the project and also affects still images.

**Export:** PNG/JPEG for images, H.264/FFV1 for video. FPS 0 preserves source timing. Audio can be copied automatically, encoded or muted. Output files are created atomically and never replace the source/existing result. Cancel removes partial output. Open export folder is enabled by default for this session. Charts show total system CPU/GPU load, not only the encoder; missing counters display No data. H.264 export currently uses CPU libx264.

**Projects/settings:** .ledslicer.json stores relative media paths where possible. Locate source relinks a moved file of the same dimensions. Settings/logs live in the current user's LocalApplicationData/LedSlicer. Uninstall preserves them. Log export can contain paths and file names; review it before posting publicly.

## Русский

**Зеркальное отражение (0.2.1):** Маленькая пиктограмма рядом с углом на карточке переключает отражение по ширине → по высоте → обычный вид. Активный режим подсвечивается, подсказка объясняет следующее нажатие. Отражение применяется по осям выходной части после поворота. Координаты вырезки и размеры не меняются. Режим учитывается в предпросмотре, экспорте, стрелках-маркерах, сохранении проекта и отмене/повторе.

**Язык:** RU/ENG вверху слева мгновенно меняет интерфейс и запоминается. Пользовательские имена слоёв и прежние записи журнала сохраняются.

**Импорт:** Откройте медиа или перетащите файл. Размер исходника не меняется. Предпросмотр уменьшается на лету: по умолчанию ширина до 1600 px, видео ограничено 1920×1080. Полное декодирование исходника всё равно может требоваться; аппаратный декодер зависит от кодека и GPU.

Открытие медиа в существующем проекте заменяет только исходник: сохраняются выходной холст, координаты и порядок частей, повороты, отражения, блокировки, имя проекта и настройки экспорта. Отмена/повтор восстанавливают также исходник, предпросмотр и шкалу времени. Если вырезки выходят за границы меньшего исходника, схема сохраняется, а проверка показывает, что исправить перед экспортом. Открытие другого проекта по-прежнему заменяет проект с подтверждением несохранённых изменений.

**Области:** Карандаш включает рисование на исходнике. «Равные части» нарезают вертикальные полосы и укладывают их вниз. LED-пресет 5616×468 создаёт холст 2496×1404: A 2496×468 в (0,0), B 2288×468 в (0,468), C 832×468 в (0,936).

**Слои:** Первая строка X/Y/W/H — вырезка, вторая — размещение. Без масштабирования сохраняется 1:1 с учётом поворота. Числа применяются по Enter или потере фокуса. Колесо: 4 px, Shift: 8, Ctrl: 1. Карточки перетаскиваются за ручку; оранжевая линия показывает вставку. Выбор части на холсте прокручивает её карточку к центру. Замок запрещает редактирование. Кнопка угла поворачивает по часовой стрелке и меняет местами выходные W/H.

**Холсты:** Колесо — масштаб, средняя кнопка — панорама, двойной щелчок — вписать. Стрелки двигают на 1 px, Shift — на 10. Маркеры размера примагничиваются к границам; цветная ручка общей границы меняет две вырезки сразу. Ctrl+Z/Ctrl+Y — отмена/повтор.

**Воспроизведение:** Пробел — Play/Pause, ↻ — цикл. Локатор обновляет оба холста. При перетаскивании используется быстрый поиск, после отпускания — точный кадр. Пробел не мешает вводу в полях. Предпросмотр без звука.

**Маркеры:** «Стрелка-маркер» на главной панели наносит жёлтую стрелку на каждую часть итогового файла. 0/90/180/270° — вверх/вправо/вниз/влево. Настройка хранится в проекте и работает также с фото.

**Экспорт:** PNG/JPEG для фото, H.264/FFV1 для видео. FPS 0 сохраняет исходные метки времени. Звук — авто, перекодирование или без звука. Исходник и существующий результат не перезаписываются; отмена удаляет незавершённый файл. Открытие папки включено по умолчанию в текущем сеансе. Графики показывают общую загрузку компьютера; без счётчика выводится «Нет данных». H.264 использует CPU libx264.

**Файлы:** Проект .ledslicer.json хранит относительные пути, когда возможно. «Найти исходник» восстанавливает связь с файлом тех же размеров. Настройки и журнал лежат в LocalApplicationData/LedSlicer и сохраняются при удалении программы. Перед публичной отправкой журнала проверьте пути и имена файлов.

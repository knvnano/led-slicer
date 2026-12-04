# User guide / Руководство

## English

**Mirroring (0.2.1):** The small icon beside a card's angle cycles horizontal flip → vertical flip → normal. The active mode is highlighted and its tooltip describes the next click. Mirroring follows the visible output axes after rotation. Crop coordinates and dimensions are unchanged. Preview, export, direction markers, project saving and undo/redo all use the same mode.

**Language:** RU/ENG in the upper-left corner changes the open interface immediately and is remembered. User layer names and past log entries are retained.

**Import:** Open media or drop a file. Source resolution is preserved. The preview is reduced on the fly, by default to a maximum width of 1600 px, capped at 1920×1080 for video. Full decoding may still be necessary; large or unsupported codecs can fall back to CPU.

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

**Области:** Карандаш включает рисование на исходнике. «Равные части» нарезают вертикальные полосы и укладывают их вниз. LED-пресет 5616×468 создаёт холст 2496×1404: A 2496×468 в (0,0), B 2288×468 в (0,468), C 832×468 в (0,936).

**Слои:** Первая строка X/Y/W/H — вырезка, вторая — размещение. Без масштабирования сохраняется 1:1 с учётом поворота. Числа применяются по Enter или потере фокуса. Колесо: 4 px, Shift: 8, Ctrl: 1. Карточки перетаскиваются за ручку; оранжевая линия показывает вставку. Выбор части на холсте прокручивает её карточку к центру. Замок запрещает редактирование. Кнопка угла поворачивает по часовой стрелке и меняет местами выходные W/H.

**Холсты:** Колесо — масштаб, средняя кнопка — панорама, двойной щелчок — вписать. Стрелки двигают на 1 px, Shift — на 10. Маркеры размера примагничиваются к границам; цветная ручка общей границы меняет две вырезки сразу. Ctrl+Z/Ctrl+Y — отмена/повтор.

**Воспроизведение:** Пробел — Play/Pause, ↻ — цикл. Локатор обновляет оба холста. При перетаскивании используется быстрый поиск, после отпускания — точный кадр. Пробел не мешает вводу в полях. Предпросмотр без звука.

**Маркеры:** «Стрелка-маркер» на главной панели наносит жёлтую стрелку на каждую часть итогового файла. 0/90/180/270° — вверх/вправо/вниз/влево. Настройка хранится в проекте и работает также с фото.

**Экспорт:** PNG/JPEG для фото, H.264/FFV1 для видео. FPS 0 сохраняет исходные метки времени. Звук — авто, перекодирование или без звука. Исходник и существующий результат не перезаписываются; отмена удаляет незавершённый файл. Открытие папки включено по умолчанию в текущем сеансе. Графики показывают общую загрузку компьютера; без счётчика выводится «Нет данных». H.264 использует CPU libx264.

**Файлы:** Проект .ledslicer.json хранит относительные пути, когда возможно. «Найти исходник» восстанавливает связь с файлом тех же размеров. Настройки и журнал лежат в LocalApplicationData/LedSlicer и сохраняются при удалении программы. Перед публичной отправкой журнала проверьте пути и имена файлов.

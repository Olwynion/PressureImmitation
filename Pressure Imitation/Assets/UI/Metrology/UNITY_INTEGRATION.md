# Подключение ассетов в Unity

Пакет рассчитан на существующий проект с UGUI и TextMeshPro. Текст не запечён в PNG: подписи, значения и состояния остаются динамическими и локализуемыми.

## 1. Размещение

Скопируйте папку `ui-assets` в проект, например:

```text
Assets/UI/Metrology/
  Runtime/MetrologyUITheme.cs
  Textures/*.png
  theme.json
```

Файл `generate_assets.ps1` в Unity переносить не обязательно: это исходный генератор для последующей правки графики.

## 2. Настройки импорта PNG

Для всех файлов отключите `Generate Mip Maps`, включите `Alpha Is Transparency`, задайте `Wrap Mode = Clamp`.

### panel-9slice.png

- Texture Type: `Sprite (2D and UI)`
- Sprite Mode: `Single`
- Mesh Type: `Full Rect`
- Filter Mode: `Bilinear`
- Pixels Per Unit: `100`
- Sprite Editor > Border: `12, 12, 12, 12`
- В компоненте Image: Type = `Sliced`

### button-states.png

- Texture Type: `Sprite (2D and UI)`
- Sprite Mode: `Multiple`
- Sprite Editor > Slice > Grid by Cell Size: `128 x 128`
- Pivot: `Center`
- Порядок слева направо: `normal`, `hover`, `pressed`, `disabled`
- Используйте `Button > Transition = Sprite Swap`

### ui-icon-atlas.png

- Texture Type: `Sprite (2D and UI)`
- Sprite Mode: `Multiple`
- Sprite Editor > Slice > Grid by Cell Size: `128 x 128`
- Pivot: `Center`
- Порядок по строкам:

```text
interact       inspect        connected      disconnected
pressure       signal         cable          pump
valve          warning        error          success
settings       back           save           close
```

Пиктограммы белые с прозрачностью. Нужный цвет задавайте через `Image.color`, не создавая копии текстуры.

### LCD-слои

Для `lcd-background.png`, `lcd-pixel-grid.png`, `lcd-vignette.png`, `lcd-noise.png`:

- Texture Type: `Sprite (2D and UI)` или `Default`, если используется `RawImage`
- Filter Mode: `Bilinear`; для подчёркнуто пиксельной сетки допустим `Point`
- Compression: `None` для экрана прибора, чтобы не появлялись цветные блоки
- `lcd-noise.png`: Tile, если шум повторяется материалом; иначе Clamp

## 3. Тема

1. Положите `MetrologyUITheme.cs` в `Assets/UI/Metrology/Runtime`.
2. В Unity выберите `Create > Pressure Simulation > UI Theme`.
3. Создайте `MetrologyUITheme.asset` и используйте его как единый источник цветов.
4. Значения в `theme.json` предназначены для редакторских скриптов, UI Toolkit или сверки с макетами.

Основной шрифт интерфейса: включённый в пакет `IBM Plex Sans Condensed`. Для LCD используйте `IBM Plex Mono`: он сохраняет приборную моноширинность без чрезмерно стилизованных пиксельных букв. Оба содержат кириллицу и поставляются с лицензиями OFL. Порядок создания TMP Font Asset, диапазоны размеров и fallback описаны в `FONT_GUIDE.md`.

Файлы из `Examples/` служат эталонами компоновки. Не помещайте эти PNG в Canvas как готовый интерфейс: соберите показанные блоки из отдельных `Image` и `TMP_Text`, чтобы значения, состояния и локализация оставались динамическими.

## 4. Рекомендуемые префабы

```text
HUDRoot (Canvas, Scale With Screen Size 1920x1080)
├─ Crosshair
├─ InteractionPrompt
│  ├─ KeyIcon
│  └─ Label (TMP)
├─ EquipmentCard
│  ├─ DeviceIcon
│  ├─ DeviceName (TMP)
│  ├─ ConnectionState
│  └─ MeasurementValue (TMP)
└─ ToastLayer

IKSUDisplay
├─ LcdBackground
├─ PixelGrid
├─ Header
│  ├─ Mode (TMP)
│  ├─ Battery
│  └─ Clock (TMP)
├─ Content
│  ├─ PrimaryValue (TMP)
│  ├─ Unit (TMP)
│  └─ MenuRows
├─ StatusLine (TMP)
├─ Vignette
└─ Noise
```

У декоративных LCD-слоёв отключите `Raycast Target`. `PixelGrid`, `Vignette` и `Noise` должны находиться поверх текста, но иметь небольшую прозрачность. Начальные значения: PixelGrid 8–14%, Vignette 35–50%, Noise 2–4%.

## 5. Подключение экрана ИКСУ-260

Не меняйте публичный контракт существующего `DisplayManager`. Сохраните ссылки на `displayText`, `statusLine`, `batteryIndicator`, `timeDisplay`, `indicatorText`, заменив только визуальные объекты и стили.

Для экрана на 3D-модели:

1. Создайте отдельный Canvas для LCD и выводите его в `RenderTexture` размером 1024x512.
2. Назначьте RenderTexture материалу экрана ИКСУ-260.
3. У материала отключите металлический блеск, задайте небольшую эмиссию, привязанную к состоянию подсветки.
4. Геометрию рамки, стекло и блики оставьте в 3D; UI отвечает только за содержимое матрицы.
5. При выключении прибора плавно уменьшайте эмиссию и контраст, а не скрывайте Canvas одним кадром.

Меню следует строить из повторяемых строк-префабов. На экране одновременно держите не более четырёх строк; активную строку выделяйте тёмной инверсной полосой. Значение и единицу измерения размещайте в отдельных TMP-полях, чтобы разрядность не сдвигала единицу.

## 6. Кнопки и подписи

- Не помещайте подпись в текстуру кнопки.
- TMP-текст должен быть дочерним объектом кнопки и иметь внутренние поля не менее 12 px.
- Включите Auto Size только в ограниченном диапазоне, например 18–24 px.
- Для `ON/OFF` используйте одну строку по центру и не шире 70% кнопки.
- Реальные подписи ИКСУ-260 должны повторять расположение оригинала; атлас содержит только универсальные пиктограммы.

## 7. Проверка перед сдачей

- 16:9, 16:10 и 4:3 не ломают HUD.
- Русские подписи не обрезаются и не выходят за кнопки.
- LCD читается и в Game View, и на материале 3D-экрана.
- Проверены состояния: питание выключено, загрузка, меню, измерение, калибровка, ошибка датчика, нет соединения.
- Hover/Pressed/Disabled различимы, но не меняют геометрию кнопки.
- Иконки не размываются при целевом размере 24, 32 и 48 px.
- Контраст значимых надписей не ниже 4.5:1.


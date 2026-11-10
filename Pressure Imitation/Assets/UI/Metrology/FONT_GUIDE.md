# Шрифты и TextMeshPro

## Состав

- `IBM Plex Sans Condensed Regular` — основной текст, подписи и значения HUD.
- `IBM Plex Sans Condensed SemiBold` — заголовки, активные кнопки и ключевые значения.
- `IBM Plex Mono Regular / Medium` — содержимое LCD ИКСУ-260.

Оба семейства распространяются по SIL Open Font License 1.1. Лицензии лежат рядом с файлами шрифтов. Mono-начертание даёт технический характер без нарочито игровых пиксельных форм. Эффект реальной матрицы создаётся отдельной текстурой `lcd-pixel-grid.png`, поэтому буквы остаются читаемыми.

## Создание TMP Font Asset

1. Импортируйте папку `Fonts` в Unity.
2. Откройте `Window > TextMeshPro > Font Asset Creator`.
3. Для IBM Plex создайте два SDF-атласа: Regular и SemiBold.
4. Для IBM Plex Mono создайте отдельные SDF-атласы Regular и Medium.
5. Source Font File: соответствующий `.ttf`.
6. Sampling Point Size: `Auto Sizing`.
7. Padding: `8–12` для Sans Condensed, `6–10` для Mono.
8. Atlas Resolution: сначала `2048 × 2048`.
9. Character Set: `Characters from File`.
10. В качестве файла выберите `TMP_CHARACTER_SET.txt`.
11. Render Mode: `SDFAA` для обоих семейств.
12. Сохраните Font Assets в `Assets/UI/Metrology/Fonts/TMP`.

Не используйте Dynamic Atlas Population в финальной сборке прибора без необходимости: статический набор предотвращает пропадание русских символов и делает результат воспроизводимым.

## Размеры

| Элемент | Шрифт | Размер при 1920×1080 |
|---|---|---:|
| Заголовок панели | IBM Plex SemiBold | 26–32 px |
| Основное значение HUD | IBM Plex SemiBold | 48–64 px |
| Обычная подпись | IBM Plex Regular | 20–24 px |
| Подсказка взаимодействия | IBM Plex Regular | 22–26 px |
| LCD: крупное значение | IBM Plex Mono Medium | 56–80 px |
| LCD: строка меню | IBM Plex Mono Regular | 24–30 px |
| LCD: строка статуса | IBM Plex Mono Regular | 16–20 px |

Для самого экрана ИКСУ размеры оценивайте в пикселях RenderTexture 1024×512.

## Правила применения

- Не растягивайте текст через Transform.
- Не используйте курсив на LCD.
- Единицу измерения храните в отдельном TMP-поле.
- Для чисел используйте фиксированную ширину контейнера, чтобы показания не прыгали.
- Не включайте Auto Size без нижней границы. Для кнопок допустим диапазон 18–24 px.
- `ON/OFF` и русские подписи должны иметь одинаковые внутренние поля и не касаться рамки.
- На LCD используйте текст `#26352D`, фон `#ACBD90`; чистые чёрный и белый выглядят слишком современно.
- Эффект пиксельной матрицы создавайте наложением `lcd-pixel-grid.png` с прозрачностью 8–14%, а не деформацией букв.
- Для точного совпадения с настоящим ИКСУ-260 Mono можно заменить после получения фронтального фото экрана. Структура TMP останется прежней.

## Fallback

В `TMP Settings > Fallback Font Assets` добавьте IBM Plex Sans Condensed Regular после основных ассетов. Не используйте Mono как fallback для HUD.


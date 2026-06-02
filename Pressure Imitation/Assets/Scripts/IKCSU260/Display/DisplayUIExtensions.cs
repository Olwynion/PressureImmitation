using TMPro;
using UnityEngine;

namespace IKCSU260.Display
{
    public static class DisplayUIExtensions
    {
        /// <summary>
        /// Безопасная установка текста (проверка на null внутри).
        /// </summary>
        public static void SetTextSafe(this TextMeshProUGUI element, string text)
        {
            if (element != null) element.text = text ?? "";
        }

        /// <summary>
        /// Безопасная установка цвета.
        /// </summary>
        public static void SetColorSafe(this TextMeshProUGUI element, Color color)
        {
            if (element != null) element.color = color;
        }

        /// <summary>
        /// Базовая настройка элемента (шрифт, выравнивание, цвет).
        /// </summary>
        public static void SetupStyle(this TextMeshProUGUI element, int fontSize, Color color, TextAlignmentOptions alignment)
        {
            if (element == null) return;
        
            element.fontSize = fontSize;
            element.color = color;
            element.alignment = alignment;
        }

        /// <summary>
        /// Расширенная настройка для главного экрана (отступы, перенос слов).
        /// </summary>
        public static void SetupMainScreenStyle(this TextMeshProUGUI element, 
            float fontSize, 
            FontStyles style, 
            TextAlignmentOptions align, 
            Vector4 margin, 
            bool wordWrap, 
            bool autoSize)
        {
            if (element == null) return;

            element.fontSize = fontSize;
            element.fontStyle = style;
            element.alignment = align;
            element.margin = margin;
            element.enableWordWrapping = wordWrap;
            element.enableAutoSizing = autoSize;
            element.overflowMode = TextOverflowModes.Overflow;
        }

        /// <summary>
        /// Специфичная настройка якорей для индикатора (вынесена из Initialize).
        /// </summary>
        public static void ConfigureCustomAnchors(this TextMeshProUGUI element)
        {
            if (element == null) return;

            var r = element.rectTransform;
            if (r != null)
            {
                r.anchorMin = Vector2.right; // (1, 0)
                r.anchorMax = Vector2.right;
                r.pivot = Vector2.right;
                r.anchoredPosition = new Vector2(-106f, 43f);
                Vector3 pos = r.localPosition;
                r.localPosition = new Vector3(pos.x, pos.y, 5f);
            }
        }
    }
}

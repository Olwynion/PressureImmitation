using System.Text;

namespace IKCSU260.Display
{
    public static class DisplayStringUtils
    {
        /// <summary>
        /// Очищает текст от мусорных символов возврата каретки.
        /// </summary>
        public static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return text.Replace("\r\n", "\n").Replace("\r", "\n");
        }

        /// <summary>
        /// Форматирует текст для режима измерения.
        /// </summary>
        public static string FormatMeasurement(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            if (!text.Contains("\n")) return text;

            string[] lines = text.Split('\n');
            var result = new StringBuilder();

            // В оригинале логика была простой: просто собрать строки обратно.
            // Если в будущем нужно будет обернуть вторую строку в теги <size=...>, делать это здесь.
            for (int i = 0; i < lines.Length; i++)
            {
                result.Append(lines[i]).Append('\n');
            }

            return result.ToString().TrimEnd('\n', '\r');
        }
    }
}
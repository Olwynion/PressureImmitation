using UnityEngine;

namespace PressureSimulation.UI
{
    [CreateAssetMenu(menuName = "Pressure Simulation/UI Theme", fileName = "MetrologyUITheme")]
    public sealed class MetrologyUITheme : ScriptableObject
    {
        public Color background = Hex("0E151A");
        public Color panel = Hex("182129", 0.92f);
        public Color panelRaised = Hex("26333D", 0.96f);
        public Color primaryBlue = Hex("4F91BA");
        public Color primaryBlueHover = Hex("69AED8");
        public Color textPrimary = Hex("F1F5F7");
        public Color textSecondary = Hex("A9B7C0");
        public Color success = Hex("66B896");
        public Color warning = Hex("D7A84D");
        public Color error = Hex("D96B68");
        public Color divider = Hex("6F8797");
        public Color lcdBackground = Hex("ACBD90");
        public Color lcdPixel = Hex("26352D");

        private static Color Hex(string value, float alpha = 1f)
        {
            ColorUtility.TryParseHtmlString("#" + value, out var color);
            color.a = alpha;
            return color;
        }
    }
}

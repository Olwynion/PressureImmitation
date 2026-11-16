namespace Laboratory.Tests
{
    using System.Reflection;
    using IKCSU260.Display;
    using NUnit.Framework;
    using TMPro;
    using UnityEngine;
    using UnityEngine.UI;

    public sealed class TestLcdReadings
    {
        [Test]
        public void VerificationKeepsAllFourReadingsAndCentersTheWorkingArea()
        {
            var root = new GameObject("LCD", typeof(RectTransform));
            try
            {
                var presenter = root.AddComponent<IKSULcdPresentation>();
                var primary = Text(root.transform);
                Set(presenter, "_primary", primary); Set(presenter, "_header", Text(root.transform));
                Set(presenter, "_unit", Text(root.transform));
                Set(presenter, "_rows", new TextMeshProUGUI[0]); Set(presenter, "_selection", new Image[0]);
                const string readings = "Pэт: 0,588 МПа\nIизм: 20,016 мА\nPизм: 6,006 кгс/см²\nПогр: 0,100 %";
                presenter.Present("Поверка ЭПД\n" + readings, false, false, Color.black);
                Assert.AreEqual(readings, primary.text);
                Assert.AreEqual(VerticalAlignmentOptions.Middle, primary.verticalAlignment);
                Assert.AreEqual(HorizontalAlignmentOptions.Center, primary.horizontalAlignment);
                Assert.Greater(primary.rectTransform.anchorMin.y, .15f);
                Assert.LessOrEqual(primary.rectTransform.anchorMax.y, .81f);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void FifthMenuItemHasItsOwnVisibleRowAboveTheStatusArea()
        {
            var root = new GameObject("LCD", typeof(RectTransform));
            try
            {
                var presenter = root.AddComponent<IKSULcdPresentation>();
                Set(presenter, "_primary", Text(root.transform)); Set(presenter, "_header", Text(root.transform));
                Set(presenter, "_unit", Text(root.transform)); Set(presenter, "_statusFields", new TextMeshProUGUI[0]);
                var rows = new[] { Text(root.transform), Text(root.transform), Text(root.transform), Text(root.transform) };
                var bands = new Image[4];
                for (int i = 0; i < bands.Length; i++)
                {
                    bands[i] = new GameObject("Band", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                    bands[i].transform.SetParent(root.transform, false);
                }
                Set(presenter, "_rows", rows); Set(presenter, "_selection", bands);
                presenter.Initialize();
                presenter.Present("Меню\nИзмерение\nЭмуляция\nСимуляция\nПоверка ПД\n>Архив", false, true, Color.black);
                rows = (TextMeshProUGUI[])typeof(IKSULcdPresentation).GetField("_rows", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(presenter);
                Assert.AreEqual(5, rows.Length); Assert.IsTrue(rows[4].enabled);
                Assert.AreEqual("Архив", rows[4].text);
                Assert.Greater(rows[4].rectTransform.anchorMin.y, .15f);
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static TextMeshProUGUI Text(Transform parent)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false); return go.GetComponent<TextMeshProUGUI>();
        }

        private static void Set(IKSULcdPresentation presenter, string field, object value)
        {
            typeof(IKSULcdPresentation).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(presenter, value);
        }
    }
}

using NUnit.Framework;
using UnityEngine;
using IKCSU260.Menu;

public class TestMenuVisibility
{
    [Test]
    public void ReopeningMainMenu_SelectsAVisibleItem()
    {
        var go = new GameObject();
        try
        {
            var menu = go.AddComponent<MenuSystem>();
            menu.Initialize();
            menu.CurrentNode.selectedChild = menu.CurrentNode.GetChildren()[5];
            menu.ResetToMainMenu();
            StringAssert.Contains(">Измерения", menu.GetCurrentDisplayText());
        }
        finally { Object.DestroyImmediate(go); }
    }

    [Test]
    public void ReturningFromArchive_KeepsSelectionVisible()
    {
        var go = new GameObject();
        try
        {
            var menu = go.AddComponent<MenuSystem>();
            menu.Initialize();
            menu.CurrentNode.selectedChild = menu.CurrentNode.GetChildren()[4];
            Assert.IsTrue(menu.SelectCurrentItem());
            Assert.IsTrue(menu.GoBack());
            StringAssert.Contains(">Архив", menu.GetCurrentDisplayText());
        }
        finally { Object.DestroyImmediate(go); }
    }
}

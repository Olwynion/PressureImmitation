using NUnit.Framework;

public class TestMenuNode
{
    private IKCSU260.Menu.MenuSystem.MenuNode _root;
    private IKCSU260.Menu.MenuSystem.MenuNode _child1;
    private IKCSU260.Menu.MenuSystem.MenuNode _child2;

    [SetUp]
    public void Setup()
    {
        _root = new IKCSU260.Menu.MenuSystem.MenuNode("root", "Корень");
        _child1 = new IKCSU260.Menu.MenuSystem.MenuNode("child1", "Дочерний 1");
        _child2 = new IKCSU260.Menu.MenuSystem.MenuNode("child2", "Дочерний 2");
    }

    [Test]
    public void Constructor_SetsIdAndDisplayName()
    {
        var node = new IKCSU260.Menu.MenuSystem.MenuNode("test_id", "Тест");
        Assert.AreEqual("test_id", node.id);
        Assert.AreEqual("Тест", node.displayName);
    }

    [Test]
    public void Constructor_DisplayNameDefaultsToId()
    {
        var node = new IKCSU260.Menu.MenuSystem.MenuNode("test_id");
        Assert.AreEqual("test_id", node.displayName);
    }

    [Test]
    public void AddChild_IncrementsChildCount()
    {
        Assert.AreEqual(0, _root.childCount);
        _root.AddChild(_child1);
        Assert.AreEqual(1, _root.childCount);
        _root.AddChild(_child2);
        Assert.AreEqual(2, _root.childCount);
    }

    [Test]
    public void AddChild_SetsParent()
    {
        _root.AddChild(_child1);
        Assert.AreEqual(_root, _child1.parent);
    }

    [Test]
    public void AddChild_SetsFirstChildAndSelectedChild()
    {
        _root.AddChild(_child1);
        Assert.AreEqual(_child1, _root.firstChild);
        Assert.AreEqual(_child1, _root.selectedChild);
    }

    [Test]
    public void AddChild_SecondChild_LinkedAsNextSibling()
    {
        _root.AddChild(_child1);
        _root.AddChild(_child2);
        Assert.AreEqual(_child2, _child1.nextSibling);
    }

    [Test]
    public void AddChild_DoesNotOverwriteFirstChild()
    {
        _root.AddChild(_child1);
        _root.AddChild(_child2);
        Assert.AreEqual(_child1, _root.firstChild);
    }

    [Test]
    public void GetChildren_ReturnsAllChildren()
    {
        _root.AddChild(_child1);
        _root.AddChild(_child2);
        var children = _root.GetChildren();
        Assert.AreEqual(2, children.Length);
        Assert.AreEqual(_child1, children[0]);
        Assert.AreEqual(_child2, children[1]);
    }

    [Test]
    public void GetChildren_Empty_ReturnsEmptyArray()
    {
        var children = _root.GetChildren();
        Assert.AreEqual(0, children.Length);
    }

    [Test]
    public void GetChildren_DoesNotIncludeGrandchildren()
    {
        var grandchild = new IKCSU260.Menu.MenuSystem.MenuNode("grandchild");
        _root.AddChild(_child1);
        _child1.AddChild(grandchild);
        var children = _root.GetChildren();
        Assert.AreEqual(1, children.Length);
        Assert.AreEqual(_child1, children[0]);
    }

    [Test]
    public void isSelectable_DefaultsToTrue()
    {
        Assert.IsTrue(_root.isSelectable);
    }

    [Test]
    public void MultipleChildren_LinkedListTraversalOrder()
    {
        var c3 = new IKCSU260.Menu.MenuSystem.MenuNode("c3");
        _root.AddChild(_child1);
        _root.AddChild(_child2);
        _root.AddChild(c3);
        var children = _root.GetChildren();
        Assert.AreEqual(3, children.Length);
        Assert.AreEqual("child1", children[0].id);
        Assert.AreEqual("child2", children[1].id);
        Assert.AreEqual("c3", children[2].id);
    }
}

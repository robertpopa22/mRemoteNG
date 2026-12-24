using mRemoteNG.Config.Putty;
using mRemoteNG.Connection;
using mRemoteNG.Properties;
using mRemoteNG.Tree;
using mRemoteNG.Tree.Root;
using NUnit.Framework;

namespace mRemoteNGTests.Connection;

[NonParallelizable]
public class AdditionalConnectionFileTests
{
    private static ConnectionsService WithTree(ConnectionTreeModel tree, string primary)
    {
        var service = new ConnectionsService(PuttySessionsManager.Instance);
        typeof(ConnectionsService).GetProperty(nameof(service.ConnectionTreeModel))!.SetValue(service, tree);
        typeof(ConnectionsService).GetProperty(nameof(service.ConnectionFileName))!.SetValue(service, primary);
        return service;
    }

    [Test]
    public void MissingOrUnrelatedRootsCannotBeClosed()
    {
        var tree = new ConnectionTreeModel();
        var root = new RootNodeInfo(RootNodeType.Connection);
        var service = WithTree(tree, "main.xml");
        tree.AddRootNode(root);
        Assert.That(service.CanCloseAdditionalConnectionFile(null), Is.False);
        Assert.That(service.CanCloseAdditionalConnectionFile(root), Is.False);
        tree.AddRootNode(new RootNodeInfo(RootNodeType.Connection) { Filename = "extra.xml" });
        Assert.That(service.CanCloseAdditionalConnectionFile(new RootNodeInfo(RootNodeType.Connection)), Is.False);
        Assert.That(service.CanCloseAdditionalConnectionFile(new RootPuttySessionsNodeInfo()), Is.False);
    }

    [TestCase("main.xml", "MAIN.XML")]
    [TestCase("main.xml", "")]
    [TestCase("", "")]
    public void ClosingPrimaryIsIgnoredButAnotherFileCanClose(string primary, string firstFile)
    {
        var tree = new ConnectionTreeModel();
        var first = new RootNodeInfo(RootNodeType.Connection) { Filename = firstFile };
        var second = new RootNodeInfo(RootNodeType.Connection) { Filename = "extra.xml" };
        tree.AddRootNode(first);
        tree.AddRootNode(second);
        var service = WithTree(tree, primary);
        Assert.That(service.CanCloseAdditionalConnectionFile(first), Is.False);
        service.CloseAdditionalConnectionFile(first);
        Assert.That(tree.RootNodes, Is.EqualTo(new[] { first, second }));
        Assert.That(service.CanCloseAdditionalConnectionFile(second), Is.True);
    }

    [Test]
    public void ClosingOneFilePreservesOtherAdditionalFilesAndTheirOrder()
    {
        var tree = new ConnectionTreeModel();
        var main = new RootNodeInfo(RootNodeType.Connection) { Filename = "main.xml" };
        var removed = new RootNodeInfo(RootNodeType.Connection) { Filename = "removed.xml" };
        var kept = new RootNodeInfo(RootNodeType.Connection) { Filename = "kept.xml" };
        tree.AddRootNode(main);
        tree.AddRootNode(removed);
        tree.AddRootNode(kept);
        var service = WithTree(tree, main.Filename);
        var settings = OptionsConnectionsPage.Default;
        string original = settings.AdditionalConnectionFiles;
        try
        {
            service.CloseAdditionalConnectionFile(removed);
            Assert.That(tree.RootNodes, Is.EqualTo(new[] { main, kept }));
            Assert.That(settings.AdditionalConnectionFiles, Is.EqualTo(kept.Filename));
        }
        finally
        {
            settings.AdditionalConnectionFiles = original;
            settings.Save();
        }
    }
}

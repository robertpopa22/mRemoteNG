using mRemoteNG.App;
using mRemoteNG.Connection;
using mRemoteNG.Container;
using mRemoteNG.Tree;
using mRemoteNG.Tree.Root;
using mRemoteNG.UI.Forms;
using NUnit.Framework;

namespace mRemoteNGTests.App;

public class ExportTargetTests
{
    [Test]
    public void ScopeSelectsOnlyTheRequestedNodeOrFallsBackToTheConnectionRoot()
    {
        var tree = new ConnectionTreeModel();
        tree.AddRootNode(new RootPuttySessionsNodeInfo());
        var folder = new ContainerInfo();
        var connection = new ConnectionInfo();
        Assert.That(Export.ResolveTarget(tree, FrmExport.ExportScope.Everything, folder, connection), Is.Null);
        var root = new RootNodeInfo(RootNodeType.Connection);
        tree.AddRootNode(root);
        Assert.That(Export.ResolveTarget(tree, FrmExport.ExportScope.Everything, folder, connection), Is.SameAs(root));
        Assert.That(Export.ResolveTarget(tree, FrmExport.ExportScope.SelectedFolder, folder, connection), Is.SameAs(folder));
        Assert.That(Export.ResolveTarget(tree, FrmExport.ExportScope.SelectedConnection, folder, connection), Is.SameAs(connection));
        Assert.That(Export.ResolveTarget(tree, FrmExport.ExportScope.SelectedFolder, null, connection), Is.SameAs(root));
        Assert.That(Export.ResolveTarget(tree, FrmExport.ExportScope.SelectedConnection, folder, null), Is.SameAs(root));
    }
}

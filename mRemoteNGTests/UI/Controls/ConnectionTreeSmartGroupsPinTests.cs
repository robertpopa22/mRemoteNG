using System.Linq;
using System.Threading;
using System.Windows.Forms;
using BrightIdeasSoftware;
using mRemoteNG.Connection;
using mRemoteNG.Container;
using mRemoteNG.Properties;
using mRemoteNG.Tree;
using mRemoteNG.Tree.Root;
using mRemoteNG.Tree.Smart;
using mRemoteNG.UI.Controls.ConnectionTree;
using NUnit.Framework;

namespace mRemoteNGTests.UI.Controls
{
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    public class ConnectionTreeSmartGroupsPinTests
    {
        private bool _originalPinSetting;

        [SetUp]
        public void SetUp()
        {
            _originalPinSetting = OptionsConnectionsPage.Default.PinSmartGroupsToTop;
        }

        [TearDown]
        public void TearDown()
        {
            OptionsConnectionsPage.Default.PinSmartGroupsToTop = _originalPinSetting;
        }

        [Test]
        public void GetOrderedRootNodes_PlacesSmartGroupsFirstOnlyWhenPinned_WithoutMutatingModel()
        {
            var model = new ConnectionTreeModel();
            var connectionsRoot = new RootNodeInfo(RootNodeType.Connection);
            var puttyRoot = new RootPuttySessionsNodeInfo();
            var smartRoot = new SmartGroupRoot();

            model.AddRootNode(connectionsRoot);
            model.AddRootNode(puttyRoot);
            model.AddRootNode(smartRoot);

            OptionsConnectionsPage.Default.PinSmartGroupsToTop = false;
            var unpinned = ConnectionTree.GetOrderedRootNodes(model.RootNodes).ToList();
            Assert.That(unpinned, Is.EqualTo(new ContainerInfo[] { connectionsRoot, puttyRoot, smartRoot }));

            OptionsConnectionsPage.Default.PinSmartGroupsToTop = true;
            var pinned = ConnectionTree.GetOrderedRootNodes(model.RootNodes).ToList();
            Assert.That(pinned, Is.EqualTo(new ContainerInfo[] { smartRoot, connectionsRoot, puttyRoot }));

            // Model RootNodes[0] must remain the saved connections root so serializers, importers,
            // SecurityPage, and RestApiService never target SmartGroupRoot.
            Assert.That(model.RootNodes[0], Is.SameAs(connectionsRoot));
            Assert.That(model.RootNodes[2], Is.SameAs(smartRoot));
        }

        [Test]
        public void ApplyRootNodeOrder_ReordersDisplayedRootsLiveAndKeepsGetRootConnectionNode()
        {
            OptionsConnectionsPage.Default.PinSmartGroupsToTop = false;

            var model = new ConnectionTreeModel();
            var connectionsRoot = new RootNodeInfo(RootNodeType.Connection) { Name = "SavedRoot" };
            connectionsRoot.AddChild(new ConnectionInfo { Name = "srv-1" });
            var smartRoot = new SmartGroupRoot();
            smartRoot.AddChild(new ConnectedGroupNode());
            smartRoot.AddChild(new RecentGroupNode());
            model.AddRootNode(connectionsRoot);
            model.AddRootNode(smartRoot);

            using var host = new Form();
            using var tree = new ConnectionTree { Dock = DockStyle.Fill };
            host.Controls.Add(tree);
            _ = host.Handle;
            _ = tree.Handle;

            tree.ConnectionTreeModel = model;
            Assert.That(tree.Roots.Cast<ContainerInfo>().First(), Is.SameAs(connectionsRoot));
            Assert.That(tree.GetRootConnectionNode(), Is.SameAs(connectionsRoot));

            OptionsConnectionsPage.Default.PinSmartGroupsToTop = true;
            tree.ApplyRootNodeOrder();

            Assert.That(tree.Roots.Cast<ContainerInfo>().First(), Is.SameAs(smartRoot));
            Assert.That(tree.GetRootConnectionNode(), Is.SameAs(connectionsRoot));
            Assert.That(model.RootNodes[0], Is.SameAs(connectionsRoot));

            OptionsConnectionsPage.Default.PinSmartGroupsToTop = false;
            tree.ApplyRootNodeOrder();

            Assert.That(tree.Roots.Cast<ContainerInfo>().First(), Is.SameAs(connectionsRoot));
        }

        [Test]
        public void DragAndDrop_RefusesSmartGroupNodesAsSourceOrTarget()
        {
            var handler = new ConnectionTreeDragAndDropHandler();
            var connectionsRoot = new RootNodeInfo(RootNodeType.Connection);
            var folder = new ContainerInfo { Name = "Prod" };
            var conn = new ConnectionInfo { Name = "db-1" };
            connectionsRoot.AddChild(folder);
            connectionsRoot.AddChild(conn);

            var smartRoot = new SmartGroupRoot();
            var recentGroup = new RecentGroupNode();
            smartRoot.AddChild(recentGroup);

            Assert.That(handler.CanModelDrop(conn, folder, DropTargetLocation.Item), Is.EqualTo(DragDropEffects.Move));
            Assert.That(handler.CanModelDrop(conn, smartRoot, DropTargetLocation.Item), Is.EqualTo(DragDropEffects.None));
            Assert.That(handler.CanModelDrop(conn, recentGroup, DropTargetLocation.Item), Is.EqualTo(DragDropEffects.None));
            Assert.That(handler.CanModelDrop(conn, smartRoot, DropTargetLocation.AboveItem), Is.EqualTo(DragDropEffects.None));
            Assert.That(handler.CanModelDrop(smartRoot, folder, DropTargetLocation.Item), Is.EqualTo(DragDropEffects.None));
        }
    }
}

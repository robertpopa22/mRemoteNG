using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using mRemoteNG.Config.Connections;
using mRemoteNG.Config.Import;
using mRemoteNG.Config.Putty;
using mRemoteNG.Config.Serializers.ConnectionSerializers.Xml;
using mRemoteNG.Connection;
using mRemoteNG.Container;
using mRemoteNG.Security;
using mRemoteNG.Security.SymmetricEncryption;
using mRemoteNG.Tree;
using mRemoteNG.Tree.Root;
using mRemoteNG.Tree.Smart;
using mRemoteNG.UI.Controls;
using mRemoteNG.UI.Controls.ConnectionTree;
using mRemoteNG.UI.Window;
using NSubstitute;
using NUnit.Framework;
using WeifenLuo.WinFormsUI.Docking;

namespace mRemoteNGTests.UI.Controls
{
    [TestFixture]
    public class ConnectionTreeRootSafetyTests
    {
        private static void RunOnStaWithPump(Action action)
        {
            Exception? failure = null;
            Thread thread = new(() =>
            {
                using Form host = new()
                {
                    Width = 600,
                    Height = 400,
                    ShowInTaskbar = false,
                    StartPosition = FormStartPosition.Manual,
                    Location = new System.Drawing.Point(-12000, -12000)
                };
                host.Load += (_, _) =>
                {
                    bool previousReadOnly = mRemoteNG.Properties.OptionsDBsPage.Default.SQLReadOnly;
                    mRemoteNG.Properties.OptionsDBsPage.Default.SQLReadOnly = false;
                    try
                    {
                        action();
                    }
                    catch (Exception ex)
                    {
                        failure = ex;
                    }
                    finally
                    {
                        mRemoteNG.Properties.OptionsDBsPage.Default.SQLReadOnly = previousReadOnly;
                        host.Close();
                    }
                };
                Application.Run(host);
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            if (!thread.Join(TimeSpan.FromSeconds(30)))
            {
                thread.Interrupt();
                Assert.Fail("STA message-pump test timed out after 30 seconds.");
            }

            if (failure != null)
                throw failure;
        }

        [Test]
        public void FindRootConnectionNode_RejectsNonConnectionRootsAndSelectsFirstGenuineConnectionRoot()
        {
            Assert.That(ConnectionTreeModel.FindRootConnectionNode(null), Is.Null);
            Assert.That(ConnectionTreeModel.FindRootConnectionNode([]), Is.Null);

            var smartRoot = new SmartGroupRoot();
            var folderRoot = new ContainerInfo { Name = "RootFolder", IsRoot = true };
            var puttyRoot = new RootPuttySessionsNodeInfo();
            var rawPuttyTypeRoot = new RootNodeInfo(RootNodeType.PuttySessions);

            Assert.That(
                ConnectionTreeModel.FindRootConnectionNode([smartRoot, folderRoot, puttyRoot, rawPuttyTypeRoot]),
                Is.Null);

            var primary = new RootNodeInfo(RootNodeType.Connection) { Name = "Primary" };
            var secondary = new RootNodeInfo(RootNodeType.Connection) { Name = "Secondary" };

            var model = new ConnectionTreeModel();
            model.AddRootNode(puttyRoot);
            model.AddRootNode(smartRoot);
            model.AddRootNode(primary);
            model.AddRootNode(secondary);

            Assert.That(model.GetRootConnectionNode(), Is.SameAs(primary));
            Assert.That(model.GetConnectionRoots(), Is.EqualTo(new[] { primary, secondary }));
            Assert.That(PortScanDestinationResolver.Resolve(smartRoot, primary), Is.SameAs(primary));
        }

        [Test]
        public void DeleteSelectedNode_ProtectsPrimaryRootEvenWhenSmartGroupsPuttyOrAdditionalRootsExist()
        {
            RunOnStaWithPump(() =>
            {
                using Form host = new();
                using ConnectionTree tree = new() { Dock = DockStyle.Fill, MultiSelect = true };
                host.Controls.Add(tree);
                _ = host.Handle;
                _ = tree.Handle;

                var primary = new RootNodeInfo(RootNodeType.Connection) { Name = "Primary" };
                var child = new ConnectionInfo { Name = "Child" };
                primary.AddChild(child);
                var smartRoot = new SmartGroupRoot();
                var puttyRoot = new RootPuttySessionsNodeInfo();

                var model = new ConnectionTreeModel();
                model.AddRootNode(primary);
                model.AddRootNode(smartRoot);
                model.AddRootNode(puttyRoot);
                tree.ConnectionTreeModel = model;
                tree.Expand(primary);
                Application.DoEvents();

                ConnectionContextMenu menu = (ConnectionContextMenu)tree.ContextMenuStrip!;
                tree.SelectObject(primary, true);
                Application.DoEvents();
                menu.ShowHideMenuItems();

                Assert.That(menu.Items["_cMenTreeDelete"]!.Enabled, Is.False);
                Assert.That(menu.Items["_cMenTreeDelete"]!.Available, Is.False);

                tree.DeleteSelectedNode();
                Assert.That(model.RootNodes, Does.Contain(primary));

                // Multi-selection containing primary root + virtual roots + real child deletes only the child.
                tree.SelectedObjects = new object[] { primary, smartRoot, puttyRoot, child };
                Application.DoEvents();
                menu.ShowHideMenuItems();
                Assert.That(menu.Items["_cMenTreeDelete"]!.Enabled, Is.True);

                tree.DeleteSelectedNode();
                Assert.That(model.RootNodes, Is.EquivalentTo(new ContainerInfo[] { primary, smartRoot, puttyRoot }));
                Assert.That(primary.Children, Is.Empty);

                // Adding a second connection root allows deleting the second root, never the primary root.
                var additional = new RootNodeInfo(RootNodeType.Connection) { Name = "Additional" };
                model.AddRootNode(additional);
                Application.DoEvents();

                tree.SelectObject(primary, true);
                Application.DoEvents();
                menu.ShowHideMenuItems();
                Assert.That(menu.Items["_cMenTreeDelete"]!.Enabled, Is.False);

                tree.SelectObject(additional, true);
                Application.DoEvents();
                menu.ShowHideMenuItems();
                Assert.That(menu.Items["_cMenTreeDelete"]!.Enabled, Is.True);
                Assert.That(menu.Items["_cMenTreeDelete"]!.Available, Is.True);

                tree.DeleteSelectedNode();
                Assert.That(model.RootNodes, Does.Not.Contain(additional));
                Assert.That(model.RootNodes, Does.Contain(primary));
            });
        }

        [Test]
        public void ToolbarCommandsTreeOperationsAndPostSetupDelegates_DoNotThrowWithoutConnectionRoot()
        {
            RunOnStaWithPump(() =>
            {
                using ConnectionTreeWindow window = new(new DockContent());
                window.Show();
                Application.DoEvents();

                // Designer initializes an empty ConnectionTreeModel; toolbar buttons must not throw.
                Assert.That(window.ConnectionTree.GetRootConnectionNode(), Is.Null);
                var initialSortImage = window.mMenSort.Image;
                Assert.DoesNotThrow(() => window.mMenViewCollapseAllFolders.PerformClick());
                Assert.DoesNotThrow(() => window.mMenSort.PerformClick());
                Assert.That(window.mMenSort.Image, Is.SameAs(initialSortImage),
                    "Sort button must not flip direction state when there is no connection root to sort");
                Assert.DoesNotThrow(() => window.mMenAddConnection.PerformClick());
                Assert.DoesNotThrow(() => window.mMenAddFolder.PerformClick());

                // Model containing only Smart Groups and PuTTY roots.
                var rootlessModel = new ConnectionTreeModel();
                var smartRoot = new SmartGroupRoot();
                var puttyRoot = new RootPuttySessionsNodeInfo();
                rootlessModel.AddRootNode(smartRoot);
                rootlessModel.AddRootNode(puttyRoot);
                window.ConnectionTree.ConnectionTreeModel = rootlessModel;
                Application.DoEvents();

                Assert.DoesNotThrow(() => window.mMenViewCollapseAllFolders.PerformClick());
                Assert.DoesNotThrow(() => window.mMenSort.PerformClick());
                Assert.DoesNotThrow(() => window.ConnectionTree.SortRecursive(null, ListSortDirection.Ascending));
                Assert.DoesNotThrow(() => window.ConnectionTree.SortSelectedNodesByTagRecursive(ListSortDirection.Ascending));

                // Paste while Smart Groups is selected without a connection root must be a safe no-op.
                var sourceModel = new ConnectionTreeModel();
                var sourceRoot = new RootNodeInfo(RootNodeType.Connection);
                var copiedLeaf = new ConnectionInfo { Name = "Copied" };
                sourceRoot.AddChild(copiedLeaf);
                sourceModel.AddRootNode(sourceRoot);
                window.ConnectionTree.ConnectionTreeModel = sourceModel;
                window.ConnectionTree.SelectObject(copiedLeaf, true);
                window.ConnectionTree.CopySelectedNodes();

                window.ConnectionTree.ConnectionTreeModel = rootlessModel;
                window.ConnectionTree.SelectObject(smartRoot, true);
                Assert.DoesNotThrow(() => window.ConnectionTree.PasteNodes());
                Assert.DoesNotThrow(() => window.ConnectionTree.AddConnection());
                Assert.That(puttyRoot.Children, Is.Empty);
                Assert.That(smartRoot.Children, Is.Empty);

                // Post-setup delegates on a rootless tree.
                var initiator = Substitute.For<IConnectionInitiator>();
                bool quickConnectQueried = false;
                Assert.DoesNotThrow(() => new RootNodeExpander().Execute(window.ConnectionTree));
                Assert.DoesNotThrow(() => new PreviouslyOpenedFolderExpander().Execute(window.ConnectionTree));
                Assert.DoesNotThrow(() => new CommandLineConnectionOpener(initiator, "srv-1", "--connect").Execute(window.ConnectionTree));
                Assert.DoesNotThrow(() => new PreviousSessionOpener(
                    initiator,
                    previousQuickConnectSessionLoader: () =>
                    {
                        quickConnectQueried = true;
                        return [];
                    },
                    layoutRestoredConnectionIdLoader: () => []).Execute(window.ConnectionTree));
                Assert.That(quickConnectQueried, Is.True);

                window.Close();
            });
        }

        [Test]
        public void BindLoadedModel_WithoutStartupActions_DoesNotDuplicateSmartGroupsOrReopenSessions()
        {
            RunOnStaWithPump(() =>
            {
                using ConnectionTreeWindow window = new(new DockContent());
                window.Show();
                Application.DoEvents();

                bool sessionOpenerRan = false;
                var sentinelDelegate = Substitute.For<IConnectionTreeDelegate>();
                sentinelDelegate.When(d => d.Execute(Arg.Any<IConnectionTree>())).Do(_ => sessionOpenerRan = true);
                window.ConnectionTree.PostSetupActions = [sentinelDelegate];

                var model = new ConnectionTreeModel();
                var primary = new RootNodeInfo(RootNodeType.Connection) { Name = "Primary" };
                primary.AddChild(new ConnectionInfo { Name = "srv-1", PleaseConnect = true });
                model.AddRootNode(primary);
                model.AddRootNode(new SmartGroupRoot());

                window.BindLoadedModel(model, runStartupSessionActions: false);

                Assert.That(model.RootNodes.OfType<SmartGroupRoot>().Count(), Is.EqualTo(1));
                Assert.That(sessionOpenerRan, Is.False);
                Assert.That(window.ConnectionTree.PostSetupActions, Contains.Item(sentinelDelegate));
                Assert.That(window.ConnectionTree.GetRootConnectionNode(), Is.SameAs(primary));

                window.Close();
            });
        }

        [Test]
        public void XmlSerializerFactoryAndConnectionsService_UseConnectionRootKeyAndRefuseRootlessSave()
        {
            var crypto = new AeadCryptographyProvider { KeyDerivationIterations = 1000 };
            var puttyRoot = new RootPuttySessionsNodeInfo();
            var protectedRoot = new RootNodeInfo(RootNodeType.Connection) { Name = "VaultRoot" };
            protectedRoot.PasswordString = "custom-master-secret";
            var leaf = new ConnectionInfo { Name = "db-1", Password = "leaf-password" };
            protectedRoot.AddChild(leaf);

            var mixedModel = new ConnectionTreeModel();
            mixedModel.AddRootNode(puttyRoot);
            mixedModel.AddRootNode(protectedRoot);

            var serializer = XmlConnectionSerializerFactory.Build(crypto, mixedModel, new SaveFilter(), useFullEncryption: false);
            string xml = serializer.Serialize(protectedRoot);

            // Must NOT authenticate under the default legacy password that PuTTY root carries.
            var wrongKeyDeserializer = new XmlConnectionsDeserializer("", () => new mRemoteNG.Tools.Optional<System.Security.SecureString>());
            Assert.That(wrongKeyDeserializer.Deserialize(xml, import: true), Is.Null);

            var rightKeyDeserializer = new XmlConnectionsDeserializer("", () =>
                new mRemoteNG.Tools.Optional<System.Security.SecureString>("custom-master-secret".ConvertToSecureString()));
            ConnectionTreeModel? roundTripped = rightKeyDeserializer.Deserialize(xml, import: true);
            Assert.That(roundTripped, Is.Not.Null);
            Assert.That(roundTripped!.GetRootConnectionNode()!.Children.Single().Password, Is.EqualTo("leaf-password"));

            // Rootless model must refuse XML serializer factory and ConnectionsService save without touching existing file.
            var rootless = new ConnectionTreeModel();
            rootless.AddRootNode(new SmartGroupRoot());
            Assert.Throws<InvalidOperationException>(() => XmlConnectionSerializerFactory.Build(crypto, rootless));

            string tempFile = Path.Combine(Path.GetTempPath(), $"mrng-262-{Guid.NewGuid():N}.xml");
            File.WriteAllText(tempFile, "sentinel-content");
            try
            {
                var service = new ConnectionsService(PuttySessionsManager.Instance);
                service.SaveConnections(rootless, useDatabase: false, new SaveFilter(), tempFile, forceSave: true);
                Assert.That(File.ReadAllText(tempFile), Is.EqualTo("sentinel-content"));
                Assert.That(service.HasUnsavedChanges, Is.True);
            }
            finally
            {
                if (File.Exists(tempFile))
                    File.Delete(tempFile);
            }
        }
    }
}

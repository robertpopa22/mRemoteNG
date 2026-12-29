using System;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using BrightIdeasSoftware;
using mRemoteNG.Connection;
using mRemoteNG.Container;
using mRemoteNG.Tools.Clipboard;
using mRemoteNG.Tree;
using mRemoteNG.Tree.Root;
using mRemoteNG.UI.Controls.ConnectionTree;
using NSubstitute;
using NUnit.Framework;

namespace mRemoteNGTests.UI.Controls
{
	public class ConnectionTreeTests
	{
		private static readonly string[] SortedAb = ["a", "b"];
		private static readonly string[] SortedCd = ["c", "d"];
		private static readonly string[] Reordered2143 = ["2", "1", "4", "3"];

        [Test]
        public void AltDoubleClickDoesNotAlsoRunOrdinaryOpenOrRename()
        {
            RunWithMessagePump(tree =>
            {
                var single = Substitute.For<mRemoteNG.Tree.ClickHandlers.ITreeNodeClickHandler<ConnectionInfo>>();
                var doubleClick = Substitute.For<mRemoteNG.Tree.ClickHandlers.ITreeNodeClickHandler<ConnectionInfo>>();
                var windowed = Substitute.For<mRemoteNG.Tree.ClickHandlers.ITreeNodeClickHandler<ConnectionInfo>>();
                tree.SingleClickHandler = single;
                tree.DoubleClickHandler = doubleClick;
                tree.WindowedFullscreenClickHandler = windowed;
                var node = new ConnectionInfo();

                tree.DispatchConnectionClick(node, 1, Keys.Alt);
                tree.DispatchConnectionClick(node, 2, Keys.Alt);

                windowed.Received(1).Execute(node);
                Assert.That(single.ReceivedCalls(), Is.Empty);
                Assert.That(doubleClick.ReceivedCalls(), Is.Empty);

                tree.DispatchConnectionClick(node, 1, Keys.None);
                tree.DispatchConnectionClick(node, 2, Keys.None);
                single.Received(1).Execute(node);
                doubleClick.Received(1).Execute(node);
                windowed.Received(1).Execute(node);
            });
        }

		/// <summary>
		/// Runs the given action on a dedicated STA thread with a WinForms message pump.
		/// Required because ConnectionTree inherits from TreeListView/ObjectListView
		/// which forces native Win32 handle creation in its constructor.
		/// On .NET (Core), this deadlocks without an active message pump on the owning STA thread.
		/// </summary>
		private static void RunWithMessagePump(Action<ConnectionTree> testAction, bool runOnShown = false)
		{
			Exception caught = null;
			var thread = new Thread(() =>
			{
				var form = new Form
				{
					Width = 400, Height = 300,
					ShowInTaskbar = false,
					StartPosition = FormStartPosition.Manual,
					Location = new System.Drawing.Point(-10000, -10000)
				};
				void ExecuteTest(object s, EventArgs e)
				{
					try
					{
						var tree = new ConnectionTree { UseFiltering = true, Dock = DockStyle.Fill };
						form.Controls.Add(tree);
						if (runOnShown)
						{
							form.Activate();
							tree.Focus();
						}
						Application.DoEvents();
						testAction(tree);
					}
					catch (Exception ex)
					{
						caught = ex;
					}
					finally
					{
						form.Close();
					}
				}
				if (runOnShown)
					form.Shown += ExecuteTest;
				else
					form.Load += ExecuteTest;
				Application.Run(form);
			});
			thread.SetApartmentState(ApartmentState.STA);
			thread.Start();
			if (!thread.Join(TimeSpan.FromSeconds(30)))
			{
				thread.Interrupt();
				Assert.Fail("Test timed out after 30 seconds (message pump deadlock)");
			}
			if (caught != null)
				throw caught;
		}

		[Test]
		public void FilteringIsRetainedAndUpdatedWhenNodeDeleted() => RunWithMessagePump(tree =>
		{
			var filter = new ConnectionTreeSearchTextFilter();
			var connectionTreeModel = new ConnectionTreeModel();
			var root = new RootNodeInfo(RootNodeType.Connection);
			var folder1 = new ContainerInfo {Name = "folder1"};
			var folder2 = new ContainerInfo {Name = "folder2"};
			var con1 = new ConnectionInfo {Name = "con1"};
			var con2 = new ConnectionInfo {Name = "con2"};
			var conDontShow = new ConnectionInfo {Name = "dontshowme" };
			root.AddChildRange(new []{folder1, folder2});
			folder1.AddChildRange(new []{con1, conDontShow});
			folder2.AddChild(con2);
			connectionTreeModel.AddRootNode(root);

			tree.ConnectionTreeModel = connectionTreeModel;
			Application.DoEvents();
			tree.ExpandAll();
			Application.DoEvents();

			filter.FilterText = "con";
			tree.ModelFilter = filter;
			Application.DoEvents();

			ConnectionTreeModel.DeleteNode(con1);
			Application.DoEvents();

			Assert.That(tree.IsFiltering, Is.True);
			Assert.That(tree.FilteredObjects, Does.Not.Contain(con1));
			Assert.That(tree.FilteredObjects, Does.Not.Contain(conDontShow));
			Assert.That(tree.FilteredObjects, Does.Contain(con2));
		});

		[Test]
		public void CannotAddConnectionToPuttySessionNode() => RunWithMessagePump(tree =>
		{
			var connectionTreeModel = new ConnectionTreeModel();
			var root = new RootNodeInfo(RootNodeType.Connection);
			var puttyRoot = new RootNodeInfo(RootNodeType.PuttySessions);
			connectionTreeModel.AddRootNode(root);
			connectionTreeModel.AddRootNode(puttyRoot);

			tree.ConnectionTreeModel = connectionTreeModel;
			Application.DoEvents();
			tree.ExpandAll();
			Application.DoEvents();

			tree.SelectedObject = puttyRoot;
			tree.AddConnection();

			Assert.That(puttyRoot.Children, Is.Empty);
		});

		[Test]
		public void CannotAddFolderToPuttySessionNode() => RunWithMessagePump(tree =>
		{
			var connectionTreeModel = new ConnectionTreeModel();
			var root = new RootNodeInfo(RootNodeType.Connection);
			var puttyRoot = new RootNodeInfo(RootNodeType.PuttySessions);
			connectionTreeModel.AddRootNode(root);
			connectionTreeModel.AddRootNode(puttyRoot);

			tree.ConnectionTreeModel = connectionTreeModel;
			Application.DoEvents();
			tree.ExpandAll();
			Application.DoEvents();

			tree.SelectedObject = puttyRoot;
			tree.AddFolder();

			Assert.That(puttyRoot.Children, Is.Empty);
		});

		[Test]
		public void CannotDuplicateRootConnectionNode() => RunWithMessagePump(tree =>
		{
			var connectionTreeModel = new ConnectionTreeModel();
			var root = new RootNodeInfo(RootNodeType.Connection);
			connectionTreeModel.AddRootNode(root);
			tree.ConnectionTreeModel = connectionTreeModel;
			Application.DoEvents();
			tree.ExpandAll();
			Application.DoEvents();

			tree.SelectedObject = root;
			tree.DuplicateSelectedNode();

			Assert.That(connectionTreeModel.RootNodes, Has.One.Items);
		});

		[Test]
		public void CanDuplicateConnectionNode() => RunWithMessagePump(tree =>
		{
			var connectionTreeModel = new ConnectionTreeModel();
			var root = new RootNodeInfo(RootNodeType.Connection);
			var con1 = new ConnectionInfo();
			root.AddChild(con1);
			connectionTreeModel.AddRootNode(root);
			tree.ConnectionTreeModel = connectionTreeModel;
			Application.DoEvents();
			tree.ExpandAll();
			Application.DoEvents();

			tree.SelectedObject = con1;
			tree.DuplicateSelectedNode();

			Assert.That(root.Children, Has.Exactly(2).Items);
		});

		[Test]
		public void CanCreateLinkedConnectionNode() => RunWithMessagePump(tree =>
		{
			var connectionTreeModel = new ConnectionTreeModel();
			var root = new RootNodeInfo(RootNodeType.Connection);
			var sourceNode = new ConnectionInfo { Hostname = "source-host" };
			root.AddChild(sourceNode);
			connectionTreeModel.AddRootNode(root);
			tree.ConnectionTreeModel = connectionTreeModel;
			Application.DoEvents();
			tree.ExpandAll();
			Application.DoEvents();

			tree.SelectedObject = sourceNode;
			tree.CreateLinkToSelectedNode();

			Assert.That(root.Children, Has.Exactly(2).Items);
			var linkedNode = root.Children[1];
			Assert.That(linkedNode.LinkedConnectionId, Is.EqualTo(sourceNode.ConstantID));
		});

		[Test]
		public void CannotDuplicateRootPuttyNode() => RunWithMessagePump(tree =>
		{
			var connectionTreeModel = new ConnectionTreeModel();
			var puttyRoot = new RootNodeInfo(RootNodeType.PuttySessions);
			connectionTreeModel.AddRootNode(puttyRoot);
			tree.ConnectionTreeModel = connectionTreeModel;
			Application.DoEvents();
			tree.ExpandAll();
			Application.DoEvents();

			tree.SelectedObject = puttyRoot;
			tree.DuplicateSelectedNode();

			Assert.That(connectionTreeModel.RootNodes, Has.One.Items);
		});

		[Test]
		public void CannotDuplicatePuttyConnectionNode() => RunWithMessagePump(tree =>
		{
			var connectionTreeModel = new ConnectionTreeModel();
			var puttyRoot = new RootNodeInfo(RootNodeType.PuttySessions);
			var puttyConnection = new PuttySessionInfo();
			puttyRoot.AddChild(puttyConnection);
			connectionTreeModel.AddRootNode(puttyRoot);
			tree.ConnectionTreeModel = connectionTreeModel;
			Application.DoEvents();
			tree.ExpandAll();
			Application.DoEvents();

			tree.SelectedObject = puttyConnection;
			tree.DuplicateSelectedNode();

			Assert.That(puttyRoot.Children, Has.One.Items);
		});

		[Test]
		public void DuplicatingWithNoNodeSelectedDoesNothing() => RunWithMessagePump(tree =>
		{
			var connectionTreeModel = new ConnectionTreeModel();
			var puttyRoot = new RootNodeInfo(RootNodeType.PuttySessions);
			connectionTreeModel.AddRootNode(puttyRoot);
			tree.ConnectionTreeModel = connectionTreeModel;
			Application.DoEvents();
			tree.ExpandAll();
			Application.DoEvents();

			tree.SelectedObject = null;
			tree.DuplicateSelectedNode();

			Assert.That(connectionTreeModel.RootNodes, Has.One.Items);
		});

		[Test]
		public void CanDuplicateMultipleSelectedNodes() => RunWithMessagePump(tree =>
		{
			var connectionTreeModel = new ConnectionTreeModel();
			var root = new RootNodeInfo(RootNodeType.Connection);
			var con1 = new ConnectionInfo { Name = "con1" };
			var con2 = new ConnectionInfo { Name = "con2" };
			root.AddChildRange(new[] { con1, con2 });
			connectionTreeModel.AddRootNode(root);
			tree.ConnectionTreeModel = connectionTreeModel;
			Application.DoEvents();
			tree.ExpandAll();
			Application.DoEvents();

			tree.MultiSelect = true;
			tree.SelectedObjects = new object[] { con1, con2 };
			Application.DoEvents();
			tree.DuplicateSelectedNode();

			Assert.That(root.Children, Has.Exactly(4).Items);
			Assert.That(root.Children[0], Is.SameAs(con1));
			Assert.That(root.Children[2], Is.SameAs(con2));
			Assert.That(root.Children[1], Is.Not.SameAs(con1));
			Assert.That(root.Children[3], Is.Not.SameAs(con2));
		});

		[Test]
		public void EnterOnAMultiSelectionNamesEverySelectedConnection() => RunWithMessagePump(tree =>
		{
			var connectionTreeModel = new ConnectionTreeModel();
			var root = new RootNodeInfo(RootNodeType.Connection);
			var con1 = new ConnectionInfo { Name = "con1" };
			var con2 = new ConnectionInfo { Name = "con2" };
			root.AddChildRange(new[] { con1, con2 });
			connectionTreeModel.AddRootNode(root);
			tree.ConnectionTreeModel = connectionTreeModel;
			Application.DoEvents();
			tree.ExpandAll();
			Application.DoEvents();

			tree.MultiSelect = true;
			tree.SelectedObjects = new object[] { con1, con2 };
			Application.DoEvents();

			Assert.That(tree.NodesToOpenOnEnter(), Is.EquivalentTo(new[] { con1, con2 }));
		});

		[Test]
		public void CanDeleteMultipleSelectedNodes() => RunWithMessagePump(tree =>
		{
			var connectionTreeModel = new ConnectionTreeModel();
			var root = new RootNodeInfo(RootNodeType.Connection);
			var con1 = new ConnectionInfo { Name = "con1" };
			var con2 = new ConnectionInfo { Name = "con2" };
			var con3 = new ConnectionInfo { Name = "con3" };
			root.AddChildRange(new[] { con1, con2, con3 });
			connectionTreeModel.AddRootNode(root);
			tree.ConnectionTreeModel = connectionTreeModel;
			Application.DoEvents();
			tree.ExpandAll();
			Application.DoEvents();

			tree.MultiSelect = true;
			tree.SelectedObjects = new object[] { con1, con2 };
			Application.DoEvents();
			tree.DeleteSelectedNode();

			Assert.That(root.Children, Has.Exactly(1).Items);
			Assert.That(root.Children.Single(), Is.SameAs(con3));
		});

		[Test]
		public void SortSelectedNodesRecursiveSortsAllSelectedParents() => RunWithMessagePump(tree =>
		{
			var connectionTreeModel = new ConnectionTreeModel();
			var root = new RootNodeInfo(RootNodeType.Connection);
			var folder1 = new ContainerInfo { Name = "folder1" };
			var folder2 = new ContainerInfo { Name = "folder2" };
			var b = new ConnectionInfo { Name = "b" };
			var a = new ConnectionInfo { Name = "a" };
			var d = new ConnectionInfo { Name = "d" };
			var c = new ConnectionInfo { Name = "c" };
			folder1.AddChildRange(new[] { b, a });
			folder2.AddChildRange(new[] { d, c });
			root.AddChildRange(new ConnectionInfo[] { folder1, folder2 });
			connectionTreeModel.AddRootNode(root);
			tree.ConnectionTreeModel = connectionTreeModel;
			Application.DoEvents();
			tree.ExpandAll();
			Application.DoEvents();

			tree.MultiSelect = true;
			tree.SelectedObjects = new object[] { b, d };
			Application.DoEvents();
			tree.SortSelectedNodesRecursive(ListSortDirection.Ascending);

			Assert.That(folder1.Children.Select(node => node.Name), Is.EqualTo(SortedAb));
			Assert.That(folder2.Children.Select(node => node.Name), Is.EqualTo(SortedCd));
		});

		[Test]
		public void MoveSelectedNodesUpMovesAllSelectedNodes() => RunWithMessagePump(tree =>
		{
			var connectionTreeModel = new ConnectionTreeModel();
			var root = new RootNodeInfo(RootNodeType.Connection);
			var con1 = new ConnectionInfo { Name = "1" };
			var con2 = new ConnectionInfo { Name = "2" };
			var con3 = new ConnectionInfo { Name = "3" };
			var con4 = new ConnectionInfo { Name = "4" };
			root.AddChildRange(new[] { con1, con2, con3, con4 });
			connectionTreeModel.AddRootNode(root);
			tree.ConnectionTreeModel = connectionTreeModel;
			Application.DoEvents();
			tree.ExpandAll();
			Application.DoEvents();

			tree.MultiSelect = true;
			tree.SelectedObjects = new object[] { con2, con4 };
			Application.DoEvents();
			tree.MoveSelectedNodesUp();

			Assert.That(root.Children.Select(node => node.Name), Is.EqualTo(Reordered2143));
		});

		[Test]
		public void MoveSelectedNodesDownMovesAllSelectedNodes() => RunWithMessagePump(tree =>
		{
			var connectionTreeModel = new ConnectionTreeModel();
			var root = new RootNodeInfo(RootNodeType.Connection);
			var con1 = new ConnectionInfo { Name = "1" };
			var con2 = new ConnectionInfo { Name = "2" };
			var con3 = new ConnectionInfo { Name = "3" };
			var con4 = new ConnectionInfo { Name = "4" };
			root.AddChildRange(new[] { con1, con2, con3, con4 });
			connectionTreeModel.AddRootNode(root);
			tree.ConnectionTreeModel = connectionTreeModel;
			Application.DoEvents();
			tree.ExpandAll();
			Application.DoEvents();

			tree.MultiSelect = true;
			tree.SelectedObjects = new object[] { con1, con3 };
			Application.DoEvents();
			tree.MoveSelectedNodesDown();

			Assert.That(root.Children.Select(node => node.Name), Is.EqualTo(Reordered2143));
		});

		[Test]
		public void ExpandingAllItemsUpdatesColumnWidthAppropriately() => RunWithMessagePump(tree =>
		{
			var connectionTreeModel = new ConnectionTreeModel();
			var root = new RootNodeInfo(RootNodeType.Connection);
			connectionTreeModel.AddRootNode(root);
			ContainerInfo parent = root;
			foreach (var i in Enumerable.Repeat("", 8))
			{
				var newContainer = new ContainerInfo {IsExpanded = false};
				parent.AddChild(newContainer);
				parent = newContainer;
			}

			tree.ConnectionTreeModel = connectionTreeModel;
			Application.DoEvents();

			var widthBefore = tree.Columns[0].Width;
			tree.ExpandAll();
			Application.DoEvents();
			var widthAfter = tree.Columns[0].Width;

			Assert.That(widthAfter, Is.GreaterThan(widthBefore));
		});

		[Test]
		public void RenamingNodeWithNothingSelectedDoesNothing() => RunWithMessagePump(tree =>
		{
			var connectionTreeModel = new ConnectionTreeModel();
			var root = new RootNodeInfo(RootNodeType.Connection);
			connectionTreeModel.AddRootNode(root);

			tree.ConnectionTreeModel = connectionTreeModel;
			Application.DoEvents();
			tree.ExpandAll();
			Application.DoEvents();
			tree.SelectedObject = null;

			Assert.DoesNotThrow(() => tree.RenameSelectedNode());
		});

		[Test]
		public void CopyHostnameCopiesTheHostnameOfTheSelectedConnection() => RunWithMessagePump(tree =>
		{
			var connectionTreeModel = new ConnectionTreeModel();
			var root = new RootNodeInfo(RootNodeType.Connection);
			var con1 = new ConnectionInfo {Hostname = "MyHost"};
			root.AddChild(con1);
			connectionTreeModel.AddRootNode(root);

			tree.ConnectionTreeModel = connectionTreeModel;
			Application.DoEvents();
			tree.ExpandAll();
			Application.DoEvents();
			tree.SelectedObject = con1;

			var clipboard = Substitute.For<IClipboard>();
			tree.CopyHostnameSelectedNode(clipboard);
			clipboard.Received(1).SetText(con1.Hostname);
		});

		[Test]
		public void CopyHostnameCopiesTheNodeNameOfTheSelectedContainer() => RunWithMessagePump(tree =>
		{
			var connectionTreeModel = new ConnectionTreeModel();
			var root = new RootNodeInfo(RootNodeType.Connection);
			var container = new ContainerInfo { Name = "MyFolder" };
			root.AddChild(container);
			connectionTreeModel.AddRootNode(root);

			tree.ConnectionTreeModel = connectionTreeModel;
			Application.DoEvents();
			tree.ExpandAll();
			Application.DoEvents();
			tree.SelectedObject = container;

			var clipboard = Substitute.For<IClipboard>();
			tree.CopyHostnameSelectedNode(clipboard);
			clipboard.Received(1).SetText(container.Name);
		});

		[Test]
		public void CopyHostnameDoesNotCopyAnythingIfNoNodeSelected() => RunWithMessagePump(tree =>
		{
			var connectionTreeModel = new ConnectionTreeModel();
			var root = new RootNodeInfo(RootNodeType.Connection);
			var con1 = new ConnectionInfo { Hostname = "MyHost" };
			root.AddChild(con1);
			connectionTreeModel.AddRootNode(root);

			tree.ConnectionTreeModel = connectionTreeModel;
			Application.DoEvents();
			tree.ExpandAll();
			Application.DoEvents();
			tree.SelectedObject = null;

			var clipboard = Substitute.For<IClipboard>();
			tree.CopyHostnameSelectedNode(clipboard);
			clipboard.DidNotReceiveWithAnyArgs().SetText("");
		});

		[Test]
		public void CopyHostnameDoesNotCopyAnythingIfHostnameOfSelectedConnectionIsEmpty() => RunWithMessagePump(tree =>
		{
			var connectionTreeModel = new ConnectionTreeModel();
			var root = new RootNodeInfo(RootNodeType.Connection);
			var con1 = new ConnectionInfo { Hostname = string.Empty };
			root.AddChild(con1);
			connectionTreeModel.AddRootNode(root);

			tree.ConnectionTreeModel = connectionTreeModel;
			Application.DoEvents();
			tree.ExpandAll();
			Application.DoEvents();
			tree.SelectedObject = con1;

			var clipboard = Substitute.For<IClipboard>();
			tree.CopyHostnameSelectedNode(clipboard);
			clipboard.DidNotReceiveWithAnyArgs().SetText("");
		});

		[Test]
		public void CopyHostnameDoesNotCopyAnythingIfNameOfSelectedContainerIsEmpty() => RunWithMessagePump(tree =>
		{
			var connectionTreeModel = new ConnectionTreeModel();
			var root = new RootNodeInfo(RootNodeType.Connection);
			var con1 = new ContainerInfo { Name = string.Empty};
			root.AddChild(con1);
			connectionTreeModel.AddRootNode(root);

			tree.ConnectionTreeModel = connectionTreeModel;
			Application.DoEvents();
			tree.ExpandAll();
			Application.DoEvents();
			tree.SelectedObject = con1;

			var clipboard = Substitute.For<IClipboard>();
			tree.CopyHostnameSelectedNode(clipboard);
			clipboard.DidNotReceiveWithAnyArgs().SetText("");
		});

		private static void InvokeProtected(object target, string methodName, params object[] args)
		{
			Type[] parameterTypes = args.Select(arg => arg.GetType()).ToArray();
			MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic, null, parameterTypes, null);
			Assert.That(method, Is.Not.Null, $"Expected method {methodName}");
			method.Invoke(target, args);
		}

		private static System.Drawing.Point GetItemClickPoint(OLVListItem item)
		{
			int x = item.Bounds.Left + Math.Max(1, Math.Min(20, item.Bounds.Width / 2));
			int y = item.Bounds.Top + Math.Max(1, item.Bounds.Height / 2);
			return new System.Drawing.Point(x, y);
		}

		private static void BeginLabelEditDirect(ConnectionTree tree, int itemIndex)
		{
			FieldInfo allowEditField = typeof(ConnectionTree).GetField("_allowEdit", BindingFlags.Instance | BindingFlags.NonPublic);
			Assert.That(allowEditField, Is.Not.Null);
			allowEditField.SetValue(tree, true);
			InvokeProtected(tree, "OnBeforeLabelEdit", new LabelEditEventArgs(itemIndex));
		}

		private static void AssertNodeInEditMode(ConnectionTree tree, ConnectionInfo expectedNode)
		{
			FieldInfo nodeInEditModeField = typeof(ConnectionTree).GetField("_nodeInEditMode", BindingFlags.Instance | BindingFlags.NonPublic);
			FieldInfo editingNodeField = typeof(ConnectionTree).GetField("_editingNode", BindingFlags.Instance | BindingFlags.NonPublic);
			Assert.That(nodeInEditModeField, Is.Not.Null);
			Assert.That(editingNodeField, Is.Not.Null);
			Assert.That((bool)nodeInEditModeField.GetValue(tree), Is.True, "Expected inline label edit mode to be active.");
			Assert.That(editingNodeField.GetValue(tree), Is.SameAs(expectedNode));
		}

		[Test]
		public void AddingConnectionAfterRightClickingSelectedFolderKeepsNewNodeSelectedAndRenamesIt() => RunWithMessagePump(tree =>
		{
			tree.LabelEdit = true;
			var connectionTreeModel = new ConnectionTreeModel();
			var root = new RootNodeInfo(RootNodeType.Connection);
			var folder = new ContainerInfo { Name = "test (1)" };
			root.AddChild(folder);
			connectionTreeModel.AddRootNode(root);

			tree.ConnectionTreeModel = connectionTreeModel;
			Application.DoEvents();
			tree.ExpandAll();
			Application.DoEvents();

			tree.SelectedObject = folder;
			Application.DoEvents();
			Application.RaiseIdle(EventArgs.Empty);

			OLVListItem folderItem = tree.ModelToItem(folder);
			Assert.That(folderItem, Is.Not.Null);
			System.Drawing.Point clickPoint = GetItemClickPoint(folderItem);

			// Simulate right-clicking the already-selected folder before choosing New -> New Connection
			InvokeProtected(tree, "OnMouseDown", new MouseEventArgs(MouseButtons.Right, 1, clickPoint.X, clickPoint.Y, 0));
			InvokeProtected(tree, "OnMouseUp", new MouseEventArgs(MouseButtons.Right, 1, clickPoint.X, clickPoint.Y, 0));

			tree.AddConnection();
			Application.DoEvents();
			Application.RaiseIdle(EventArgs.Empty);

			ConnectionInfo newConnection = folder.Children.Single();
			Assert.That(tree.SelectedNode, Is.SameAs(newConnection));
			AssertNodeInEditMode(tree, newConnection);

			OLVListItem newItem = tree.ModelToItem(newConnection);
			Assert.That(newItem, Is.Not.Null);
			InvokeProtected(tree, "OnAfterLabelEdit", new LabelEditEventArgs(newItem.Index, "My Server"));

			Assert.That(newConnection.Name, Is.EqualTo("My Server"));
			Assert.That(folder.Name, Is.EqualTo("test (1)"));
		}, runOnShown: true);

		[Test]
		public void AddingFolderAfterRightClickingSelectedConnectionKeepsNewFolderSelectedAndRenamesIt() => RunWithMessagePump(tree =>
		{
			tree.LabelEdit = true;
			var connectionTreeModel = new ConnectionTreeModel();
			var root = new RootNodeInfo(RootNodeType.Connection);
			var folder = new ContainerInfo { Name = "ParentFolder" };
			var existingCon = new ConnectionInfo { Name = "ExistingCon" };
			folder.AddChild(existingCon);
			root.AddChild(folder);
			connectionTreeModel.AddRootNode(root);

			tree.ConnectionTreeModel = connectionTreeModel;
			Application.DoEvents();
			tree.ExpandAll();
			Application.DoEvents();

			tree.SelectedObject = existingCon;
			Application.DoEvents();
			Application.RaiseIdle(EventArgs.Empty);

			OLVListItem conItem = tree.ModelToItem(existingCon);
			Assert.That(conItem, Is.Not.Null);
			System.Drawing.Point clickPoint = GetItemClickPoint(conItem);

			InvokeProtected(tree, "OnMouseDown", new MouseEventArgs(MouseButtons.Right, 1, clickPoint.X, clickPoint.Y, 0));
			InvokeProtected(tree, "OnMouseUp", new MouseEventArgs(MouseButtons.Right, 1, clickPoint.X, clickPoint.Y, 0));

			tree.AddFolder();
			Application.DoEvents();
			Application.RaiseIdle(EventArgs.Empty);

			ContainerInfo newFolder = folder.Children.OfType<ContainerInfo>().Single();
			Assert.That(tree.SelectedNode, Is.SameAs(newFolder));
			AssertNodeInEditMode(tree, newFolder);

			OLVListItem newItem = tree.ModelToItem(newFolder);
			Assert.That(newItem, Is.Not.Null);
			InvokeProtected(tree, "OnAfterLabelEdit", new LabelEditEventArgs(newItem.Index, "SubFolder"));

			Assert.That(newFolder.Name, Is.EqualTo("SubFolder"));
			Assert.That(existingCon.Name, Is.EqualTo("ExistingCon"));
			Assert.That(folder.Name, Is.EqualTo("ParentFolder"));
		}, runOnShown: true);

		[Test]
		public void AfterLabelEditRenamesEditedNodeEvenIfSelectionChangesBeforeCommit() => RunWithMessagePump(tree =>
		{
			var connectionTreeModel = new ConnectionTreeModel();
			var root = new RootNodeInfo(RootNodeType.Connection);
			var folder = new ContainerInfo { Name = "FolderA" };
			var con = new ConnectionInfo { Name = "New Connection" };
			folder.AddChild(con);
			root.AddChild(folder);
			connectionTreeModel.AddRootNode(root);

			tree.ConnectionTreeModel = connectionTreeModel;
			Application.DoEvents();
			tree.ExpandAll();
			Application.DoEvents();

			tree.SelectedObject = con;
			Application.DoEvents();
			Application.RaiseIdle(EventArgs.Empty);

			OLVListItem conItem = tree.ModelToItem(con);
			Assert.That(conItem, Is.Not.Null);
			BeginLabelEditDirect(tree, conItem.Index);

			// Selection moves back to the parent folder before the edit commits
			tree.SelectedObject = folder;
			Application.DoEvents();
			Application.RaiseIdle(EventArgs.Empty);

			InvokeProtected(tree, "OnAfterLabelEdit", new LabelEditEventArgs(conItem.Index, "Renamed Connection"));

			Assert.That(con.Name, Is.EqualTo("Renamed Connection"));
			Assert.That(folder.Name, Is.EqualTo("FolderA"));
		});

		[Test]
		public void ClickingAlreadySelectedNodeDoesNotRevertSubsequentClickToPreviousNode() => RunWithMessagePump(tree =>
		{
			var connectionTreeModel = new ConnectionTreeModel();
			var root = new RootNodeInfo(RootNodeType.Connection);
			var con1 = new ConnectionInfo { Name = "Con1" };
			var con2 = new ConnectionInfo { Name = "Con2" };
			root.AddChildRange(new[] { con1, con2 });
			connectionTreeModel.AddRootNode(root);

			tree.ConnectionTreeModel = connectionTreeModel;
			Application.DoEvents();
			tree.ExpandAll();
			Application.DoEvents();

			tree.SelectedObject = con1;
			Application.DoEvents();
			Application.RaiseIdle(EventArgs.Empty);

			OLVListItem item1 = tree.ModelToItem(con1);
			OLVListItem item2 = tree.ModelToItem(con2);
			Assert.That(item1, Is.Not.Null);
			Assert.That(item2, Is.Not.Null);
			System.Drawing.Point point1 = GetItemClickPoint(item1);
			System.Drawing.Point point2 = GetItemClickPoint(item2);

			// Click already-selected con1 (no SelectionChanged fires)
			InvokeProtected(tree, "OnMouseDown", new MouseEventArgs(MouseButtons.Left, 1, point1.X, point1.Y, 0));
			InvokeProtected(tree, "OnMouseUp", new MouseEventArgs(MouseButtons.Left, 1, point1.X, point1.Y, 0));

			// Now click con2 and select it
			InvokeProtected(tree, "OnMouseDown", new MouseEventArgs(MouseButtons.Left, 1, point2.X, point2.Y, 0));
			tree.SelectedIndices.Clear();
			tree.SelectedIndices.Add(item2.Index);
			Application.DoEvents();
			Application.RaiseIdle(EventArgs.Empty);

			Assert.That(tree.SelectedNode, Is.SameAs(con2));
		});
	}
}

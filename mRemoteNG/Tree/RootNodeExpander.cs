using mRemoteNG.UI.Controls.ConnectionTree;


namespace mRemoteNG.Tree
{
    public class RootNodeExpander : IConnectionTreeDelegate
    {
        public void Execute(IConnectionTree connectionTree)
        {
            if (connectionTree.GetRootConnectionNode() is { } rootConnectionNode)
                connectionTree.InvokeExpand(rootConnectionNode);
        }
    }
}
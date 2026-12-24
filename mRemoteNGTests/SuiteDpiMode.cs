using System;
using System.Windows.Forms;

namespace mRemoteNGTests;

internal static class SuiteDpiMode
{
    internal static void UsePerMonitorDpi()
    {
        try
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        }
        catch (InvalidOperationException)
        {
            // A window already exists. The arrow test still sets the thread context.
        }
    }
}

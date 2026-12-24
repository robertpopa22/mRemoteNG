using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using mRemoteNG.Config.Settings;
using NUnit.Framework;

namespace mRemoteNGTests.Config.Settings;

[NonParallelizable]
[Apartment(ApartmentState.STA)]
public class ToolbarLocationTests
{
    [Test]
    public void ATemporaryRowSplitDoesNotOverwriteTheUsersToolbarPositions()
    {
        using var quick = new Control { Location = new Point(5, 42) };
        using var menu = new MenuStrip { Location = new Point(3, 5) };
        var settings = mRemoteNG.Properties.Settings.Default;
        var previous = (settings.MainMenuLocation, settings.QuickyTBLocation);
        try
        {
            var shared = (Menu: new Point(5, 5), QuickConnect: new Point(400, 5));
            SettingsSaver.SaveMenuAndQuickConnectLocations(quick, menu, shared);
            Assert.That(settings.MainMenuLocation, Is.EqualTo(shared.Menu));
            Assert.That(settings.QuickyTBLocation, Is.EqualTo(shared.QuickConnect));

            SettingsSaver.SaveMenuAndQuickConnectLocations(quick, menu, null);
            Assert.That(settings.MainMenuLocation, Is.EqualTo(menu.Location));
            Assert.That(settings.QuickyTBLocation, Is.EqualTo(quick.Location));
        }
        finally
        {
            (settings.MainMenuLocation, settings.QuickyTBLocation) = previous;
        }
    }
}

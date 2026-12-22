using System.Threading;
using mRemoteNG.Connection.Protocol;
using mRemoteNG.Connection.Protocol.VNC;
using NUnit.Framework;

namespace mRemoteNGTests.UI.Window.ConfigWindowTests
{
    [Apartment(ApartmentState.STA)]
    public class ConfigWindowVncSpecialTests : ConfigWindowSpecialTestsBase
    {
        protected override ProtocolType Protocol => ProtocolType.VNC;

        [Test]
        public void UserDomainPropertiesShown_WhenAuthModeIsWindows()
        {
            ConnectionInfo.VNCAuthMode = ProtocolVNC.AuthMode.AuthWin;
            ExpectedPropertyList.AddRange(new []
            {
                nameof(mRemoteNG.Connection.ConnectionInfo.Username),
                nameof(mRemoteNG.Connection.ConnectionInfo.Domain),
            });

            RunVerification();
        }

        [Test]
        public void UserDomainPropertiesHidden_WhenAuthModeIsVnc()
        {
            ConnectionInfo.VNCAuthMode = ProtocolVNC.AuthMode.AuthVNC;
            RunVerification();
        }

        [Test]
        public void VncAuthModeAndUserDomainHidden_WhenProtocolIsArdEvenIfAuthWinSet()
        {
            ConnectionInfo.Protocol = ProtocolType.ARD;
            ConnectionInfo.VNCAuthMode = ProtocolVNC.AuthMode.AuthWin;

            ConfigWindow.SelectedTreeNode = ConnectionInfo;
            var visible = ConfigWindow.VisibleObjectProperties;

            Assert.That(visible, Does.Not.Contain(nameof(mRemoteNG.Connection.ConnectionInfo.VNCAuthMode)));
            Assert.That(visible, Does.Not.Contain(nameof(mRemoteNG.Connection.ConnectionInfo.Username)));
            Assert.That(visible, Does.Not.Contain(nameof(mRemoteNG.Connection.ConnectionInfo.Domain)));
        }

        [TestCase(ProtocolVNC.ProxyType.ProxyHTTP)]
        [TestCase(ProtocolVNC.ProxyType.ProxySocks4)]
        [TestCase(ProtocolVNC.ProxyType.ProxySocks5)]
        [TestCase(ProtocolVNC.ProxyType.ProxyUltra)]
        public void ProxyPropertiesShown_WhenProxyModeIsNotNone(ProtocolVNC.ProxyType proxyType)
        {
            ConnectionInfo.VNCProxyType = proxyType;
            ExpectedPropertyList.AddRange(new[]
            {
                nameof(ConnectionInfo.VNCProxyIP),
                nameof(ConnectionInfo.VNCProxyPort),
                nameof(ConnectionInfo.VNCProxyUsername),
                nameof(ConnectionInfo.VNCProxyPassword),
            });
        }
    }
}

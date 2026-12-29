using System;
using System.Threading;
using System.Windows.Forms;
using mRemoteNG.App;
using mRemoteNG.Tools;
using NUnit.Framework;

namespace mRemoteNGTests.Tools
{
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    public class WindowMenuTests
    {
        [Test]
        public void ResetReacquiresTheMenuAndDisposalLeavesItWithTheWindow()
        {
            using var form = new Form();
            var menu = new WindowMenu(form.Handle);
            menu.Reset();
            var handle = NativeMethods.GetSystemMenu(form.Handle, false);
            Assert.That(handle, Is.Not.EqualTo(IntPtr.Zero));
            Assert.That(menu.SystemMenuHandle, Is.EqualTo(handle));

            menu.Dispose();
            Assert.That(menu.SystemMenuHandle, Is.EqualTo(IntPtr.Zero));
            Assert.That(NativeMethods.GetSystemMenu(form.Handle, false), Is.EqualTo(handle));
            Assert.Throws<ObjectDisposedException>(menu.Reset);
        }
    }
}

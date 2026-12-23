using System.Drawing;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace mRemoteNG.Resources
{
    [SupportedOSPlatform("windows")]
    static class ImageConverter
    {
        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(System.IntPtr icon);

        internal static Icon GetImageAsIcon(Bitmap bitmap)
        {
            var handle = bitmap.GetHicon();
            try
            {
                using var borrowed = Icon.FromHandle(handle);
                return (Icon)borrowed.Clone();
            }
            finally
            {
                _ = DestroyIcon(handle);
            }
        }
    }
}

using System;
using System.Drawing;
using System.Runtime.Versioning;
using System.Windows.Forms;
using mRemoteNG.App;
using mRemoteNG.Connection;
using mRemoteNG.Container;
using mRemoteNG.Properties;
using mRemoteNG.Themes;
using mRemoteNG.Tree.Root;

namespace mRemoteNG.UI
{
    [SupportedOSPlatform("windows")]
    public class StatusImageList : IDisposable
    {
        public ImageList ImageList { get; }
        private int _iconRevision = ThemeResourceManager.Revision;

        public StatusImageList()
        {
            DisplayProperties display = new();

            ImageList = new ImageList
            {
                ColorDepth = ColorDepth.Depth32Bit,
                ImageSize = new Size((int)Math.Round(16 * display.ResolutionScalingFactor.Width), (int)Math.Round(16 * display.ResolutionScalingFactor.Height)),
                TransparentColor = Color.Transparent
            };

            FillImageList(ImageList);
        }

        public object ImageGetter(object rowObject)
        {
            return GetKey(rowObject as ConnectionInfo);
        }

        public Image? GetImage(ConnectionInfo connectionInfo)
        {
            string key = GetKey(connectionInfo);
            return ImageList.Images.ContainsKey(key)
                ? ImageList.Images[key]
                : null;
        }

        public string GetKey(ConnectionInfo? connectionInfo)
        {
            RefreshTheme();
            if (connectionInfo == null) return "";
            if (connectionInfo is RootPuttySessionsNodeInfo) return "PuttySessions";
            if (connectionInfo is RootNodeInfo) return "Root";
            if (connectionInfo is ContainerInfo) return "Folder";

            return GetConnectionIcon(connectionInfo);
        }

        internal void RefreshTheme()
        {
            if (_iconRevision == ThemeResourceManager.Revision) return;
            _iconRevision = ThemeResourceManager.Revision;
            var images = ImageList.Images;
            var keys = images.Keys;
            for (int i = 0; i < images.Count; i++)
            {
                var key = keys[i];
                if (key == "Root") images[i] = Properties.Resources.ASPWebSite_16x;
                else if (key == "Folder") images[i] = Properties.Resources.FolderClosed_16x;
                else if (key?.EndsWith("_Replace", StringComparison.Ordinal) == true)
                    images[i] = Properties.Resources.Run_16x;
            }
        }

        private static string BuildConnectionIconName(string icon, bool connected, bool isTemplate = false, HostReachabilityStatus? reachability = null)
        {
            string status = connected ? "Play" : isTemplate ? "Template" : "Default";
            string reachSuffix = reachability switch
            {
                HostReachabilityStatus.Reachable => "_On",
                HostReachabilityStatus.Unreachable => "_Off",
                HostReachabilityStatus.Unknown => "_Unknown",
                _ => ""
            };
            return $"Connection_{icon}_{status}{reachSuffix}";
        }

        private const string DefaultConnectionIcon = "";

        private string GetConnectionIcon(ConnectionInfo connection)
        {
            if (string.IsNullOrEmpty(connection.Icon))
            {
                return DefaultConnectionIcon;
            }

            bool connected = connection.HasActiveSessions;
            bool isTemplate = connection.IsTemplate;
            bool replaceIcon = connected && OptionsAppearancePage.Default.ReplaceIconOnConnect;
            bool showHostStatus = OptionsConnectionsPage.Default.ShowHostStatus;
            HostReachabilityStatus? reachability = showHostStatus ? connection.HostReachabilityStatus : null;

            string name = isTemplate
                ? BuildConnectionIconName(connection.Icon, false, true)
                : replaceIcon
                    ? $"Connection_{connection.Icon}_Replace"
                    : BuildConnectionIconName(connection.Icon, connected, false, reachability);
            if (ImageList.Images.ContainsKey(name)) return name;
            using Icon? image = ConnectionIcon.FromString(connection.Icon);
            if (image == null)
            {
                return DefaultConnectionIcon;
            }

            // The session and host badges are independent, including while a tab is open (#193).
            Size size = ImageList.ImageSize;
            using Icon scaled = new(image, size);
            using Bitmap source = scaled.ToBitmap();
            Bitmap result = new(replaceIcon && !isTemplate ? Properties.Resources.Run_16x : source, size);
            using (Graphics gr = Graphics.FromImage(result))
            {
                if (isTemplate)
                {
                    float scale = size.Width / 16f;
                    gr.ScaleTransform(scale, scale);
                    using Font font = new("Arial", 7, FontStyle.Bold, GraphicsUnit.Pixel);
                    using SolidBrush background = new(Color.FromArgb(41, 11, 64));
                    gr.FillRectangle(background, 9, 9, 7, 7);
                    gr.DrawString("T", font, Brushes.White, 9, 8);
                }
                else if (!replaceIcon)
                {
                    if (connected)
                        gr.DrawImage(Properties.Resources.ConnectedOverlay, new Rectangle(Point.Empty, size));
                    var badge = reachability switch
                    {
                        HostReachabilityStatus.Reachable => Properties.Resources.HostStatus_On,
                        HostReachabilityStatus.Unreachable => Properties.Resources.HostStatus_Off,
                        HostReachabilityStatus.Unknown => Properties.Resources.HostStatus_Check,
                        _ => null
                    };
                    if (badge != null)
                    {
                        int side = (int)Math.Round(size.Width * 0.625);
                        gr.DrawImage(badge, new Rectangle(size.Width - side, size.Height - side, side, side));
                    }
                }
            }
            ImageList.Images.Add(name, result);
            return name;
        }

        private static void FillImageList(ImageList imageList)
        {
            try
            {
                imageList.Images.Add("Root", Properties.Resources.ASPWebSite_16x);
                imageList.Images.Add("Folder", Properties.Resources.FolderClosed_16x);
                imageList.Images.Add("PuttySessions", Properties.Resources.PuttySessions);
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionStackTrace($"Unable to fill the image list of type {nameof(StatusImageList)}", ex);
            }
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (disposing)
            {
                ImageList?.Dispose();
            }
        }
    }
}

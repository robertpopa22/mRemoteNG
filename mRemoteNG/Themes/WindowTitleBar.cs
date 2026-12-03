using System;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Windows.Forms;
using BrightIdeasSoftware;
using mRemoteNG.Connection;

namespace mRemoteNG.Themes
{
    [SupportedOSPlatform("windows")]
    internal static class WindowTitleBar
    {
        private const int DwmwaUseImmersiveDarkMode = 20;
        private const int LvmGetHeader = 0x101F;
        private const uint SwpNoSize = 0x0001;
        private const uint SwpNoMove = 0x0002;
        private const uint SwpNoZOrder = 0x0004;
        private const uint SwpNoActivate = 0x0010;
        private const uint SwpFrameChanged = 0x0020;

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ComboBoxInfo
        {
            public int cbSize;
            public Rect rcItem;
            public Rect rcButton;
            public int stateButton;
            public IntPtr hwndCombo;
            public IntPtr hwndItem;
            public IntPtr hwndList;
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        [DllImport("uxtheme.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string? pszSubAppName, string? pszSubIdList);

        [DllImport("user32.dll", ExactSpelling = true)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", ExactSpelling = true)]
        private static extern bool GetComboBoxInfo(IntPtr hwndCombo, ref ComboBoxInfo pcbi);

        public static void UseDarkCaption(IntPtr handle, bool dark)
        {
            if (handle == IntPtr.Zero)
                return;
            int value = dark ? 1 : 0;
            try
            {
                _ = DwmSetWindowAttribute(handle, DwmwaUseImmersiveDarkMode, ref value, sizeof(int));
            }
            catch (DllNotFoundException)
            {
            }
        }

        public static void ApplyToOpenForms(bool dark)
        {
            try
            {
                Application.SetColorMode(dark ? SystemColorMode.Dark : SystemColorMode.Classic);
            }
            catch (InvalidOperationException)
            {
            }

            foreach (Form form in Application.OpenForms)
            {
                if (form.IsDisposed)
                    continue;
                if (form.IsHandleCreated)
                    UseDarkCaption(form.Handle, dark);
                ApplyControlWindowTheme(form, dark);
            }
        }

        /// <summary>
        /// Refreshes native Win32 visual-style bindings (scrollbars, list headers, combo popups, tab
        /// chrome) in place on already-created handles. .NET 10 WinForms only calls SetWindowTheme
        /// during OnHandleCreated, so Application.SetColorMode leaves existing HWNDs in the previous
        /// mode (#259). Stops before hosted protocol surfaces so active sessions are never touched.
        /// </summary>
        public static void ApplyControlWindowTheme(Control root, bool dark)
        {
            if (root.IsDisposed || root.Disposing || root is InterfaceControl || root is AxHost)
                return;

            if (root.IsHandleCreated)
            {
                IntPtr hwnd = root.Handle;
                try
                {
                    if (root is ListView listView)
                    {
                        string? listTheme = dark
                            ? "DarkMode_Explorer"
                            : listView is ObjectListView { UseExplorerTheme: true } ? "explorer" : null;
                        _ = SetWindowTheme(hwnd, listTheme, null);
                        IntPtr header = SendMessage(hwnd, LvmGetHeader, IntPtr.Zero, IntPtr.Zero);
                        if (header != IntPtr.Zero)
                            _ = SetWindowTheme(header, dark ? "DarkMode_ItemsView" : null, null);
                    }
                    else if (root is ComboBox)
                    {
                        _ = SetWindowTheme(hwnd, dark ? "DarkMode_CFD" : null, null);
                        ComboBoxInfo info = new() { cbSize = Marshal.SizeOf<ComboBoxInfo>() };
                        if (GetComboBoxInfo(hwnd, ref info) && info.hwndList != IntPtr.Zero)
                            _ = SetWindowTheme(info.hwndList, dark ? "DarkMode_Explorer" : null, null);
                    }
                    else if (root is TabControl)
                    {
                        _ = SetWindowTheme(hwnd, null, dark ? "DarkMode::FileExplorerBannerContainer" : null);
                    }
                    else if (root is not Form)
                    {
                        _ = SetWindowTheme(hwnd, dark ? "DarkMode_Explorer" : null, null);
                    }

                    _ = SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0,
                        SwpNoMove | SwpNoSize | SwpNoZOrder | SwpNoActivate | SwpFrameChanged);
                    root.Invalidate();
                }
                catch (DllNotFoundException)
                {
                }
            }

            foreach (Control child in root.Controls)
            {
                ApplyControlWindowTheme(child, dark);
            }
        }
    }
}

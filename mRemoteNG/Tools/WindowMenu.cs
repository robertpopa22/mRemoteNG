using System;
using mRemoteNG.App;
using System.Runtime.Versioning;

// ReSharper disable MemberCanBeMadeStatic.Global
#pragma warning disable CA1707 // Windows API enum values use SCREAMING_SNAKE_CASE by convention

namespace mRemoteNG.Tools
{
    [SupportedOSPlatform("windows")]
    public sealed class WindowMenu : IDisposable
    {
        [Flags]
        public enum Flags
        {
            MF_STRING = NativeMethods.MF_STRING,
            MF_SEPARATOR = NativeMethods.MF_SEPARATOR,
            // MF_BYCOMMAND has the same value as MF_STRING (0) — intentional Win32 alias
#pragma warning disable CA1069
            MF_BYCOMMAND = NativeMethods.MF_BYCOMMAND,
#pragma warning restore CA1069
            MF_BYPOSITION = NativeMethods.MF_BYPOSITION,
            MF_POPUP = NativeMethods.MF_POPUP,
            WM_SYSCOMMAND = NativeMethods.WM_SYSCOMMAND
        }

        private bool _disposed;
        internal IntPtr SystemMenuHandle;
        private readonly IntPtr FormHandle;

        public WindowMenu(IntPtr Handle)
        {
            FormHandle = Handle;
            SystemMenuHandle = NativeMethods.GetSystemMenu(FormHandle, false);
        }

        public void Reset()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            // Reverting destroys the current menu and returns NULL. Reacquire the copy.
            NativeMethods.GetSystemMenu(FormHandle, true);
            SystemMenuHandle = NativeMethods.GetSystemMenu(FormHandle, false);
        }

        public static void AppendMenuItem(IntPtr ParentMenu, Flags Flags, IntPtr ID, string Text)
        {
            NativeMethods.AppendMenu(ParentMenu, (int)Flags, ID, Text);
        }

        public static IntPtr CreatePopupMenuItem()
        {
            return NativeMethods.CreatePopupMenu();
        }

        public static bool InsertMenuItem(IntPtr SysMenu, int Position, Flags Flags, IntPtr SubMenu, string Text)
        {
            return NativeMethods.InsertMenu(SysMenu, Position, (int)Flags, SubMenu, Text);
        }

        public void Dispose()
        {
            // The window owns this menu. It is not a kernel handle.
            SystemMenuHandle = IntPtr.Zero;
            _disposed = true;
        }
    }
}

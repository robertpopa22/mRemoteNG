using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.ComponentModel;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Windows.Forms;
using mRemoteNG.App;
using mRemoteNG.Network.Proxy;
using mRemoteNG.Tools;
using mRemoteNG.UI.Forms;
using mRemoteNG.Resources.Language;
using System.Runtime.Versioning;
using mRemoteNG.Security;
using System.Runtime.ExceptionServices;
using System.Diagnostics;
using System.IO;

// ReSharper disable ArrangeAccessorOwnerBody


namespace mRemoteNG.Connection.Protocol.VNC
{
    /// <summary>
    /// Intercepts lock-key messages (Caps Lock, Num Lock, Scroll Lock) destined for the
    /// VncSharpCore RemoteDesktop control and sends the correct X11 keysyms instead.
    /// Without this filter, VncSharpCore's ToAscii fallback mistranslates these keys
    /// (e.g., Caps Lock → lowercase 't'). See GitHub issue #227.
    /// </summary>
    [SupportedOSPlatform("windows")]
    internal sealed class VncLockKeyFilter : IMessageFilter
    {
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_KEYUP = 0x0101;
        private const int WM_CHAR = 0x0102;
        private const int WM_SYSKEYDOWN = 0x0104;
        private const int WM_SYSKEYUP = 0x0105;

        private const int VK_CAPITAL = 0x14;   // Caps Lock
        private const int VK_NUMLOCK = 0x90;   // Num Lock
        private const int VK_SCROLL = 0x91;    // Scroll Lock
        private const int VK_LWIN = 0x5B;      // Left Windows key
        private const int VK_RWIN = 0x5C;      // Right Windows key

        // X11 keysym values for lock keys
        private const uint XK_Caps_Lock = 0xFFE5;
        private const uint XK_Num_Lock = 0xFF7F;
        private const uint XK_Scroll_Lock = 0xFF14;
        private const uint XK_Super_L = 0xFFEB;
        private const uint XK_Super_R = 0xFFEC;

        // X11 keysyms for modifier keys (sent on focus loss to release any stuck modifiers)
        private static readonly uint[] ModifierKeysyms =
        {
            0xFFE1, // XK_Shift_L
            0xFFE2, // XK_Shift_R
            0xFFE3, // XK_Control_L
            0xFFE4, // XK_Control_R
            0xFFE9, // XK_Alt_L
            0xFFEA, // XK_Alt_R
        };

        private readonly VncSharpCore.RemoteDesktop _remoteDesktop;
        private readonly FieldInfo? _vncField;
        private MethodInfo? _writeKeyboardEvent;

        public VncLockKeyFilter(VncSharpCore.RemoteDesktop remoteDesktop)
        {
            _remoteDesktop = remoteDesktop;
            _vncField = typeof(VncSharpCore.RemoteDesktop)
                .GetField("vnc", BindingFlags.NonPublic | BindingFlags.Instance);
        }

        /// <summary>
        /// Sends key-up events for all common modifier keys (Shift, Ctrl, Alt).
        /// Call this when the VNC control loses focus to prevent stuck modifier keys
        /// caused by focus-change key events not reaching the VNC server (issue #1327).
        /// Sending a key-up for a key that was never pressed is a safe no-op on X11.
        /// </summary>
        public void ReleaseAllModifiers()
        {
            var vncClient = _vncField?.GetValue(_remoteDesktop);
            if (vncClient == null) return;

            _writeKeyboardEvent ??= vncClient.GetType()
                .GetMethod("WriteKeyboardEvent", BindingFlags.Public | BindingFlags.Instance);
            if (_writeKeyboardEvent == null) return;

            foreach (var keysym in ModifierKeysyms)
            {
                try { _writeKeyboardEvent.Invoke(vncClient, new object[] { keysym, false }); }
                catch { /* best-effort; ignore if connection is already gone */ }
            }
        }

        public bool PreFilterMessage(ref Message m)
        {
            // Only intercept key messages including WM_CHAR
            if (m.Msg != WM_KEYDOWN && m.Msg != WM_KEYUP &&
                m.Msg != WM_SYSKEYDOWN && m.Msg != WM_SYSKEYUP &&
                m.Msg != WM_CHAR)
                return false;

            // Handle lock keys (existing logic)
            if (m.Msg != WM_CHAR)
            {
                int vk = m.WParam.ToInt32();

                // Only intercept lock keys
                uint keysym;
                switch (vk)
                {
                    case VK_CAPITAL:    keysym = XK_Caps_Lock;   break;
                    case VK_NUMLOCK:    keysym = XK_Num_Lock;    break;
                    case VK_SCROLL:     keysym = XK_Scroll_Lock; break;
                    case VK_LWIN:       keysym = XK_Super_L;     break;
                    case VK_RWIN:       keysym = XK_Super_R;     break;
                    default: return false;
                }

                // Only intercept when targeted at the VNC RemoteDesktop control
                if (m.HWnd != _remoteDesktop.Handle)
                    return false;

                // Resolve the VncClient on each call (it's created during Connect)
                var vncClient = _vncField?.GetValue(_remoteDesktop);
                if (vncClient == null)
                    return false;

                _writeKeyboardEvent ??= vncClient.GetType()
                    .GetMethod("WriteKeyboardEvent", BindingFlags.Public | BindingFlags.Instance);
                if (_writeKeyboardEvent == null)
                    return false;

                // Send the correct keysym via the VNC protocol
                bool pressed = m.Msg == WM_KEYDOWN || m.Msg == WM_SYSKEYDOWN;
                try
                {
                    _writeKeyboardEvent.Invoke(vncClient, new object[] { keysym, pressed });
                }
                catch
                {
                    // If reflection call fails, let the message through (degraded behavior)
                    return false;
                }

                // Suppress the original message so VncSharpCore doesn't mistranslate it
                return true;
            }
            else // WM_CHAR
            {
                // Handle composed characters from dead keys (issue #1742) and Cyrillic.
                char c = (char)m.WParam.ToInt32();

                // ASCII characters (< 0x80) are handled correctly by VncSharpCore — do not intercept.
                if (c < 0x80) return false;

                // Try Cyrillic-specific X11 keysyms first (e.g. issue #227 compatibility).
                uint keysym = GetCyrillicKeysym(c);

                // For non-Cyrillic non-ASCII characters (e.g. dead-key composed results like á, é, ñ, ü, ô)
                // use the X11 Unicode keysym encoding: 0x01000000 | Unicode code point.
                // vSphere's VNC server (and most modern X11 VNC servers) fully supports this encoding.
                if (keysym == 0)
                    keysym = 0x01000000u | (uint)c;

                // Only intercept when targeted at the VNC RemoteDesktop control
                if (m.HWnd != _remoteDesktop.Handle)
                    return false;

                // Resolve the VncClient on each call (it's created during Connect)
                var vncClient = _vncField?.GetValue(_remoteDesktop);
                if (vncClient == null)
                    return false;

                _writeKeyboardEvent ??= vncClient.GetType()
                    .GetMethod("WriteKeyboardEvent", BindingFlags.Public | BindingFlags.Instance);
                if (_writeKeyboardEvent == null)
                    return false;

                try
                {
                    // For WM_CHAR, we simulate a full key press (down then up)
                    _writeKeyboardEvent.Invoke(vncClient, new object[] { keysym, true });
                    _writeKeyboardEvent.Invoke(vncClient, new object[] { keysym, false });
                }
                catch
                {
                    return false;
                }

                return true;
            }
        }

        private static uint GetCyrillicKeysym(char c)
        {
            // X11 keysyms for Cyrillic (from keysymdef.h).
            // IMPORTANT: X11 keysyms follow JCUKEN keyboard order, NOT Unicode order,
            // so a linear offset formula does NOT work. Use explicit lookup.
            return c switch
            {
                // Lowercase (U+0430–U+044F)
                'а' => 0x06C1, // XK_Cyrillic_a
                'б' => 0x06C2, // XK_Cyrillic_be
                'в' => 0x06D7, // XK_Cyrillic_ve
                'г' => 0x06C7, // XK_Cyrillic_ghe
                'д' => 0x06C4, // XK_Cyrillic_de
                'е' => 0x06C5, // XK_Cyrillic_ie
                'ж' => 0x06D6, // XK_Cyrillic_zhe
                'з' => 0x06DA, // XK_Cyrillic_ze
                'и' => 0x06C9, // XK_Cyrillic_i
                'й' => 0x06CA, // XK_Cyrillic_shorti
                'к' => 0x06CB, // XK_Cyrillic_ka
                'л' => 0x06CC, // XK_Cyrillic_el
                'м' => 0x06CD, // XK_Cyrillic_em
                'н' => 0x06CE, // XK_Cyrillic_en
                'о' => 0x06CF, // XK_Cyrillic_o
                'п' => 0x06D0, // XK_Cyrillic_pe
                'р' => 0x06D2, // XK_Cyrillic_er
                'с' => 0x06D3, // XK_Cyrillic_es
                'т' => 0x06D4, // XK_Cyrillic_te
                'у' => 0x06D5, // XK_Cyrillic_u
                'ф' => 0x06C6, // XK_Cyrillic_ef
                'х' => 0x06C8, // XK_Cyrillic_ha
                'ц' => 0x06C3, // XK_Cyrillic_tse
                'ч' => 0x06DE, // XK_Cyrillic_che
                'ш' => 0x06DB, // XK_Cyrillic_sha
                'щ' => 0x06DD, // XK_Cyrillic_shcha
                'ъ' => 0x06DF, // XK_Cyrillic_hardsign
                'ы' => 0x06D9, // XK_Cyrillic_yeru
                'ь' => 0x06D8, // XK_Cyrillic_softsign
                'э' => 0x06DC, // XK_Cyrillic_e
                'ю' => 0x06C0, // XK_Cyrillic_yu
                'я' => 0x06D1, // XK_Cyrillic_ya
                // Uppercase (U+0410–U+042F)
                'А' => 0x06E1, // XK_Cyrillic_A
                'Б' => 0x06E2, // XK_Cyrillic_BE
                'В' => 0x06F7, // XK_Cyrillic_VE
                'Г' => 0x06E7, // XK_Cyrillic_GHE
                'Д' => 0x06E4, // XK_Cyrillic_DE
                'Е' => 0x06E5, // XK_Cyrillic_IE
                'Ж' => 0x06F6, // XK_Cyrillic_ZHE
                'З' => 0x06FA, // XK_Cyrillic_ZE
                'И' => 0x06E9, // XK_Cyrillic_I
                'Й' => 0x06EA, // XK_Cyrillic_SHORTI
                'К' => 0x06EB, // XK_Cyrillic_KA
                'Л' => 0x06EC, // XK_Cyrillic_EL
                'М' => 0x06ED, // XK_Cyrillic_EM
                'Н' => 0x06EE, // XK_Cyrillic_EN
                'О' => 0x06EF, // XK_Cyrillic_O
                'П' => 0x06F0, // XK_Cyrillic_PE
                'Р' => 0x06F2, // XK_Cyrillic_ER
                'С' => 0x06F3, // XK_Cyrillic_ES
                'Т' => 0x06F4, // XK_Cyrillic_TE
                'У' => 0x06F5, // XK_Cyrillic_U
                'Ф' => 0x06E6, // XK_Cyrillic_EF
                'Х' => 0x06E8, // XK_Cyrillic_HA
                'Ц' => 0x06E3, // XK_Cyrillic_TSE
                'Ч' => 0x06FE, // XK_Cyrillic_CHE
                'Ш' => 0x06FB, // XK_Cyrillic_SHA
                'Щ' => 0x06FD, // XK_Cyrillic_SHCHA
                'Ъ' => 0x06FF, // XK_Cyrillic_HARDSIGN
                'Ы' => 0x06F9, // XK_Cyrillic_YERU
                'Ь' => 0x06F8, // XK_Cyrillic_SOFTSIGN
                'Э' => 0x06FC, // XK_Cyrillic_E
                'Ю' => 0x06E0, // XK_Cyrillic_YU
                'Я' => 0x06F1, // XK_Cyrillic_YA
                // Special characters
                'ё' => 0x06A3, // XK_Cyrillic_io
                'Ё' => 0x06B3, // XK_Cyrillic_IO
                _ => 0
            };
        }
    }

    [SupportedOSPlatform("windows")]
    public class ProtocolVNC : ProtocolBase
    {
        #region Private Declarations

        // Keep-alive interval (ms). Sends a periodic FramebufferUpdateRequest to prevent
        // silent TCP drops caused by firewall/NAT state-table expiry or server idle timeouts
        // (issue #678). 30 seconds is well below any real-world firewall timeout.
        private const int VncKeepAliveIntervalMs = 30_000;
        private VncSharpCore.RemoteDesktop? _vnc;
        private ConnectionInfo? _info;
        private VncLockKeyFilter? _lockKeyFilter;

        private TraceListener? _traceListener;
        private StringWriter? _traceWriter;
        private ProxyTunnel? _proxyTunnel;
        private bool _reconnectAttemptInProgress;
        private readonly System.Windows.Forms.Timer _keepAliveTimer = new() { Interval = VncKeepAliveIntervalMs };

        #endregion

        #region Public Methods

        public ProtocolVNC()
        {
            PatchVncKeyTranslationTable();
            Control = new VncSharpCore.RemoteDesktop();
            tmrReconnect.Tick += tmrReconnect_Tick;
            _keepAliveTimer.Tick += KeepAlive_Tick;
        }

        public override bool Initialize()
        {
            base.Initialize();

            try
            {
                _vnc = Control as VncSharpCore.RemoteDesktop;
                _info = InterfaceControl.Info;
                if (_vnc == null || _info == null) return false;
                _vnc.VncPort = _info.Port;

                // Apply VNC color depth (issue #640).
                // VncSharpCore uses BitsPerPixel (8/16/32) and Depth (3/6/8/16).
                // When ColNormal (0), leave defaults so the server's native format is used.
                var bpp = (int)_info.VNCColors;
                if (bpp > 0)
                {
                    _vnc.BitsPerPixel = bpp;
                    _vnc.Depth = bpp switch
                    {
                        8 => 8,
                        16 => 16,
                        32 => 24, // 32 bpp with 24-bit true color depth
                        _ => 0
                    };
                }

                return true;
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddMessage(Messages.MessageClass.ErrorMsg,
                                                    Language.VncSetPropsFailed + Environment.NewLine + ex.Message,
                                                    true);
                return false;
            }
        }
 
        public override bool Connect()
        {
            SetEventHandlers();
            SetupTraceListener();
            try
            {
                if (_vnc == null || _info == null) return false;

                (string connectHost, int connectPort) = ResolveConnectionEndpoint();
                _vnc.VncPort = connectPort;

                bool requiresProxyHandshake = UsesExplicitProxy(_info.VNCProxyType);
                bool viewOnly = _info.VNCViewOnly || Force.HasFlag(ConnectionInfo.Force.ViewOnly);
                if (requiresProxyHandshake || TestConnect(connectHost, connectPort, 5000))
                {
                    ConnectAndAuthenticateVnc(_vnc, connectHost, connectPort, _info, viewOnly, isBackgroundReconnect: false);
                }
                else
                {
                    throw new IOException(
                        $"Could not establish TCP connection to {connectHost}:{connectPort}. " +
                        "Verify the VNC server is running and the port is correct.");
                }

                // Install the lock-key filter after Connect() creates the VncClient.
                // Fixes Caps Lock sending 't' instead of toggle (issue #227).
                if (_lockKeyFilter != null)
                {
                    Application.RemoveMessageFilter(_lockKeyFilter);
                }
                _lockKeyFilter = new VncLockKeyFilter(_vnc);
                Application.AddMessageFilter(_lockKeyFilter);
            }
            catch (Exception ex)
            {
                DisposeProxyTunnel();
                string traceLogs = CleanupTraceListener();
                if (!string.IsNullOrWhiteSpace(traceLogs))
                {
                    Runtime.MessageCollector.AddMessage(Messages.MessageClass.DebugMsg,
                        "VNC Trace Logs for " + (_info?.Hostname ?? "Unknown") + ":" + Environment.NewLine + traceLogs,
                        false);
                }
                Runtime.MessageCollector.AddMessage(Messages.MessageClass.ErrorMsg,
                                                    Language.ConnectionOpenFailed + Environment.NewLine +
                                                    ex.Message);
                return false;
            }

            return true;
        }

        public override void Disconnect()
        {
            try
            {
                _keepAliveTimer.Enabled = false;

                if (_lockKeyFilter != null)
                {
                    Application.RemoveMessageFilter(_lockKeyFilter);
                    _lockKeyFilter = null;
                }

                if (_vnc != null)
                {
                    _vnc.Leave -= VNCEvent_LostFocus;
                    _vnc.Disconnect();
                }

                DisposeProxyTunnel();
                CleanupTraceListener();
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddMessage(Messages.MessageClass.ErrorMsg,
                                                    Language.VncConnectionDisconnectFailed + Environment.NewLine +
                                                    ex.Message, true);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _keepAliveTimer.Enabled = false;
                _keepAliveTimer.Dispose();

                // Stop the RFB polling thread while the control still has a window handle.
                // VncSharpCore runs GetRfbUpdates on its own thread and marshals connection loss
                // back with Control.Invoke; once the handle is gone that throws
                // InvalidOperationException on a thread we do not own, which kills the process.
                // Disconnect() does this when it runs, but the control can be disposed without
                // it -- an aborted connect, or shutdown closing the tab. (#166)
                StopVncClient();

                // Detach handlers that SetEventHandlers/Connect may have wired up. Disconnect()
                // and VNCEvent_Disconnected() already do this, but neither runs when the control
                // is disposed without ConnectionLost firing (e.g. a failed/aborted connect), which
                // would otherwise root this instance - and its credential-bearing ConnectionInfo -
                // on the static FrmMain.ClipboardChanged event for the process lifetime. Removing a
                // handler/filter that was never added is a safe no-op.
                FrmMain.ClipboardChanged -= VNCEvent_ClipboardChanged;
                if (_lockKeyFilter != null)
                {
                    Application.RemoveMessageFilter(_lockKeyFilter);
                    _lockKeyFilter = null;
                }

                DisposeProxyTunnel();
                CleanupTraceListener();
            }
            base.Dispose(disposing);
        }

        /// <summary>
        /// Best-effort shutdown of the VncSharpCore session on the way out. Detaches our handlers
        /// first so teardown cannot re-enter the disconnect/reconnect path, then closes the
        /// session only while the control can still service the library's Invoke. (#166)
        /// </summary>
        private void StopVncClient()
        {
            VncSharpCore.RemoteDesktop? vnc = _vnc;
            if (vnc == null)
                return;

            try
            {
                vnc.Leave -= VNCEvent_LostFocus;
                vnc.ConnectionLost -= VNCEvent_Disconnected;

                if (vnc.IsHandleCreated && !vnc.IsDisposed)
                    vnc.Disconnect();
                else
                    HardStopVncClientWithoutHandle(vnc);
            }
            catch (Exception ex)
            {
                // Already torn down, or the library objected. Nothing left to salvage at this
                // point, and throwing out of Dispose would be worse than the leak.
                Runtime.MessageCollector?.AddMessage(Messages.MessageClass.DebugMsg,
                                                     $"VNC client shutdown during dispose failed: {ex.Message}",
                                                     true);
            }
        }

        /// <summary>
        /// Stops the VncSharpCore protocol worker when the RemoteDesktop control has no window
        /// handle (never created, or already destroyed). RemoteDesktop.Disconnect() cannot be used
        /// here: VncClient.OnConnectionLost marshals with Control.Invoke, and Invoke on a
        /// handle-less control CREATES the handle mid-teardown — which throws
        /// Win32Exception "Error creating window handle" on the RFB worker thread and kills the
        /// process (#170). Instead reach the library's private VncClient, silence its
        /// ConnectionLost marshaling, and stop the worker directly: VncClient.Disconnect() only
        /// signals the thread, flushes the blocking read and closes the socket — no UI calls.
        /// </summary>
        private static void HardStopVncClientWithoutHandle(VncSharpCore.RemoteDesktop vnc)
        {
            FieldInfo? clientField = typeof(VncSharpCore.RemoteDesktop)
                .GetField("vnc", BindingFlags.Instance | BindingFlags.NonPublic);
            if (clientField?.GetValue(vnc) is not VncSharpCore.VncClient client)
                return; // never connected — no worker thread to stop

            // Clear the field-like event so VncClient.OnConnectionLost sees no Control target
            // and returns without Invoke. RemoteDesktop.Disconnect() detaches the same handler
            // on the normal path, so no behavior is lost.
            typeof(VncSharpCore.VncClient)
                .GetField(nameof(VncSharpCore.VncClient.ConnectionLost), BindingFlags.Instance | BindingFlags.NonPublic)
                ?.SetValue(client, null);

            try
            {
                client.Disconnect();
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector?.AddMessage(Messages.MessageClass.DebugMsg,
                                                     $"VNC worker hard-stop failed: {ex.Message}", true);
            }

            // Mark the control disconnected so RemoteDesktop.Dispose() does not call
            // Disconnect() again on the now-closed RfbProtocol (its rfb.Close() would NRE).
            FieldInfo? stateField = typeof(VncSharpCore.RemoteDesktop)
                .GetField("state", BindingFlags.Instance | BindingFlags.NonPublic);
            if (stateField != null && stateField.FieldType.IsEnum)
                stateField.SetValue(vnc, Enum.Parse(stateField.FieldType, "Disconnected"));
        }

        public void SendSpecialKeys(SpecialKeys Keys)
        {
            try
            {
                if (_vnc == null) return;
                // ReSharper disable once SwitchStatementMissingSomeCases
                switch (Keys)
                {
                    case SpecialKeys.CtrlAltDel:
                        _vnc.SendSpecialKeys(VncSharpCore.SpecialKeys.CtrlAltDel);
                        break;
                    case SpecialKeys.CtrlEsc:
                        _vnc.SendSpecialKeys(VncSharpCore.SpecialKeys.CtrlEsc);
                        break;
                }
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddMessage(Messages.MessageClass.ErrorMsg,
                                                    Language.VncSendSpecialKeysFailed + Environment.NewLine +
                                                    ex.Message, true);
            }
        }

        public static void StartChat()
        {
            Runtime.MessageCollector.AddMessage(Messages.MessageClass.InformationMsg,
                                                "VNC chat is not supported by the current VNC library.");
        }

        public static void StartFileTransfer()
        {
            Runtime.MessageCollector.AddMessage(Messages.MessageClass.InformationMsg,
                                                "VNC file transfer is not supported by the current VNC library.");
        }

        public void RefreshScreen()
        {
            try
            {
                _vnc?.FullScreenUpdate();
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddMessage(Messages.MessageClass.ErrorMsg,
                                                    Language.VncRefreshFailed + Environment.NewLine + ex.Message,
                                                    true);
            }
        }

        #endregion

        #region Private Methods

        private void SetupTraceListener()
        {
            if (_traceListener != null) return;
            try
            {
                _traceWriter = new StringWriter();
                _traceListener = new TextWriterTraceListener(_traceWriter);
                Trace.Listeners.Add(_traceListener);
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionMessage("Failed to setup VNC trace listener", ex, Messages.MessageClass.WarningMsg, true);
            }
        }

        private string CleanupTraceListener()
        {
            try
            {
                string logs = "";
                if (_traceListener != null)
                {
                    Trace.Listeners.Remove(_traceListener);
                    _traceListener.Dispose();
                    _traceListener = null;
                }
                if (_traceWriter != null)
                {
                    logs = _traceWriter.ToString();
                    _traceWriter.Dispose();
                    _traceWriter = null;
                }
                return logs;
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionMessage("Failed to cleanup VNC trace listener", ex, Messages.MessageClass.WarningMsg, true);
                return string.Empty;
            }
        }

        private void SetEventHandlers()
        {
            try
            {
                if (_vnc == null) return;
                _vnc.ConnectComplete += VNCEvent_Connected;
                _vnc.ConnectionLost += VNCEvent_Disconnected;
                // Release stuck modifier keys when the VNC control loses focus (issue #1327).
                // Windows does not always deliver key-up events when focus switches away,
                // leaving Shift/Ctrl/Alt pressed on the remote until the next keystroke.
                _vnc.Leave += VNCEvent_LostFocus;
                if (_info?.VNCClipboardRedirect != false)
                    FrmMain.ClipboardChanged += VNCEvent_ClipboardChanged;
                if (!Force.HasFlag(ConnectionInfo.Force.NoCredentials))
                {
                    // Return null from GetPassword so VncSharpCore does NOT call its own
                    // Authenticate(). We handle authentication manually in Connect() to
                    // avoid .NET 10 rejecting DES weak keys during VNC auth (#54).
                    _vnc.GetPassword = () => null;
                }
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddMessage(Messages.MessageClass.ErrorMsg,
                                                    Language.VncSetEventHandlersFailed + Environment.NewLine +
                                                    ex.Message, true);
            }
        }

        private void VNCEvent_LostFocus(object? sender, EventArgs e)
        {
            _lockKeyFilter?.ReleaseAllModifiers();
        }

        private (string Hostname, int Port) ResolveConnectionEndpoint()
        {
            DisposeProxyTunnel();

            if (_info == null)
                throw new InvalidOperationException("Connection info is not initialized.");

            if (!UsesExplicitProxy(_info.VNCProxyType))
                return (_info.Hostname, _info.Port);

            if (string.IsNullOrWhiteSpace(_info.VNCProxyIP))
                throw new InvalidOperationException("VNC proxy address is required for the selected proxy type.");

            if (_info.VNCProxyPort <= 0 || _info.VNCProxyPort > ushort.MaxValue)
                throw new InvalidOperationException("VNC proxy port is invalid.");

            IProxyClient? proxyClient = ProxyClientFactory.Create(
                _info.VNCProxyType,
                _info.VNCProxyIP,
                _info.VNCProxyPort,
                _info.VNCProxyUsername,
                _info.VNCProxyPassword);

            if (proxyClient == null)
                return (_info.Hostname, _info.Port);

            TcpClient proxiedClient = proxyClient.Connect(_info.Hostname, _info.Port, 5000);
            _proxyTunnel = new ProxyTunnel(proxiedClient);

            return (IPAddress.Loopback.ToString(), _proxyTunnel.LocalPort);
        }

        private static bool UsesExplicitProxy(ProxyType proxyType)
        {
            return proxyType == ProxyType.ProxyHTTP ||
                   proxyType == ProxyType.ProxySocks4 ||
                   proxyType == ProxyType.ProxySocks5;
        }

        private static (string Hostname, int Port) GetReconnectProbeEndpoint(ConnectionInfo info)
        {
            if (UsesExplicitProxy(info.VNCProxyType) &&
                !string.IsNullOrWhiteSpace(info.VNCProxyIP) &&
                info.VNCProxyPort > 0)
            {
                return (info.VNCProxyIP, info.VNCProxyPort);
            }

            return (info.Hostname, info.Port);
        }

        private void DisposeProxyTunnel()
        {
            _proxyTunnel?.Dispose();
            _proxyTunnel = null;
        }

        internal sealed class ProxyTunnel : IDisposable
        {
            private readonly TcpListener _listener;
            private readonly TcpClient _proxiedClient;
            private readonly CancellationTokenSource _cancellationTokenSource = new();
            private int _disposed;

            public ProxyTunnel(TcpClient proxiedClient)
            {
                _proxiedClient = proxiedClient;
                _listener = new TcpListener(IPAddress.Loopback, 0);
                _listener.Start(1);
                _ = AcceptAndBridgeAsync(_cancellationTokenSource.Token);
            }

            public int LocalPort => ((IPEndPoint)_listener.LocalEndpoint).Port;

            private async Task AcceptAndBridgeAsync(CancellationToken cancellationToken)
            {
                try
                {
                    using TcpClient localClient = await _listener.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false);

                    await using NetworkStream localStream = localClient.GetStream();
                    await using NetworkStream remoteStream = _proxiedClient.GetStream();

                    Task upstream = PumpAsync(localStream, remoteStream, cancellationToken);
                    Task downstream = PumpAsync(remoteStream, localStream, cancellationToken);

                    await Task.WhenAny(upstream, downstream).ConfigureAwait(false);
                }
                catch (ObjectDisposedException) when (cancellationToken.IsCancellationRequested)
                {
                    // Expected when disposed during accept/bridge.
                }
                catch (SocketException) when (cancellationToken.IsCancellationRequested)
                {
                    // Expected when disposed during accept/bridge.
                }
                catch (OperationCanceledException)
                {
                    // Expected on cancellation.
                }
                finally
                {
                    Dispose();
                }
            }

            private static async Task PumpAsync(Stream source, Stream destination, CancellationToken cancellationToken)
            {
                byte[] buffer = new byte[81920];
                while (!cancellationToken.IsCancellationRequested)
                {
                    int read = await source.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken)
                                           .ConfigureAwait(false);
                    if (read <= 0) break;

                    await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken)
                                     .ConfigureAwait(false);
                    await destination.FlushAsync(cancellationToken).ConfigureAwait(false);
                }
            }

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _disposed, 1) != 0) return;

                _cancellationTokenSource.Cancel();

                try { _listener.Stop(); } catch { /* best effort */ }
                try { _proxiedClient.Close(); } catch { /* best effort */ }

                _cancellationTokenSource.Dispose();
            }
        }

        internal AuthMode ResolveEffectiveAuthMode(ConnectionInfo info)
        {
            if (info.Protocol == ProtocolType.ARD || this is ARD.ProtocolARD)
                return AuthMode.AuthVNC;

            return info.VNCAuthMode;
        }

        private static bool CanShowInteractiveCredentialDialog(bool isBackgroundReconnect)
        {
            return !isBackgroundReconnect &&
                   Environment.UserInteractive &&
                   FrmMain.IsCreated &&
                   FrmMain.Default.Visible &&
                   !FrmMain.Default.IsDisposed;
        }

        private void ConnectAndAuthenticateVnc(
            VncSharpCore.RemoteDesktop vnc,
            string hostName,
            int connectPort,
            ConnectionInfo info,
            bool viewOnly,
            bool isBackgroundReconnect)
        {
            ValidateVncSharpCoreReflectionBindings();

            AuthMode effectiveAuthMode = ResolveEffectiveAuthMode(info);
            bool noCredentialsForced = Force.HasFlag(ConnectionInfo.Force.NoCredentials);
            bool alwaysPrompt = info.AlwaysPromptForCredentials;
            bool smartSizeEnabled = info.VNCSmartSizeMode != SmartSizeMode.SmartSNo;

            var rfb = new VncSharpCore.RfbProtocol();
            bool ownershipTransferred = false;
            try
            {
                rfb.Connect(hostName, connectPort);

                VncHandshakeOutcome outcome = UltraVncMsLogonAuthenticator.PerformHandshake(
                    rfb.Reader.BaseStream,
                    effectiveAuthMode,
                    getWindowsCredentials: () => ResolveWindowsCredentialsForHandshake(info, noCredentialsForced, alwaysPrompt, isBackgroundReconnect),
                    getVncPassword: () => ResolveVncPasswordForHandshake(info, noCredentialsForced, alwaysPrompt, isBackgroundReconnect),
                    writeRepeaterProxyAddress: rfb.WriteProxyAddress);

                LogMsLogonTransportNotices(info, outcome);

                if (vnc.InvokeRequired)
                {
                    ObjectDisposedException.ThrowIf(vnc.IsDisposed, vnc);

                    vnc.Invoke(new Action(() =>
                    {
                        AttachAuthenticatedRfbSession(vnc, rfb, outcome.NegotiatedMinorVersion, viewOnly, smartSizeEnabled);
                        ownershipTransferred = true;
                    }));
                }
                else
                {
                    AttachAuthenticatedRfbSession(vnc, rfb, outcome.NegotiatedMinorVersion, viewOnly, smartSizeEnabled);
                    ownershipTransferred = true;
                }
            }
            finally
            {
                if (!ownershipTransferred)
                {
                    try { rfb.Close(); } catch { /* best-effort socket teardown on failed handshake */ }
                }
            }
        }

        private static (string? Domain, string? Username, string? Password) ResolveWindowsCredentialsForHandshake(
            ConnectionInfo info,
            bool noCredentialsForced,
            bool alwaysPrompt,
            bool isBackgroundReconnect)
        {
            if (noCredentialsForced || alwaysPrompt)
            {
                if (!CanShowInteractiveCredentialDialog(isBackgroundReconnect))
                {
                    throw new VncAuthenticationException(
                        "VNC Windows authentication (MS-Logon) requires interactive credentials and will not fall back to saved credentials.",
                        isTerminalAuthFailure: true);
                }

                string defaultUser = noCredentialsForced ? string.Empty : (info.Username ?? string.Empty);
                string defaultDomain = noCredentialsForced ? string.Empty : (info.Domain ?? string.Empty);
                return PromptWindowsCredentialsOnUiThread(defaultUser, defaultDomain);
            }

            string? storedDomain = info.Domain;
            string? storedUser = info.Username;
            string? storedPassword = info.Password;

            if ((string.IsNullOrWhiteSpace(storedUser) || string.IsNullOrEmpty(storedPassword)) &&
                CanShowInteractiveCredentialDialog(isBackgroundReconnect))
            {
                return PromptWindowsCredentialsOnUiThread(storedUser ?? string.Empty, storedDomain ?? string.Empty);
            }

            return (storedDomain, storedUser, storedPassword);
        }

        private static (string? Domain, string? Username, string? Password) PromptWindowsCredentialsOnUiThread(
            string defaultUser,
            string defaultDomain)
        {
            if (FrmMain.Default.InvokeRequired)
            {
                return ((string? Domain, string? Username, string? Password))FrmMain.Default.Invoke(
                    new Func<(string?, string?, string?)>(() => PromptWindowsCredentialsOnUiThread(defaultUser, defaultDomain)));
            }

            using var dlg = new FrmConnectWithCredentials(defaultUser, defaultDomain);
            if (dlg.ShowDialog(FrmMain.Default) != DialogResult.OK)
            {
                throw new VncAuthenticationException(
                    "VNC Windows authentication was cancelled by the user.",
                    isTerminalAuthFailure: true);
            }

            return (dlg.Domain, dlg.Username, dlg.Password);
        }

        private static string? ResolveVncPasswordForHandshake(
            ConnectionInfo info,
            bool noCredentialsForced,
            bool alwaysPrompt,
            bool isBackgroundReconnect)
        {
            if (noCredentialsForced || alwaysPrompt)
            {
                if (!CanShowInteractiveCredentialDialog(isBackgroundReconnect))
                {
                    throw new VncAuthenticationException(
                        "VNC password authentication requires interactive credentials and will not fall back to saved credentials.",
                        isTerminalAuthFailure: true);
                }

                return PromptVncPasswordOnUiThread(info.Name);
            }

            string? storedPassword = info.Password;
            if (string.IsNullOrEmpty(storedPassword) && CanShowInteractiveCredentialDialog(isBackgroundReconnect))
            {
                return PromptVncPasswordOnUiThread(info.Name);
            }

            return storedPassword ?? string.Empty;
        }

        private static string? PromptVncPasswordOnUiThread(string? connectionName)
        {
            if (FrmMain.Default.InvokeRequired)
            {
                return (string?)FrmMain.Default.Invoke(
                    new Func<string?>(() => PromptVncPasswordOnUiThread(connectionName)));
            }

            var entered = MiscTools.PasswordDialog(connectionName, verify: false);
            if (!entered.Any())
                return null;

            return entered.First().ConvertToUnsecureString();
        }

        private void LogMsLogonTransportNotices(ConnectionInfo info, VncHandshakeOutcome outcome)
        {
            if (outcome.AuthKind is not (VncNegotiatedAuthKind.UltraVncMsLogonIV or VncNegotiatedAuthKind.UltraVncMsLogonIII))
                return;

            bool hasSshTunnel = InterfaceControl?.SSHTunnelInfo != null ||
                                !string.IsNullOrWhiteSpace(info.SSHTunnelConnectionName);

            if (outcome.AuthKind == VncNegotiatedAuthKind.UltraVncMsLogonIII)
            {
                Runtime.MessageCollector.AddMessage(
                    Messages.MessageClass.WarningMsg,
                    $"VNC connection '{info.Name}' authenticated with UltraVNC MS-Logon III (0x76, X25519 + DES-CBC). " +
                    "Upgrade the UltraVNC server to 1.8.3.4+ for MS-Logon IV (0x77, XChaCha20-Poly1305 AEAD).",
                    true);
            }

            if (!hasSshTunnel)
            {
                Runtime.MessageCollector.AddMessage(
                    Messages.MessageClass.WarningMsg,
                    $"VNC connection '{info.Name}' used UltraVNC MS-Logon without an SSH tunnel. " +
                    "UltraVNC MS-Logon encrypts credentials with an unauthenticated ephemeral X25519 key (no server certificate/host-key check) and leaves framebuffer traffic unencrypted; configure an SSH Tunnel for untrusted networks.",
                    true);
            }
        }

        private static void ValidateVncSharpCoreReflectionBindings()
        {
            if (RfbVerMajorField == null ||
                RfbVerMinorField == null ||
                VncClientRfbField == null ||
                RemoteDesktopVncField == null ||
                RemoteDesktopPasswordPendingField == null ||
                RemoteDesktopStateField == null ||
                RemoteDesktopDesktopPolicyField == null ||
                RemoteDesktopSetupDesktopMethod == null ||
                RemoteDesktopOnConnectCompleteMethod == null ||
                RemoteDesktopVncUpdateMethod == null ||
                RemoteDesktopConnectionLostMethod == null ||
                RemoteDesktopServerCutTextMethod == null ||
                VncClientUpdateEvent == null ||
                VncConnectEventArgsType == null)
            {
                throw new InvalidOperationException("Incompatible VncSharpCore assembly layout: required RFB integration members are missing.");
            }
        }

        private static readonly FieldInfo? RfbVerMajorField =
            typeof(VncSharpCore.RfbProtocol).GetField("verMajor", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly FieldInfo? RfbVerMinorField =
            typeof(VncSharpCore.RfbProtocol).GetField("verMinor", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly FieldInfo? VncClientRfbField =
            typeof(VncSharpCore.VncClient).GetField("rfb", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly FieldInfo? RemoteDesktopVncField =
            typeof(VncSharpCore.RemoteDesktop).GetField("vnc", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly FieldInfo? RemoteDesktopPasswordPendingField =
            typeof(VncSharpCore.RemoteDesktop).GetField("passwordPending", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly FieldInfo? RemoteDesktopStateField =
            typeof(VncSharpCore.RemoteDesktop).GetField("state", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly FieldInfo? RemoteDesktopDesktopPolicyField =
            typeof(VncSharpCore.RemoteDesktop).GetField("desktopPolicy", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly MethodInfo? RemoteDesktopSetupDesktopMethod =
            typeof(VncSharpCore.RemoteDesktop).GetMethod("SetupDesktop", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly MethodInfo? RemoteDesktopOnConnectCompleteMethod =
            typeof(VncSharpCore.RemoteDesktop).GetMethod("OnConnectComplete", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly MethodInfo? RemoteDesktopVncUpdateMethod =
            typeof(VncSharpCore.RemoteDesktop).GetMethod("VncUpdate", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly MethodInfo? RemoteDesktopConnectionLostMethod =
            typeof(VncSharpCore.RemoteDesktop).GetMethod("VncClientConnectionLost", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly MethodInfo? RemoteDesktopServerCutTextMethod =
            typeof(VncSharpCore.RemoteDesktop).GetMethod("VncServerCutText", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly EventInfo? VncClientUpdateEvent =
            typeof(VncSharpCore.VncClient).GetEvent("VncUpdate", BindingFlags.Public | BindingFlags.Instance);
        private static readonly Type? VncConnectEventArgsType =
            typeof(VncSharpCore.RemoteDesktop).Assembly.GetType("VncSharpCore.ConnectEventArgs");

        /// <summary>
        /// Attaches an already-authenticated <see cref="VncSharpCore.RfbProtocol"/> stream to
        /// <paramref name="vnc"/> and completes session initialization without loading
        /// VncSharpCore's missing embedded cursor resource (<c>Resources.vnccursor.cur</c>).
        /// Must run on the control's UI thread.
        /// </summary>
        private static void AttachAuthenticatedRfbSession(
            VncSharpCore.RemoteDesktop vnc,
            VncSharpCore.RfbProtocol rfb,
            int negotiatedMinorVersion,
            bool viewOnly,
            bool smartSizeEnabled)
        {
            HardStopVncClientWithoutHandle(vnc);

            RfbVerMajorField!.SetValue(rfb, 3);
            RfbVerMinorField!.SetValue(rfb, negotiatedMinorVersion);

            var vncClient = new VncSharpCore.VncClient();
            // Assign rfb BEFORE setting ViewOnly so VncDefaultInputPolicy binds the live RfbProtocol.
            VncClientRfbField!.SetValue(vncClient, rfb);
            vncClient.ViewOnly = viewOnly;

            var lostHandler = (EventHandler)Delegate.CreateDelegate(typeof(EventHandler), vnc, RemoteDesktopConnectionLostMethod!);
            var cutTextHandler = (EventHandler)Delegate.CreateDelegate(typeof(EventHandler), vnc, RemoteDesktopServerCutTextMethod!);
            vncClient.ConnectionLost += lostHandler;
            vncClient.ServerCutText += cutTextHandler;

            RemoteDesktopPasswordPendingField!.SetValue(vnc, false);
            RemoteDesktopVncField!.SetValue(vnc, vncClient);
            vnc.ViewOnly = viewOnly;
            vnc.Scaled = smartSizeEnabled;

            try
            {
                // 1. VncClient.Initialize — sends ClientInit, reads ServerInit, sets encodings & pixel format.
                vncClient.Initialize(vnc.BitsPerPixel, vnc.Depth);

                // 2. Set state = RuntimeState.Connected (2) without loading missing Resources.vnccursor.cur.
                object connectedState = RemoteDesktopStateField!.FieldType.IsEnum
                    ? Enum.ToObject(RemoteDesktopStateField.FieldType, 2)
                    : 2;
                RemoteDesktopStateField.SetValue(vnc, connectedState);
                vnc.Cursor = Cursors.Cross;

                // 3. SetupDesktop — creates the local desktop bitmap.
                RemoteDesktopSetupDesktopMethod!.Invoke(vnc, null);

                // 4. Refresh scroll bounds now that Framebuffer dimensions are populated, and fire ConnectComplete.
                object? fb = vncClient.Framebuffer;
                if (fb != null)
                {
                    int w = (int)(fb.GetType().GetProperty("Width")?.GetValue(fb) ?? 800);
                    int h = (int)(fb.GetType().GetProperty("Height")?.GetValue(fb) ?? 600);
                    string name = fb.GetType().GetProperty("DesktopName")?.GetValue(fb) as string ?? string.Empty;
                    object? args = Activator.CreateInstance(VncConnectEventArgsType!, w, h, name);
                    if (args != null)
                        RemoteDesktopOnConnectCompleteMethod!.Invoke(vnc, [args]);
                }

                object? policy = RemoteDesktopDesktopPolicyField!.GetValue(vnc);
                if (policy?.GetType().GetProperty("AutoScrollMinSize")?.GetValue(policy) is System.Drawing.Size minSize)
                {
                    vnc.AutoScrollMinSize = minSize;
                }

                // 5. Hook VncUpdate, ensure control window handle exists, and start the RFB update thread.
                Delegate updateDel = Delegate.CreateDelegate(VncClientUpdateEvent!.EventHandlerType!, vnc, RemoteDesktopVncUpdateMethod!);
                VncClientUpdateEvent.AddEventHandler(vncClient, updateDel);

                if (!vnc.IsHandleCreated)
                    _ = vnc.Handle;

                vncClient.StartUpdates();
            }
            catch (TargetInvocationException ex) when (ex.InnerException != null)
            {
                ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
            }
        }

        private static bool TestConnect(string hostName, int port, int timeoutMSec)
        {
            // Per-call connected TcpClient with no shared static state. The previous implementation
            // stored the BeginConnect result in static fields signalled by a static ManualResetEvent,
            // so a timed-out probe's orphaned callback could wake or clobber a concurrent probe's
            // result. CreateConnectedTcpClient throws TimeoutException on timeout (same contract) and
            // a SocketException on connection failure; the probe socket is closed immediately.
            using TcpClient tcpClient = ProxyClientUtilities.CreateConnectedTcpClient(hostName, port, timeoutMSec);
            return true;
        }

        private static bool _keyTablePatched;
        private static readonly System.Threading.Lock _patchLock = new();

        /// <summary>
        /// Patches the VncSharpCore KeyTranslationTable to add a missing entry for the Caps Lock key.
        /// Without this, pressing Caps Lock sends a 't' keypress to the remote because ToAscii()
        /// incorrectly maps VK_CAPITAL (0x14) when it is absent from the translation table.
        /// </summary>
        private static void PatchVncKeyTranslationTable()
        {
            lock (_patchLock)
            {
                if (_keyTablePatched) return;
                try
                {
                    var tableField = typeof(VncSharpCore.RemoteDesktop)
                        .GetField("KeyTranslationTable", BindingFlags.NonPublic | BindingFlags.Static);
                    if (tableField?.GetValue(null) is Dictionary<int, int> table)
                    {
                        const int VK_CAPITAL = 0x14;     // Windows virtual key code for Caps Lock
                        // 0xFFE5 is XK_Caps_Lock in X11's keysymdef.h. 0xFF20 is XK_Multi_key (compose).
                        const int XK_Caps_Lock = 0xFFE5;
                        table.TryAdd(VK_CAPITAL, XK_Caps_Lock);
                    }
                }
                catch (Exception ex)
                {
                    Runtime.MessageCollector.AddMessage(Messages.MessageClass.WarningMsg,
                        $"Failed to patch VncSharpCore KeyTranslationTable for Caps Lock fix: {ex.Message}", true);
                }
                _keyTablePatched = true;
            }
        }

        #endregion

        #region Private Events & Handlers

        private void VNCEvent_Connected(object sender, EventArgs e)
        {
            tmrReconnect.Enabled = false;
            _reconnectAttemptInProgress = false;
            if (ReconnectGroup != null)
            {
                if (!ReconnectGroup.IsDisposed)
                {
                    ReconnectGroup.DisposeReconnectGroup();
                }
                ReconnectGroup = null;
            }

            // Start keep-alive to prevent silent TCP drops through firewalls/NAT and
            // to prevent VNC server idle timeouts (issue #678).
            _keepAliveTimer.Enabled = true;

            Event_Connected(this);
            if (_vnc != null && _info != null)
                _vnc.AutoScroll = _info.VNCSmartSizeMode == SmartSizeMode.SmartSNo;
        }

        private void VNCEvent_Disconnected(object sender, EventArgs e)
        {
            _keepAliveTimer.Enabled = false;
            _reconnectAttemptInProgress = false;
            DisposeProxyTunnel();

            if (_lockKeyFilter != null)
            {
                Application.RemoveMessageFilter(_lockKeyFilter);
                _lockKeyFilter = null;
            }

            FrmMain.ClipboardChanged -= VNCEvent_ClipboardChanged;

            string logs = CleanupTraceListener();
            string msg = "VncSharpCore Disconnected.";
            if (!string.IsNullOrWhiteSpace(logs))
            {
                msg += Environment.NewLine + "Check Messages panel for details.";
                Runtime.MessageCollector.AddMessage(Messages.MessageClass.DebugMsg, "VNC Trace Logs for " + (_info?.Hostname ?? "Unknown") + ":" + Environment.NewLine + logs, false);
            }

            Event_Disconnected(sender is ProtocolBase ? sender : this, msg, null);

            if (Properties.OptionsAdvancedPage.Default.ReconnectOnDisconnect)
            {
                if (ReconnectGroup == null || ReconnectGroup.IsDisposed)
                {
                    ReconnectGroup = new ReconnectGroup();
                    ReconnectGroup.CloseClicked += Event_ReconnectGroupCloseClicked;
                    ReconnectGroup.Left = (int)((double)Control!.Width / 2 - (double)ReconnectGroup.Width / 2);
                    ReconnectGroup.Top = (int)((double)Control.Height / 2 - (double)ReconnectGroup.Height / 2);
                    ReconnectGroup.Parent = Control;
                    ReconnectGroup.Show();
                }

                tmrReconnect.Enabled = true;
            }
            else
            {
                Close();
            }
        }

        private void tmrReconnect_Tick(object? sender, EventArgs e)
        {
            try
            {
                if (ReconnectGroup == null || _vnc == null || _info == null || _reconnectAttemptInProgress) return;

                // Mark in-progress immediately on the UI thread to prevent re-entry.
                _reconnectAttemptInProgress = true;

                // Run the port probe (and reconnect if needed) on a background thread so that
                // PortScanner.IsPortOpen — which uses a blocking TcpClient with no timeout —
                // cannot freeze the UI when the VNC server (e.g. a VirtualBox VM) is temporarily
                // unreachable (OS TCP connect timeout on Windows is up to 20 seconds).
                var capturedInfo = _info;
                Task.Run(() => ProbeAndReconnectBG(capturedInfo));
            }
            catch (Exception ex)
            {
                _reconnectAttemptInProgress = false;
                DisposeProxyTunnel();
                Runtime.MessageCollector.AddExceptionMessage(
                    string.Format(CultureInfo.InvariantCulture, Language.AutomaticReconnectError, _info?.Hostname),
                    ex, Messages.MessageClass.WarningMsg, false);
            }
        }

        /// <summary>
        /// Runs on a background thread: probes the VNC server port and, if reachable and
        /// auto-reconnect is enabled, attempts to re-establish the VNC connection.
        /// Keeping these blocking network calls off the UI thread prevents the application
        /// from appearing frozen when the server is temporarily unreachable.
        /// </summary>
        private void ProbeAndReconnectBG(ConnectionInfo capturedInfo)
        {
            try
            {
                (string probeHost, int probePort) = GetReconnectProbeEndpoint(capturedInfo);
                bool srvReady = PortScanner.IsPortOpen(probeHost, Convert.ToString(probePort, CultureInfo.InvariantCulture));

                // ServerReady setter already handles InvokeRequired internally.
                if (ReconnectGroup != null)
                    ReconnectGroup.ServerReady = srvReady;

                if (!srvReady || ReconnectGroup == null || !ReconnectGroup.ReconnectWhenReady)
                {
                    _reconnectAttemptInProgress = false;
                    return;
                }

                // Server is reachable and reconnect is requested.
                SetupTraceListener();
                (string connectHost, int connectPort) = ResolveConnectionEndpoint();
                if (_vnc == null || _info == null) { _reconnectAttemptInProgress = false; return; }
                _vnc.VncPort = connectPort;
                bool viewOnly = _info.VNCViewOnly || Force.HasFlag(ConnectionInfo.Force.ViewOnly);
                ConnectAndAuthenticateVnc(_vnc, connectHost, connectPort, capturedInfo, viewOnly, isBackgroundReconnect: true);

                // Reconnect succeeded — perform UI-thread-only cleanup via BeginInvoke.
                var control = Control;
                if (control != null && !control.IsDisposed)
                {
                    control.BeginInvoke(new Action(() =>
                    {
                        try
                        {
                            tmrReconnect.Enabled = false;
                            if (ReconnectGroup != null && !ReconnectGroup.IsDisposed)
                                ReconnectGroup.DisposeReconnectGroup();
                            ReconnectGroup = null;

                            if (_vnc != null)
                            {
                                if (_lockKeyFilter != null)
                                    Application.RemoveMessageFilter(_lockKeyFilter);
                                _lockKeyFilter = new VncLockKeyFilter(_vnc);
                                Application.AddMessageFilter(_lockKeyFilter);
                            }

                            FrmMain.ClipboardChanged -= VNCEvent_ClipboardChanged;
                            if (_info?.VNCClipboardRedirect != false)
                                FrmMain.ClipboardChanged += VNCEvent_ClipboardChanged;
                        }
                        finally
                        {
                            _reconnectAttemptInProgress = false;
                        }
                    }));
                }
                else
                {
                    _reconnectAttemptInProgress = false;
                }
            }
            catch (VncAuthenticationException authEx) when (authEx.IsTerminalAuthFailure)
            {
                _reconnectAttemptInProgress = false;
                DisposeProxyTunnel();
                CleanupTraceListener();
                StopReconnectOnTerminalAuthFailure();
                Runtime.MessageCollector.AddMessage(
                    Messages.MessageClass.ErrorMsg,
                    string.Format(CultureInfo.InvariantCulture, Language.AutomaticReconnectError, capturedInfo.Hostname) +
                    Environment.NewLine + authEx.Message,
                    false);
            }
            catch (Exception ex)
            {
                _reconnectAttemptInProgress = false;
                DisposeProxyTunnel();
                CleanupTraceListener();
                Runtime.MessageCollector.AddExceptionMessage(
                    string.Format(CultureInfo.InvariantCulture, Language.AutomaticReconnectError, capturedInfo.Hostname),
                    ex, Messages.MessageClass.WarningMsg, false);
            }
        }

        private void StopReconnectOnTerminalAuthFailure()
        {
            var control = Control;
            if (control != null && !control.IsDisposed && control.IsHandleCreated)
            {
                control.BeginInvoke(new Action(() =>
                {
                    tmrReconnect.Enabled = false;
                    if (ReconnectGroup != null && !ReconnectGroup.IsDisposed)
                        ReconnectGroup.DisposeReconnectGroup();
                    ReconnectGroup = null;
                }));
            }
            else
            {
                tmrReconnect.Enabled = false;
            }
        }

        /// <summary>
        /// Fires every <see cref="VncKeepAliveIntervalMs"/> ms while connected.
        /// Sends a non-incremental FramebufferUpdateRequest so the TCP connection is not
        /// silently dropped by stateful firewalls or VNC server idle-timeout logic (issue #678).
        /// </summary>
        private void KeepAlive_Tick(object? sender, EventArgs e)
        {
            try
            {
                _vnc?.FullScreenUpdate();
            }
            catch
            {
                // Best-effort — if the connection is already gone, ConnectionLost will fire.
            }
        }

        private void VNCEvent_ClipboardChanged()
        {
            // Guard against calling VncSharpCore after the control handle is
            // destroyed — WriteClientCutText → OnConnectionLost → Invoke would
            // throw InvalidOperationException on a disposed control.
            if (_vnc != null && _vnc.IsHandleCreated && !_vnc.IsDisposed)
            {
                try { _vnc.FillServerClipboard(); }
                catch (Exception) when (!_vnc.IsHandleCreated || _vnc.IsDisposed) { /* control gone */ }
            }
        }

        #endregion

        #region Enums

        public enum Defaults
        {
            Port = 5900
        }

        public enum SpecialKeys
        {
            CtrlAltDel,
            CtrlEsc
        }

        public enum Compression
        {
            [LocalizedAttributes.LocalizedDescription(nameof(Language.NoCompression))]
            CompNone = 99,
            [Description("0")] Comp0 = 0,
            [Description("1")] Comp1 = 1,
            [Description("2")] Comp2 = 2,
            [Description("3")] Comp3 = 3,
            [Description("4")] Comp4 = 4,
            [Description("5")] Comp5 = 5,
            [Description("6")] Comp6 = 6,
            [Description("7")] Comp7 = 7,
            [Description("8")] Comp8 = 8,
            [Description("9")] Comp9 = 9
        }

        public enum Encoding
        {
            [Description("Raw")] EncRaw,
            [Description("RRE")] EncRRE,
            [Description("CoRRE")] EncCorre,
            [Description("Hextile")] EncHextile,
            [Description("Zlib")] EncZlib,
            [Description("Tight")] EncTight,
            [Description("ZlibHex")] EncZLibHex,
            [Description("ZRLE")] EncZRLE
        }

        public enum AuthMode
        {
            [LocalizedAttributes.LocalizedDescription(nameof(Language.Vnc))]
            AuthVNC,

            [LocalizedAttributes.LocalizedDescription(nameof(Language.Windows))]
            AuthWin
        }

        public enum ProxyType
        {
            [LocalizedAttributes.LocalizedDescription(nameof(Language.None))]
            ProxyNone,

            [LocalizedAttributes.LocalizedDescription(nameof(Language.Http))]
            ProxyHTTP,

            [LocalizedAttributes.LocalizedDescription(nameof(Language.Socks4))]
            ProxySocks4,

            [LocalizedAttributes.LocalizedDescription(nameof(Language.Socks4a))]
            ProxySocks4a,

            [LocalizedAttributes.LocalizedDescription(nameof(Language.Socks5))]
            ProxySocks5,

            [LocalizedAttributes.LocalizedDescription(nameof(Language.UltraVncRepeater))]
            ProxyUltra
        }

        public enum Colors
        {
            [LocalizedAttributes.LocalizedDescription(nameof(Language.Normal))]
            ColNormal = 0,
            [Description("8-bit")] Col8Bit = 8,
            [Description("16-bit")] Col16Bit = 16,
            [Description("32-bit")] Col32Bit = 32
        }

        public enum SmartSizeMode
        {
            [LocalizedAttributes.LocalizedDescription(nameof(Language.NoSmartSize))]
            SmartSNo,

            [LocalizedAttributes.LocalizedDescription(nameof(Language.Free))]
            SmartSFree,

            [LocalizedAttributes.LocalizedDescription(nameof(Language.Aspect))]
            SmartSAspect
        }

        #endregion
    }
}

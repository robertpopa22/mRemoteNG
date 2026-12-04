using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.Versioning;
using System.Threading;
using mRemoteNG.App;
using mRemoteNG.Messages;
using mRemoteNG.Resources.Language;

namespace mRemoteNG.Connection.Protocol.MSRA
{
    [SupportedOSPlatform("windows")]
    public class ProtocolMSRA : ExternalProcessProtocolBase
    {
        #region Private Fields

        private readonly ConnectionInfo _connectionInfo;

        #endregion

        #region Constructor

        public ProtocolMSRA(ConnectionInfo connectionInfo)
        {
            _connectionInfo = connectionInfo;
        }

        #endregion

        #region Public Methods

        public override bool Initialize()
        {
            return base.Initialize();
        }

        public override bool Connect()
        {
            try
            {
                Runtime.MessageCollector?.AddMessage(MessageClass.InformationMsg,
                    "Attempting to start MSRA connection.", true);

                // Validate connection info
                if (string.IsNullOrEmpty(_connectionInfo.Hostname))
                {
                    Runtime.MessageCollector?.AddMessage(MessageClass.ErrorMsg,
                        "Hostname is required for MSRA.", true);
                    return false;
                }

                // Start MSRA connection
                if (!StartMsraConnection())
                {
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector?.AddExceptionMessage(Language.ConnectionFailed, ex);
                return false;
            }
        }

        public override void Close()
        {
            try
            {
                if (_handle != IntPtr.Zero)
                {
                    try
                    {
                        NativeMethods.SendMessage(_handle, 0x0010, IntPtr.Zero, IntPtr.Zero); // WM_CLOSE
                    }
                    catch
                    {
                        // Ignore errors when closing by handle
                    }
                    _handle = IntPtr.Zero;
                }
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector?.AddExceptionMessage("Error closing MSRA connection.", ex);
            }

            base.Close();
        }

        #endregion

        #region Private Methods

        private bool StartMsraConnection()
        {
            try
            {
                string hostname = _connectionInfo.Hostname.Trim();
                
                // Validate hostname
                if (!IsValidHostname(hostname))
                {
                     Runtime.MessageCollector?.AddMessage(MessageClass.ErrorMsg,
                        "Invalid hostname format. Only alphanumeric characters, dashes, dots and underscores are allowed.", true);
                    return false;
                }

                string systemDirectory = Environment.GetFolderPath(Environment.SpecialFolder.System);
                string msraPath = Path.Combine(systemDirectory, "msra.exe");
                if (string.IsNullOrWhiteSpace(systemDirectory) || !File.Exists(msraPath))
                {
                    Runtime.MessageCollector?.AddMessage(MessageClass.ErrorMsg, "MSRA executable not found in the system directory.", true);
                    return false;
                }
                
                string arguments = $"/offerra \"{hostname}\"";

                Process launchedProcess = new()
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = msraPath,
                        Arguments = arguments,
                        UseShellExecute = false
                    }
                };

                launchedProcess.Start();

                try
                {
                    launchedProcess.WaitForInputIdle(5000); // Wait up to 5 seconds for input idle
                }
                catch
                {
                    // Ignore if WaitForInputIdle fails (e.g. process exited or not GUI)
                }

                // Wait for the MSRA window to appear
                if (!WaitForMsraWindow(launchedProcess))
                {
                    // MSRA might take some time or require user interaction; preserve standalone launch
                    // and track the started process only if it is still running and the tab is alive.
                    if (InterfaceControl is { IsDisposed: false })
                    {
                        try
                        {
                            if (!launchedProcess.HasExited)
                            {
                                _process = launchedProcess;
                                _process.Exited += ProcessExited;
                                _process.EnableRaisingEvents = true;
                            }
                            else
                            {
                                launchedProcess.Dispose();
                            }
                        }
                        catch (Exception ex) when (ex is InvalidOperationException or ObjectDisposedException or System.ComponentModel.Win32Exception)
                        {
                            launchedProcess.Dispose();
                        }
                    }
                    else
                    {
                        launchedProcess.Dispose();
                        return false;
                    }
                }

                base.Connect();
                return true;
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector?.AddExceptionMessage("Failed to start MSRA connection.", ex);
                return false;
            }
        }

        private static bool IsValidHostname(string hostname)
        {
            if (string.IsNullOrWhiteSpace(hostname)) return false;
            foreach (char c in hostname)
            {
                if (!char.IsLetterOrDigit(c) && c != '-' && c != '.' && c != '_')
                    return false;
            }
            return true;
        }

        private bool WaitForMsraWindow(Process launchedProcess)
        {
            const int maxWaitTimeMs = 10000;
            int launchedPid = launchedProcess.Id;

            IntPtr candidateHandle = PollMainWindowHandle(launchedProcess, 2000);
            if (candidateHandle == IntPtr.Zero)
            {
                candidateHandle = FindWindowByProcess(launchedProcess, 1000);
            }
            if (candidateHandle == IntPtr.Zero)
            {
                candidateHandle = FindWindowInDescendantProcesses(launchedPid, maxWaitTimeMs - 3000, maxDepth: 4);
            }

            if (candidateHandle == IntPtr.Zero)
            {
                return false;
            }

            if (!TryAttachAndTrackWindow(candidateHandle, launchedProcess, out _))
            {
                return false;
            }

            Resize(this, EventArgs.Empty);
            return true;
        }

        #endregion
    }
}

using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.Versioning;
using System.Threading;
using mRemoteNG.App;
using mRemoteNG.Messages;
using mRemoteNG.Resources.Language;

namespace mRemoteNG.Connection.Protocol.AnyDesk
{
    [SupportedOSPlatform("windows")]
    public class ProtocolAnyDesk : ExternalProcessProtocolBase
    {
        #region Private Fields

        private readonly ConnectionInfo _connectionInfo;
        private const string DefaultAnydeskPath = @"C:\Program Files (x86)\AnyDesk\AnyDesk.exe";
        private const string AlternateAnydeskPath = @"C:\Program Files\AnyDesk\AnyDesk.exe";

        #endregion

        #region Constructor

        public ProtocolAnyDesk(ConnectionInfo connectionInfo)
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
                    "Attempting to start AnyDesk connection.", true);

                // Validate AnyDesk installation
                string? anydeskPath = FindAnydeskExecutable();
                if (string.IsNullOrEmpty(anydeskPath))
                {
                    Runtime.MessageCollector?.AddMessage(MessageClass.ErrorMsg,
                        "AnyDesk is not installed. Please install AnyDesk to use this protocol.", true);
                    return false;
                }

                // Validate the executable path to prevent command injection
                Tools.PathValidator.ValidateExecutablePathOrThrow(anydeskPath, nameof(anydeskPath));

                // Validate connection info
                if (string.IsNullOrEmpty(_connectionInfo.Hostname))
                {
                    Runtime.MessageCollector?.AddMessage(MessageClass.ErrorMsg,
                        "AnyDesk ID is required in the Hostname field.", true);
                    return false;
                }

                // Start AnyDesk connection
                if (!StartAnydeskConnection(anydeskPath))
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
                // Also try to close by window handle if we have it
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
                Runtime.MessageCollector?.AddExceptionMessage("Error closing AnyDesk connection.", ex);
            }

            base.Close();
        }

        #endregion

        #region Private Methods

        private static string? FindAnydeskExecutable()
        {
            // Check common installation paths
            if (File.Exists(DefaultAnydeskPath))
            {
                return DefaultAnydeskPath;
            }

            if (File.Exists(AlternateAnydeskPath))
            {
                return AlternateAnydeskPath;
            }

            // Check if it's in PATH
            string? pathVariable = Environment.GetEnvironmentVariable("PATH");
            if (pathVariable != null)
            {
                var paths = pathVariable.Split(Path.PathSeparator);
                foreach (var path in paths)
                {
                    var exePath = Path.Combine(path.Trim(), "AnyDesk.exe");
                    if (File.Exists(exePath))
                    {
                        return exePath;
                    }
                }
            }

            return null;
        }

        private bool StartAnydeskConnection(string anydeskPath)
        {
            try
            {
                // Build AnyDesk arguments
                // Format: AnyDesk.exe [ID|alias@ad] [options]
                // Hostname field contains the AnyDesk ID (e.g., 123456789 or alias@ad)
                // Username field is optional and not used in the CLI (reserved for future use)
                // Password field is piped via stdin when --with-password flag is used
                string anydeskId = _connectionInfo.Hostname.Trim();

                // Validate AnyDesk ID to prevent command injection
                // AnyDesk IDs are numeric or alphanumeric with @ and - characters for aliases
                if (!IsValidAnydeskId(anydeskId))
                {
                    Runtime.MessageCollector?.AddMessage(MessageClass.ErrorMsg,
                        "Invalid AnyDesk ID format. Only alphanumeric characters, @, -, _, and . are allowed.", true);
                    return false;
                }

                string arguments = anydeskId;

                // Add --with-password flag if password is provided
                bool hasPassword = !string.IsNullOrEmpty(_connectionInfo.Password);
                if (hasPassword)
                {
                    arguments += " --with-password";
                }

                // Add --plain flag to minimize UI (optional)
                arguments += " --plain";

                Runtime.MessageCollector?.AddMessage(MessageClass.InformationMsg,
                    $"Starting AnyDesk with ID: {anydeskId}", true);

                // If password is provided, we need to pipe it to AnyDesk
                if (hasPassword)
                {
                    return StartAnydeskWithPassword(anydeskPath, arguments);
                }
                else
                {
                    return StartAnydeskWithoutPassword(anydeskPath, arguments);
                }
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector?.AddExceptionMessage("Failed to start AnyDesk connection.", ex);
                return false;
            }
        }

        private static bool IsValidAnydeskId(string anydeskId)
        {
            if (string.IsNullOrWhiteSpace(anydeskId))
                return false;

            // AnyDesk IDs can be:
            // - Pure numeric (e.g., 123456789)
            // - Alphanumeric with @ for aliases (e.g., alias@ad)
            // - May contain hyphens and underscores in aliases
            // Reject any characters that could be used for command injection
            foreach (char c in anydeskId)
            {
                if (!char.IsLetterOrDigit(c) && c != '@' && c != '-' && c != '_' && c != '.')
                {
                    return false;
                }
            }

            return true;
        }

        private bool StartAnydeskWithPassword(string anydeskPath, string arguments)
        {
            try
            {
                // Start AnyDesk and pipe the password directly to stdin
                // This avoids command injection vulnerabilities from using PowerShell
                Process launchedProcess = new()
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = anydeskPath,
                        Arguments = arguments,
                        UseShellExecute = false,
                        CreateNoWindow = false,
                        RedirectStandardOutput = false,
                        RedirectStandardError = false,
                        RedirectStandardInput = true
                    }
                };

                launchedProcess.Start();

                // Write the password to stdin and close the stream
                // AnyDesk expects the password on stdin when --with-password is used
                try
                {
                    if (launchedProcess.StandardInput != null)
                    {
                        launchedProcess.StandardInput.WriteLine(_connectionInfo.Password);
                        launchedProcess.StandardInput.Close();
                    }
                }
                catch (Exception ex)
                {
                    Runtime.MessageCollector?.AddMessage(MessageClass.WarningMsg,
                        $"Failed to send password to AnyDesk: {ex.Message}", true);
                }

                // Wait for the AnyDesk window to appear
                if (!WaitForAnydeskWindow(launchedProcess))
                {
                    Runtime.MessageCollector?.AddMessage(MessageClass.WarningMsg,
                        "AnyDesk window did not appear within the expected time.", true);
                    return false;
                }

                base.Connect();
                return true;
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector?.AddExceptionMessage("Failed to start AnyDesk with password.", ex);
                return false;
            }
        }

        private bool StartAnydeskWithoutPassword(string anydeskPath, string arguments)
        {
            try
            {
                Process launchedProcess = new()
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = anydeskPath,
                        Arguments = arguments,
                        UseShellExecute = false // Changed to false for better security
                    }
                };

                launchedProcess.Start();

                // Wait for the AnyDesk window to appear
                if (!WaitForAnydeskWindow(launchedProcess))
                {
                    Runtime.MessageCollector?.AddMessage(MessageClass.WarningMsg,
                        "AnyDesk window did not appear within the expected time.", true);
                    return false;
                }

                base.Connect();
                return true;
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector?.AddExceptionMessage("Failed to start AnyDesk connection.", ex);
                return false;
            }
        }

        private bool WaitForAnydeskWindow(Process launchedProcess)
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
                launchedProcess.Dispose();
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

        #region Enumerations

        public enum Defaults
        {
            Port = 0 // AnyDesk doesn't use a traditional port from the client side
        }

        #endregion
    }
}

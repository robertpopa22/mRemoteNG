using Microsoft.Win32;
using Newtonsoft.Json.Linq;
using System;
using System.Linq;
using System.Net.Http;
using System.Runtime.Versioning;
using System.Threading.Tasks;
using mRemoteNG.App.Info;

namespace mRemoteNG.DotNet.Update
{
    [SupportedOSPlatform("windows")]
    public static class DotNetRuntimeCheck
    {
        public const string RequiredDotnetVersion = "11.0";
        private const string ReleaseFeedUrl = "https://dotnetcli.blob.core.windows.net/dotnet/release-metadata/releases-index.json";

        #region Installed Version Check
        /// <summary>
        /// Highest registered Windows Desktop runtime for this process and channel.
        /// This is informational only. A ZIP installation may have no registry entry.
        /// </summary>
        [SupportedOSPlatform("windows")]
        public static string? GetLatestDotNetRuntimeVersion()
        {
            using RegistryKey machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32);
            using RegistryKey? key = machine.OpenSubKey(
                $@"SOFTWARE\dotnet\Setup\InstalledVersions\{GeneralAppInfo.ProcessPlatform}\sharedfx\Microsoft.WindowsDesktop.App");
            return LatestDesktopVersion(key?.GetValueNames());
        }

        internal static string? LatestDesktopVersion(string[]? names)
        {
            return names?.Where(name => name.StartsWith(RequiredDotnetVersion + ".", StringComparison.Ordinal))
                .Select(name => Version.TryParse(name, out var version) ? version : null)
                .Max()?.ToString();
        }

        #endregion Installed Version Check
        #region Latest Online Version Check
        public static async Task<(string latestRuntimeVersion, string downloadUrl)> GetLatestAvailableDotNetVersionAsync()
        {
            try
            {
                using var httpClient = new HttpClient();
                httpClient.DefaultRequestHeaders.Add("User-Agent", "DotNetRuntimeChecker");

                string jsonContent = await httpClient.GetStringAsync(ReleaseFeedUrl);
                JObject releasesIndex = JObject.Parse(jsonContent);

                // Find the entry for .NET matching RequiredDotnetVersion
                JToken? dotnetEntry = releasesIndex["releases-index"]?.FirstOrDefault(entry => entry["channel-version"]?.ToString() == RequiredDotnetVersion);

                if (dotnetEntry != null && dotnetEntry["latest-runtime"] != null)
                {
                    string? latestRuntimeVersion = dotnetEntry["latest-runtime"]?.ToString();
                    string arch = GeneralAppInfo.ProcessPlatform;
                    if (!string.IsNullOrEmpty(latestRuntimeVersion))
                    {
                        // Construct the download URL using the latest version
                        string downloadUrl = $"https://dotnet.microsoft.com/en-us/download/dotnet/thank-you/runtime-desktop-{latestRuntimeVersion}-windows-{arch}-installer";
                        return (latestRuntimeVersion, downloadUrl);
                    }
                }

                return ("Unknown", "");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error fetching latest version: {ex.Message}");
                return ("Unknown", "");
            }
        }
        #endregion Latest Online Version Check
    }
}

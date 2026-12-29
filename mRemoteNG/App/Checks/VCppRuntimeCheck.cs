using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Runtime.Versioning;
using mRemoteNG.App.Info;

namespace mRemoteNG.App.Update
{
    public static class VCppRuntimeCheck
    {
        internal static string RuntimeKey(string platform) =>
            $@"SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\{platform}";

        internal static string DownloadUrl(string platform) => $"https://aka.ms/vc14/vc_redist.{platform}.exe";

        [SupportedOSPlatform("windows")]
        public static IList<string> GetInstalledVcRedistVersions()
        {
            // The unified v14 redistributable keeps the 14.0 registry key across VS releases.
            // Select the registry view explicitly, including for an emulated 32-bit process.
            string path = RuntimeKey(GeneralAppInfo.ProcessPlatform);
            foreach (var view in new[] { RegistryView.Registry32, RegistryView.Registry64 })
            {
                if (view == RegistryView.Registry64 && !Environment.Is64BitOperatingSystem) continue;
                using RegistryKey machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
                using RegistryKey? key = machine.OpenSubKey(path);
                if (key?.GetValue("Installed") is 1)
                    return [key.GetValue("Version") as string ?? "14.0"];
            }

            return [];
        }
    }
}

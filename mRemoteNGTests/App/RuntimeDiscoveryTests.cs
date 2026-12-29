using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using mRemoteNG.App.Info;
using mRemoteNG.App.Update;
using mRemoteNG.DotNet.Update;
using NUnit.Framework;

namespace mRemoteNGTests.App
{
    [TestFixture]
    public class RuntimeDiscoveryTests
    {
        [Test]
        public void DesktopRuntimeSelectsHighestNumericPatchFromRequiredChannel()
        {
            string channel = DotNetRuntimeCheck.RequiredDotnetVersion;
            Assert.That(DotNetRuntimeCheck.LatestDesktopVersion(
                ["10.0.99", $"{channel}.9", $"{channel}.10", $"{channel}.12-preview", "12.0.1"]),
                Is.EqualTo($"{channel}.10"));
            Assert.That(DotNetRuntimeCheck.LatestDesktopVersion(["10.0.99", "invalid"]), Is.Null);
            Assert.That(DotNetRuntimeCheck.LatestDesktopVersion(null), Is.Null);
        }

        [Test]
        public void InstalledDesktopRuntimeReflectsRegisteredVersionsForThisProcess()
        {
            using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32);
            using var desktop = machine.OpenSubKey(
                $@"SOFTWARE\dotnet\Setup\InstalledVersions\{GeneralAppInfo.ProcessPlatform}\sharedfx\Microsoft.WindowsDesktop.App");
            Version? latest = null;
            foreach (string value in desktop?.GetValueNames() ?? [])
            {
                if (Version.TryParse(value, out var version) && string.Equals(version.ToString(2), DotNetRuntimeCheck.RequiredDotnetVersion, StringComparison.Ordinal)
                    && (latest == null || version > latest))
                    latest = version;
            }

            Assert.That(DotNetRuntimeCheck.GetLatestDotNetRuntimeVersion(), Is.EqualTo(latest?.ToString()));
        }

        [Test]
        public void VisualCppDetectionUsesOnlyInstalledRuntimesForThisArchitecture()
        {
            var installed = new List<string>();
            foreach (var view in new[] { RegistryView.Registry32, RegistryView.Registry64 })
            {
                using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
                using var runtime = machine.OpenSubKey(VCppRuntimeCheck.RuntimeKey(GeneralAppInfo.ProcessPlatform));
                if (runtime?.GetValue("Installed") is 1)
                    installed.Add(runtime.GetValue("Version") as string ?? "14.0");
            }

            var reported = VCppRuntimeCheck.GetInstalledVcRedistVersions();
            if (installed.Count == 0)
                Assert.That(reported, Is.Empty);
            else
                Assert.That(reported, Is.EqualTo(new[] { installed[0] }));
        }

        [Test]
        public void UnknownArchitectureCannotSelectAnIncompatibleDownload()
        {
            Assert.Throws<PlatformNotSupportedException>(() => GeneralAppInfo.PlatformName(Architecture.Wasm));
        }

        [Test]
        public void UserAgentReportsTheProcessArchitectureOrWow64()
        {
            string platform = Environment.Is64BitOperatingSystem && !Environment.Is64BitProcess
                ? "WOW64" : GeneralAppInfo.ProcessPlatform;
            Assert.That(GeneralAppInfo.UserAgent, Does.Contain($"; {platform}; "));
        }
    }
}

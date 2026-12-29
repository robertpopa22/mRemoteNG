using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;
using mRemoteNG.App.Info;
using mRemoteNG.App.Update;
using System.Text.Json;
using System.Threading.Tasks;
using NUnit.Framework;

namespace mRemoteNGTests.App
{
    /// <summary>
    /// Asserts that every assembly the application declares it needs at runtime is actually present
    /// in the layout that ships.
    ///
    /// This matters here more than in a normal project. mRemoteNG does not keep its dependencies
    /// beside the executable: the build moves most of them into an <c>Assemblies\</c> subdirectory
    /// and a custom <c>AssemblyResolve</c> handler finds them there. That is a arrangement where a
    /// newly added package can resolve perfectly during development — the SDK output has it — and
    /// then throw <c>FileNotFoundException</c> on a user's machine because the copy step never
    /// learned about it. #150 was exactly that shape of failure.
    ///
    /// The oracle is deps.json, which is the build's own statement of what it expects to load, so
    /// this cannot drift out of date the way a hand-written expected-file list would.
    /// </summary>
    [TestFixture]
    public class ShippedAssemblyLayoutTests
    {
        private static string? FindApplicationOutput()
        {
            // Walk up from the test binary to the repository root, then into the app's output.
            DirectoryInfo? dir = new(TestContext.CurrentContext.TestDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "mRemoteNG")))
                dir = dir.Parent;

            if (dir == null)
                return null;

            string candidate = Path.Combine(dir.FullName, "mRemoteNG", "bin", GeneralAppInfo.ProcessPlatform, "Release");
            return File.Exists(Path.Combine(candidate, "mRemoteNG.deps.json")) ? candidate : null;
        }

        [TestCase(Architecture.X86, "x86")]
        [TestCase(Architecture.X64, "x64")]
        [TestCase(Architecture.Arm64, "arm64")]
        public void RuntimePrerequisitesMatchProcessArchitecture(Architecture processArchitecture, string expected)
        {
            string platform = GeneralAppInfo.PlatformName(processArchitecture);
            Assert.That(platform, Is.EqualTo(expected));
            Assert.That(VCppRuntimeCheck.RuntimeKey(platform), Does.EndWith(@"\VC\Runtimes\" + expected));
            Assert.That(VCppRuntimeCheck.DownloadUrl(platform), Is.EqualTo($"https://aka.ms/vc14/vc_redist.{expected}.exe"));
        }

        [Test]
        public void TestHostAndShippedApplicationUseTheSameArchitecture()
        {
            string? output = FindApplicationOutput();
            if (output == null)
                Assert.Ignore("Application output not found — run build.ps1 first.");

            var expected = RuntimeInformation.ProcessArchitecture switch
            {
                Architecture.Arm64 => Machine.Arm64,
                Architecture.X64 => Machine.Amd64,
                Architecture.X86 => Machine.I386,
                _ => throw new PlatformNotSupportedException()
            };
            foreach (string file in new[] { "mRemoteNG.exe", "mRemoteNG.dll", "PuTTYNG.exe", Path.Combine("Resources", "PuTTYNG.exe") })
            {
                using var stream = File.OpenRead(Path.Combine(output!, file));
                using var pe = new PEReader(stream);
                Assert.That(pe.PEHeaders.CoffHeader.Machine, Is.EqualTo(expected), file);
            }
        }

        private static IEnumerable<string> DeclaredRuntimeAssemblies(string depsJsonPath)
        {
            using FileStream stream = File.OpenRead(depsJsonPath);
            using JsonDocument document = JsonDocument.Parse(stream);

            if (!document.RootElement.TryGetProperty("targets", out JsonElement targets))
                yield break;

            foreach (JsonProperty target in targets.EnumerateObject())
            {
                foreach (JsonProperty library in target.Value.EnumerateObject())
                {
                    if (!library.Value.TryGetProperty("runtime", out JsonElement runtime))
                        continue;

                    foreach (JsonProperty asset in runtime.EnumerateObject())
                    {
                        string file = asset.Name.Split('/').Last();
                        if (file.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                            yield return file;
                    }
                }
            }
        }

        [Test]
        public async Task VersionSwitchPrintsTheShippedVersionWithoutStartingTheUi()
        {
            string? output = FindApplicationOutput();
            if (output == null)
                Assert.Ignore("Application output not found — run build.ps1 first.");

            string app = Path.Combine(output!, "mRemoteNG.exe");
            string? expected = FileVersionInfo.GetVersionInfo(app).ProductVersion;
            Assert.That(expected, Is.Not.Null.And.Not.Empty);

            using Process process = new()
            {
                StartInfo = new ProcessStartInfo(app, "--version")
                {
                    WorkingDirectory = output!,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                }
            };
            process.Start();
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(15000))
            {
                process.Kill();
                Assert.Fail("--version did not exit within 15 seconds.");
            }

            Assert.That(process.ExitCode, Is.Zero, await stderr);
            Assert.That((await stdout).Trim(), Is.EqualTo(expected));
        }

        [Test]
        public void EveryDeclaredRuntimeAssemblyIsPresentInTheShippedLayout()
        {
            string? output = FindApplicationOutput();
            if (output == null)
                Assert.Ignore("Application output not found — run build.ps1 first.");

            string depsJson = Path.Combine(output!, "mRemoteNG.deps.json");
            HashSet<string> declared = new(DeclaredRuntimeAssemblies(depsJson),
                                           StringComparer.OrdinalIgnoreCase);

            Assert.That(declared, Is.Not.Empty, "deps.json declared no runtime assemblies");

            // Both places the resolver looks: beside the executable, and in Assemblies\.
            HashSet<string> present = new(StringComparer.OrdinalIgnoreCase);
            foreach (string dir in new[] { output!, Path.Combine(output!, "Assemblies") })
            {
                if (Directory.Exists(dir))
                    present.UnionWith(Directory.GetFiles(dir, "*.dll").Select(Path.GetFileName)!);
            }

            List<string> missing = declared.Except(present, StringComparer.OrdinalIgnoreCase)
                                           .OrderBy(x => x, StringComparer.Ordinal)
                                           .ToList();

            Assert.That(missing, Is.Empty,
                        "assemblies the build says it needs are absent from the shipped layout — "
                        + "these resolve during development and throw FileNotFoundException on a "
                        + "user's machine (#150): " + string.Join(", ", missing));
        }

        [Test]
        public void TheAssembliesSubdirectoryIsPopulated()
        {
            // If the copy step silently stops running, the previous test would still pass whenever
            // everything happens to sit beside the executable. This pins the arrangement the
            // resolver is written for.
            string? output = FindApplicationOutput();
            if (output == null)
                Assert.Ignore("Application output not found — run build.ps1 first.");

            string assemblies = Path.Combine(output!, "Assemblies");
            Assert.That(Directory.Exists(assemblies), Is.True,
                        "the Assemblies subdirectory is missing — the custom AssemblyResolve "
                        + "handler has nowhere to look");
            Assert.That(Directory.GetFiles(assemblies, "*.dll"), Is.Not.Empty);
        }
    }
}

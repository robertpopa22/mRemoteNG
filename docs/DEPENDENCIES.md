# Community Edition dependency audit

**24 December 2026 · Development source.** The application targets .NET 10 for Windows. These versions describe the local source and restored packages. Released binaries have their own contents.

[Central versions](../Directory.Packages.props) · [Application](../mRemoteNG/mRemoteNG.csproj) · [Installer](../mRemoteNGInstaller/mRemoteNGInstaller.wixproj) · [Mutation tool](../tests/mutation/.config/dotnet-tools.json)

## Results

The inventory combines the six solution projects, both mutation projects, WiX and the Stryker tool manifest. It contains **108 distinct IDs**. The application project resolves 62 NuGet packages, including transitive and build-only references. Of 46 directly referenced package IDs in the solution and mutation projects, 21 changed version. The inventory includes tools that are absent from the installed payload.

Compared with `4cd9e886e`, 67 versions changed, 37 stayed the same and four packages entered the graph. Fourteen previous entries are absent, including six unused central pins. SqlClient 8 dropped the previous IdentityModel dependency chain. The application had one unused namespace import from that chain. Windows Desktop supplies DirectoryServices. The two Chromium runtime update entries matched no references.

NuGet reported six distinct advisories before the update. The refreshed solution, installer and mutation project returned no known advisory or deprecation matches for their direct or transitive packages on the audit date. The feed covers known issues in indexed packages. Native binaries and deployed environments require separate checks.

| Package | Before | Resolved | Original advisory references |
| --- | --- | --- | --- |
| log4net | 3.5.0 | 3.6.0 | [834f](https://github.com/advisories/GHSA-834f-w75c-wxm6), [jqh7](https://github.com/advisories/GHSA-jqh7-qm7m-vcgg), [qwr2](https://github.com/advisories/GHSA-qwr2-h49j-j5m8) |
| Microsoft.Bcl.Cryptography | 10.0.12 | 10.0.16 | [jhxf](https://github.com/advisories/GHSA-jhxf-6qff-p2jg) |
| System.Security.Cryptography.Pkcs | 9.0.18 | 10.0.16 | [2fmv](https://github.com/advisories/GHSA-2fmv-rv2c-59x7), [846f](https://github.com/advisories/GHSA-846f-f764-76mx) |

## Version choices

* **28 platform packages** stay on 10.0.16, the [serviced .NET 10 LTS line](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core). NuGet also lists 11.0.1. The target framework and runtime prerequisite remain .NET 10. Two new I/O dependencies already require version 11 packages and resolve to 11.0.1 on that target.
* **Microsoft.ApplicationInsights** comes from [Microsoft.Testing.Extensions.Telemetry](https://www.nuget.org/packages/Microsoft.Testing.Extensions.Telemetry/2.5.3) in the test runner. Keep its requested 2.23.0 line instead of forcing the 3.2.0 API into the test host. The application graph does not include that telemetry dependency.
* **PuTTYNG** is the project's [custom build](https://github.com/robertpopa22/PuTTYNG) based on PuTTY 0.85. Both checked-in copies match the binary from `aeea728c7` (SHA-256 `bb53cc0d204f943dcb2639b505a7825411413500d75063932e4295fd7d9cc784`). The [other PuTTYNG distribution](https://github.com/mRemoteNG/PuTTYNG/releases) has its own patches and binary identity.
* **Native and optional components.** Windows provides the RDP ActiveX control. WebView2's NuGet SDK and the installed browser runtime have separate lifecycles. External clients, Windows features and installed runtimes are machine-specific. The app ships VncSharpCore via NuGet. The old `References/VncSharp.dll` has no project reference. The legacy T4 helper uses Visual Studio interop only at design time. Neither loose DLL was in the x64 output.
* **Documentation** uses [Sphinx 9.2.0 and the Read the Docs theme 3.1.1](../mRemoteNGDocumentation/requirements.txt). Build and review services, workstation software and hosted CI actions are outside the application package graph.

## Local verification

* Clean Release builds of the framework-dependent solution completed with zero warnings on x64, x86 and ARM64. The initial x64 build emitted 8 C# compiler warnings and 75 analyzer warnings (22 .NET, 35 Meziantou and 18 Roslynator). The x64 suite passed 4,233 of 4,233 tests.
* The x64 Debug build also had zero compiler and analyzer warnings. MSBuild separately reported 78 instances of MSB3305 when importing the Windows RDP control's `get_UIParentWindowHandle` accessor. The application sets the handle through dynamic dispatch and does not call the getter. Debug keeps these import diagnostics visible. Release already uses `ResolveComReferenceSilent`.
* The x64 Windows guest passed 14 of 14 selected UI scenarios, including startup, Quick Connect and the About page. The guest used its own .NET 10.0.11 runtime. Updating a project reference does not patch an installed runtime.
* The WiX 7.0.1 build produced an x64 MSI. ICE61 flags the deliberate same-version upgrade policy described in [Package.wxs](../mRemoteNGInstaller/Package.wxs). The isolated guest passed installation, a same-version upgrade that replaced the application DLL, startup and uninstall.
* The [Stryker pilot](FREE-VERIFICATION.md#strykernet-mutation-pilot) covers three modules. Sphinx built the documentation with warnings treated as errors.

## Repeat the checks

Use a clean Windows checkout with Visual Studio Build Tools and the .NET 10 SDK. Run the full build, then inspect all three restore roots against [NuGet.org](https://api.nuget.org/v3/index.json). See [NuGet auditing](https://learn.microsoft.com/en-us/nuget/concepts/auditing-packages) for the limits of the feed.

```powershell
foreach ($arch in 'x86', 'ARM64', 'x64') {
    pwsh -NoProfile -File ./build.ps1 -Rebuild -Arch $arch
    if ($LASTEXITCODE) { throw "Build failed for $arch" }
}
pwsh -NoProfile -File ./run-tests.ps1 -Headless -NoBuild
$roots = 'mRemoteNG.sln', 'tests/mutation/mRemoteNGMutationTests.csproj', 'mRemoteNGInstaller/mRemoteNGInstaller.wixproj'
foreach ($project in $roots) {
    dotnet restore $project -p:NuGetAuditMode=all
    foreach ($check in '--vulnerable', '--deprecated', '--outdated') {
        dotnet list $project package --no-restore --include-transitive $check --source https://api.nuget.org/v3/index.json
    }
}
```

## Resolved inventory

The **Before** column includes the previous central pins and tool manifests. A dash in **Newer** means the stable NuGet feed listed no higher release on the audit date. Scopes identify projects that restore each package.

| NuGet ID | Before | Resolved | Newer | Reference | Scope |
| --- | --- | --- | --- | --- | --- |
| [AWSSDK.Core](https://www.nuget.org/packages/AWSSDK.Core/4.1.100.3) | 4.0.102.8 | 4.1.100.3 | — | Direct | App, Connector, Tests, UI tests |
| [AWSSDK.EC2](https://www.nuget.org/packages/AWSSDK.EC2/4.1.103) | 4.0.126.2 | 4.1.103 | — | Direct | App, Connector, Tests, UI tests |
| [AWSSDK.Extensions.Numerics](https://www.nuget.org/packages/AWSSDK.Extensions.Numerics/4.1.100) | — | 4.1.100 | — | Transitive | App, Connector, Tests, UI tests |
| [Ben.Demystifier](https://www.nuget.org/packages/Ben.Demystifier/0.4.1) | 0.4.1 | 0.4.1 | — | Direct | App, Tests, UI tests |
| [BouncyCastle.Cryptography](https://www.nuget.org/packages/BouncyCastle.Cryptography/2.7.0) | 2.7.0 | 2.7.0 | — | Direct | App, Connector, Tests, UI tests |
| [Castle.Core](https://www.nuget.org/packages/Castle.Core/5.2.1) | 5.2.1 | 5.2.1 | — | Direct | App, Tests, UI tests |
| [ConsoleControl](https://www.nuget.org/packages/ConsoleControl/1.3.0) | 1.3.0 | 1.3.0 | — | Direct | App, Tests, UI tests |
| [ConsoleControlAPI](https://www.nuget.org/packages/ConsoleControlAPI/1.3.0) | 1.3.0 | 1.3.0 | — | Pinned transitive | App, Tests, UI tests |
| [coverlet.collector](https://www.nuget.org/packages/coverlet.collector/10.1.1) | 10.1.0 | 10.1.1 | — | Direct | Tests |
| [Cucumber.CucumberExpressions](https://www.nuget.org/packages/Cucumber.CucumberExpressions/20.2.0) | 17.1.0 | 20.2.0 | — | Pinned transitive | UI tests |
| [Cucumber.HtmlFormatter](https://www.nuget.org/packages/Cucumber.HtmlFormatter/25.0.1) | 22.2.0 | 25.0.1 | — | Pinned transitive | UI tests |
| [Cucumber.Messages](https://www.nuget.org/packages/Cucumber.Messages/35.0.0) | 34.2.1 | 35.0.0 | — | Direct | App, Tests, UI tests |
| [DockPanelSuite](https://www.nuget.org/packages/DockPanelSuite/3.1.1) | 3.1.1 | 3.1.1 | — | Direct | App, Tests, UI tests |
| [DockPanelSuite.ThemeVS2005](https://www.nuget.org/packages/DockPanelSuite.ThemeVS2005/3.1.1) | 3.1.1 | 3.1.1 | — | Direct | App, Tests, UI tests |
| [DockPanelSuite.ThemeVS2015](https://www.nuget.org/packages/DockPanelSuite.ThemeVS2015/3.1.1) | 3.1.1 | 3.1.1 | — | Direct | App, Tests, UI tests |
| [dotnet-stryker](https://www.nuget.org/packages/dotnet-stryker/5.2.0) | 5.1.0 | 5.2.0 | — | Tool | Mutation tool |
| [FlaUI.Core](https://www.nuget.org/packages/FlaUI.Core/5.0.0) | 5.0.0 | 5.0.0 | — | Direct | UI tests |
| [FlaUI.UIA3](https://www.nuget.org/packages/FlaUI.UIA3/5.0.0) | 5.0.0 | 5.0.0 | — | Direct | UI tests |
| [Gherkin](https://www.nuget.org/packages/Gherkin/43.1.2) | 42.0.1 | 43.1.2 | — | Direct | UI tests |
| [Google.Apis](https://www.nuget.org/packages/Google.Apis/1.80.0) | 1.77.0 | 1.80.0 | — | Pinned transitive | App, Tests, UI tests |
| [Google.Apis.Auth](https://www.nuget.org/packages/Google.Apis.Auth/1.80.0) | 1.77.0 | 1.80.0 | — | Pinned transitive | App, Tests, UI tests |
| [Google.Apis.Core](https://www.nuget.org/packages/Google.Apis.Core/1.80.0) | 1.77.0 | 1.80.0 | — | Pinned transitive | App, Tests, UI tests |
| [Google.Apis.Drive.v3](https://www.nuget.org/packages/Google.Apis.Drive.v3/1.79.0.4357) | 1.77.0.4276 | 1.79.0.4357 | — | Direct | App, Tests, UI tests |
| [Google.Protobuf](https://www.nuget.org/packages/Google.Protobuf/3.37.1) | 3.36.2 | 3.37.1 | — | Direct | App, Tests, UI tests |
| [Interop.UIAutomationClient](https://www.nuget.org/packages/Interop.UIAutomationClient/10.19041.0) | 10.19041.0 | 10.19041.0 | — | Transitive | UI tests |
| [K4os.Compression.LZ4](https://www.nuget.org/packages/K4os.Compression.LZ4/1.3.10) | 1.3.8 | 1.3.10 | — | Pinned transitive | App, Tests, UI tests |
| [K4os.Compression.LZ4.Streams](https://www.nuget.org/packages/K4os.Compression.LZ4.Streams/1.3.10) | 1.3.8 | 1.3.10 | — | Pinned transitive | App, Tests, UI tests |
| [K4os.Hash.xxHash](https://www.nuget.org/packages/K4os.Hash.xxHash/1.0.8) | 1.0.8 | 1.0.8 | — | Transitive | App, Tests, UI tests |
| [LiteDB](https://www.nuget.org/packages/LiteDB/5.0.21) | 5.0.21 | 5.0.21 | — | Direct | App, Tests, UI tests |
| [log4net](https://www.nuget.org/packages/log4net/3.6.0) | 3.5.0 | 3.6.0 | — | Direct | App, Tests, UI tests |
| [Meziantou.Analyzer](https://www.nuget.org/packages/Meziantou.Analyzer/3.0.362) | 3.0.291 | 3.0.362 | — | Direct | App, Connector, Mutation, Plugin, Tests, Tree, UI tests |
| [Microsoft-WindowsAPICodePack-Core](https://www.nuget.org/packages/Microsoft-WindowsAPICodePack-Core/1.1.5) | 1.1.5 | 1.1.5 | — | Transitive | App, Tests, UI tests |
| [Microsoft-WindowsAPICodePack-Shell](https://www.nuget.org/packages/Microsoft-WindowsAPICodePack-Shell/1.1.5) | 1.1.5 | 1.1.5 | — | Direct | App, Tests, UI tests |
| [Microsoft.ApplicationInsights](https://www.nuget.org/packages/Microsoft.ApplicationInsights/2.23.0) | 2.23.0 | 2.23.0 | 3.2.0 | Transitive | Mutation, Tests, UI tests |
| [Microsoft.Bcl.AsyncInterfaces](https://www.nuget.org/packages/Microsoft.Bcl.AsyncInterfaces/10.0.16) | 9.0.6 | 10.0.16 | 11.0.1 | Pinned transitive | UI tests |
| [Microsoft.Bcl.Cryptography](https://www.nuget.org/packages/Microsoft.Bcl.Cryptography/10.0.16) | 10.0.12 | 10.0.16 | 11.0.1 | Pinned transitive | App, Tests, UI tests |
| [Microsoft.CodeCoverage](https://www.nuget.org/packages/Microsoft.CodeCoverage/18.13.0) | 18.10.1 | 18.13.0 | — | Transitive | Mutation, Tests, UI tests |
| [Microsoft.Data.SqlClient](https://www.nuget.org/packages/Microsoft.Data.SqlClient/8.0.0) | 7.1.1 | 8.0.0 | — | Direct | App, Tests, UI tests |
| [Microsoft.Data.SqlClient.Extensions.Abstractions](https://www.nuget.org/packages/Microsoft.Data.SqlClient.Extensions.Abstractions/8.0.0) | 7.1.1 | 8.0.0 | — | Transitive | App, Tests, UI tests |
| [Microsoft.Data.SqlClient.Internal.Logging](https://www.nuget.org/packages/Microsoft.Data.SqlClient.Internal.Logging/8.0.0) | 7.1.1 | 8.0.0 | — | Transitive | App, Tests, UI tests |
| [Microsoft.Data.SqlClient.SNI.runtime](https://www.nuget.org/packages/Microsoft.Data.SqlClient.SNI.runtime/8.0.0) | 7.1.0 | 8.0.0 | — | Pinned transitive | App, Tests, UI tests |
| [Microsoft.Extensions.Caching.Abstractions](https://www.nuget.org/packages/Microsoft.Extensions.Caching.Abstractions/10.0.16) | 10.0.12 | 10.0.16 | 11.0.1 | Pinned transitive | App, Tests, UI tests |
| [Microsoft.Extensions.Caching.Memory](https://www.nuget.org/packages/Microsoft.Extensions.Caching.Memory/10.0.16) | 10.0.12 | 10.0.16 | 11.0.1 | Pinned transitive | App, Tests, UI tests |
| [Microsoft.Extensions.Configuration](https://www.nuget.org/packages/Microsoft.Extensions.Configuration/10.0.16) | 10.0.12 | 10.0.16 | 11.0.1 | Transitive | App, Tests, UI tests |
| [Microsoft.Extensions.Configuration.Abstractions](https://www.nuget.org/packages/Microsoft.Extensions.Configuration.Abstractions/10.0.16) | 10.0.12 | 10.0.16 | 11.0.1 | Transitive | App, Tests, UI tests |
| [Microsoft.Extensions.Configuration.FileExtensions](https://www.nuget.org/packages/Microsoft.Extensions.Configuration.FileExtensions/10.0.16) | 10.0.12 | 10.0.16 | 11.0.1 | Transitive | App, Tests, UI tests |
| [Microsoft.Extensions.Configuration.Json](https://www.nuget.org/packages/Microsoft.Extensions.Configuration.Json/10.0.16) | 10.0.12 | 10.0.16 | 11.0.1 | Transitive | App, Tests, UI tests |
| [Microsoft.Extensions.Configuration.UserSecrets](https://www.nuget.org/packages/Microsoft.Extensions.Configuration.UserSecrets/10.0.16) | 10.0.12 | 10.0.16 | 11.0.1 | Direct | App, Tests, UI tests |
| [Microsoft.Extensions.DependencyInjection.Abstractions](https://www.nuget.org/packages/Microsoft.Extensions.DependencyInjection.Abstractions/10.0.16) | 10.0.12 | 10.0.16 | 11.0.1 | Pinned transitive | App, Tests, UI tests |
| [Microsoft.Extensions.DependencyModel](https://www.nuget.org/packages/Microsoft.Extensions.DependencyModel/10.0.16) | 10.0.12 | 10.0.16 | 11.0.1 | Direct | Mutation, Tests, UI tests |
| [Microsoft.Extensions.FileProviders.Abstractions](https://www.nuget.org/packages/Microsoft.Extensions.FileProviders.Abstractions/10.0.16) | 10.0.12 | 10.0.16 | 11.0.1 | Transitive | App, Tests, UI tests |
| [Microsoft.Extensions.FileProviders.Physical](https://www.nuget.org/packages/Microsoft.Extensions.FileProviders.Physical/10.0.16) | 10.0.12 | 10.0.16 | 11.0.1 | Transitive | App, Tests, UI tests |
| [Microsoft.Extensions.FileSystemGlobbing](https://www.nuget.org/packages/Microsoft.Extensions.FileSystemGlobbing/10.0.16) | 10.0.12 | 10.0.16 | 11.0.1 | Transitive | App, Tests, UI tests |
| [Microsoft.Extensions.Logging.Abstractions](https://www.nuget.org/packages/Microsoft.Extensions.Logging.Abstractions/10.0.16) | 10.0.12 | 10.0.16 | 11.0.1 | Pinned transitive | App, Tests, UI tests |
| [Microsoft.Extensions.Options](https://www.nuget.org/packages/Microsoft.Extensions.Options/10.0.16) | 10.0.12 | 10.0.16 | 11.0.1 | Pinned transitive | App, Tests, UI tests |
| [Microsoft.Extensions.Primitives](https://www.nuget.org/packages/Microsoft.Extensions.Primitives/10.0.16) | 10.0.12 | 10.0.16 | 11.0.1 | Transitive | App, Tests, UI tests |
| [Microsoft.NET.Test.Sdk](https://www.nuget.org/packages/Microsoft.NET.Test.Sdk/18.13.0) | 18.10.1 | 18.13.0 | — | Direct | Mutation, Tests, UI tests |
| [Microsoft.NETCore.Platforms](https://www.nuget.org/packages/Microsoft.NETCore.Platforms/7.0.4) | 7.0.4 | 7.0.4 | — | Direct | App, Tests, UI tests |
| [Microsoft.NETCore.Targets](https://www.nuget.org/packages/Microsoft.NETCore.Targets/5.0.0) | 5.0.0 | 5.0.0 | — | Direct | App, Tests, UI tests |
| [Microsoft.SqlServer.Server](https://www.nuget.org/packages/Microsoft.SqlServer.Server/1.0.0) | 1.0.0 | 1.0.0 | — | Transitive | App, Tests, UI tests |
| [Microsoft.Testing.Extensions.Telemetry](https://www.nuget.org/packages/Microsoft.Testing.Extensions.Telemetry/2.5.3) | 2.3.3 | 2.5.3 | — | Transitive | Mutation, Tests, UI tests |
| [Microsoft.Testing.Extensions.TrxReport.Abstractions](https://www.nuget.org/packages/Microsoft.Testing.Extensions.TrxReport.Abstractions/2.5.3) | 2.3.3 | 2.5.3 | — | Transitive | Mutation, Tests, UI tests |
| [Microsoft.Testing.Extensions.VSTestBridge](https://www.nuget.org/packages/Microsoft.Testing.Extensions.VSTestBridge/2.5.3) | 2.3.3 | 2.5.3 | — | Transitive | Mutation, Tests, UI tests |
| [Microsoft.Testing.Platform](https://www.nuget.org/packages/Microsoft.Testing.Platform/2.5.3) | 2.3.3 | 2.5.3 | — | Transitive | Mutation, Tests, UI tests |
| [Microsoft.Testing.Platform.MSBuild](https://www.nuget.org/packages/Microsoft.Testing.Platform.MSBuild/2.5.3) | 2.3.3 | 2.5.3 | — | Transitive | Mutation, Tests, UI tests |
| [Microsoft.TestPlatform.AdapterUtilities](https://www.nuget.org/packages/Microsoft.TestPlatform.AdapterUtilities/18.13.0) | — | 18.13.0 | — | Pinned transitive | Mutation, Tests, UI tests |
| [Microsoft.TestPlatform.ObjectModel](https://www.nuget.org/packages/Microsoft.TestPlatform.ObjectModel/18.13.0) | 18.10.1 | 18.13.0 | — | Transitive | Mutation, Tests, UI tests |
| [Microsoft.TestPlatform.TestHost](https://www.nuget.org/packages/Microsoft.TestPlatform.TestHost/18.13.0) | 18.10.1 | 18.13.0 | — | Transitive | Mutation, Tests, UI tests |
| [Microsoft.Web.WebView2](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.4443.33) | 1.0.4258.31 | 1.0.4443.33 | — | Direct | App, Tests, UI tests |
| [MySql.Data](https://www.nuget.org/packages/MySql.Data/26.10.0) | 26.7.0 | 26.10.0 | — | Direct | App, Tests, UI tests |
| [NETStandard.Library](https://www.nuget.org/packages/NETStandard.Library/2.0.3) | 2.0.3 | 2.0.3 | — | Direct | Tests, UI tests |
| [Newtonsoft.Json](https://www.nuget.org/packages/Newtonsoft.Json/13.0.4) | 13.0.4 | 13.0.4 | — | Direct | App, Connector, Tests, UI tests |
| [Newtonsoft.Json.Schema](https://www.nuget.org/packages/Newtonsoft.Json.Schema/4.0.2) | 4.0.2 | 4.0.2 | — | Direct | App, Tests, UI tests |
| [NSubstitute](https://www.nuget.org/packages/NSubstitute/6.2.0) | 6.2.0 | 6.2.0 | — | Direct | Tests |
| [NUnit](https://www.nuget.org/packages/NUnit/5.0.0) | 5.0.0 | 5.0.0 | — | Direct | Mutation, Tests, UI tests |
| [NUnit.Console](https://www.nuget.org/packages/NUnit.Console/3.22.0) | 3.22.0 | 3.22.0 | — | Direct | Tests, UI tests |
| [NUnit.ConsoleRunner](https://www.nuget.org/packages/NUnit.ConsoleRunner/3.22.0) | 3.22.0 | 3.22.0 | — | Direct | Tests, UI tests |
| [NUnit.Extension.NUnitProjectLoader](https://www.nuget.org/packages/NUnit.Extension.NUnitProjectLoader/3.8.0) | 3.8.0 | 3.8.0 | — | Transitive | Tests, UI tests |
| [NUnit.Extension.NUnitV2Driver](https://www.nuget.org/packages/NUnit.Extension.NUnitV2Driver/3.9.0) | 3.9.0 | 3.9.0 | — | Transitive | Tests, UI tests |
| [NUnit.Extension.NUnitV2ResultWriter](https://www.nuget.org/packages/NUnit.Extension.NUnitV2ResultWriter/3.8.0) | 3.8.0 | 3.8.0 | — | Transitive | Tests, UI tests |
| [NUnit.Extension.TeamCityEventListener](https://www.nuget.org/packages/NUnit.Extension.TeamCityEventListener/1.0.10) | 1.0.10 | 1.0.10 | — | Direct | Tests, UI tests |
| [NUnit.Extension.VSProjectLoader](https://www.nuget.org/packages/NUnit.Extension.VSProjectLoader/3.9.0) | 3.9.0 | 3.9.0 | — | Transitive | Tests, UI tests |
| [NUnit.Runners](https://www.nuget.org/packages/NUnit.Runners/3.12.0) | 3.12.0 | 3.12.0 | — | Direct | Tests, UI tests |
| [NUnit3TestAdapter](https://www.nuget.org/packages/NUnit3TestAdapter/6.4.0) | 6.3.0 | 6.4.0 | — | Direct | Mutation, Tests, UI tests |
| [Reqnroll](https://www.nuget.org/packages/Reqnroll/3.3.4) | 3.3.4 | 3.3.4 | — | Transitive | UI tests |
| [Reqnroll.NUnit](https://www.nuget.org/packages/Reqnroll.NUnit/3.3.4) | 3.3.4 | 3.3.4 | — | Direct | UI tests |
| [Reqnroll.Tools.MsBuild.Generation](https://www.nuget.org/packages/Reqnroll.Tools.MsBuild.Generation/3.3.4) | 3.3.4 | 3.3.4 | — | Transitive | UI tests |
| [Roslynator.Analyzers](https://www.nuget.org/packages/Roslynator.Analyzers/5.1.0) | 5.0.0 | 5.1.0 | — | Direct | App, Connector, Mutation, Plugin, Tests, Tree, UI tests |
| [SSH.NET](https://www.nuget.org/packages/SSH.NET/2026.0.1) | 2026.0.0 | 2026.0.1 | — | Direct | App, Tests, UI tests |
| [System.CodeDom](https://www.nuget.org/packages/System.CodeDom/10.0.16) | 10.0.12 | 10.0.16 | 11.0.1 | Transitive | Tests |
| [System.Configuration.ConfigurationManager](https://www.nuget.org/packages/System.Configuration.ConfigurationManager/10.0.16) | 10.0.12 | 10.0.16 | 11.0.1 | Pinned transitive | Tests |
| [System.Data.Odbc](https://www.nuget.org/packages/System.Data.Odbc/10.0.16) | 10.0.12 | 10.0.16 | 11.0.1 | Direct | App, Tests, UI tests |
| [System.Diagnostics.EventLog](https://www.nuget.org/packages/System.Diagnostics.EventLog/10.0.16) | 10.0.12 | 10.0.16 | 11.0.1 | Pinned transitive | Tests |
| [System.IO.Hashing](https://www.nuget.org/packages/System.IO.Hashing/11.0.1) | — | 11.0.1 | — | Pinned transitive | App, Connector, Tests, UI tests |
| [System.IO.Pipelines](https://www.nuget.org/packages/System.IO.Pipelines/11.0.1) | — | 11.0.1 | — | Pinned transitive | App, Tests, UI tests |
| [System.Management](https://www.nuget.org/packages/System.Management/10.0.16) | 10.0.12 | 10.0.16 | 11.0.1 | Direct | App, Tests, UI tests |
| [System.Runtime.Serialization.Formatters](https://www.nuget.org/packages/System.Runtime.Serialization.Formatters/10.0.16) | 10.0.12 | 10.0.16 | 11.0.1 | Direct | App, Tests, UI tests |
| [System.Security.Cryptography.Pkcs](https://www.nuget.org/packages/System.Security.Cryptography.Pkcs/10.0.16) | 9.0.18 | 10.0.16 | 11.0.1 | Pinned transitive | Tests |
| [System.Security.Cryptography.ProtectedData](https://www.nuget.org/packages/System.Security.Cryptography.ProtectedData/10.0.16) | 10.0.12 | 10.0.16 | 11.0.1 | Pinned transitive | Tests |
| [System.Security.Permissions](https://www.nuget.org/packages/System.Security.Permissions/10.0.16) | 10.0.12 | 10.0.16 | 11.0.1 | Pinned transitive | Tests |
| [System.Threading.RateLimiting](https://www.nuget.org/packages/System.Threading.RateLimiting/10.0.16) | 10.0.12 | 10.0.16 | 11.0.1 | Pinned transitive | App, Tests, UI tests |
| [System.Windows.Extensions](https://www.nuget.org/packages/System.Windows.Extensions/10.0.16) | 10.0.12 | 10.0.16 | 11.0.1 | Pinned transitive | Tests |
| [VaultSharp](https://www.nuget.org/packages/VaultSharp/1.17.5.1) | 1.17.5.1 | 1.17.5.1 | — | Direct | App, Connector, Tests, UI tests |
| [VncSharpCore](https://www.nuget.org/packages/VncSharpCore/1.2.1) | 1.2.1 | 1.2.1 | — | Direct | App, Tests, UI tests |
| [WixToolset.Sdk](https://www.nuget.org/packages/WixToolset.Sdk/7.0.1) | 7.0.0 | 7.0.1 | — | Tool | MSI SDK |
| [WixToolset.UI.wixext](https://www.nuget.org/packages/WixToolset.UI.wixext/7.0.1) | 7.0.0 | 7.0.1 | — | Tool | MSI |
| [WixToolset.Util.wixext](https://www.nuget.org/packages/WixToolset.Util.wixext/7.0.1) | 7.0.0 | 7.0.1 | — | Tool | MSI |
| [ZstdSharp.Port](https://www.nuget.org/packages/ZstdSharp.Port/0.9.1) | 0.8.8 | 0.9.1 | — | Pinned transitive | App, Tests, UI tests |

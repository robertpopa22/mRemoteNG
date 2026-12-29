# Community Edition dependency audit

**29 December 2026 · Development source.** The application targets .NET 11 on Windows. The published v1.84.0 packages still use .NET 10.

[Central versions](../Directory.Packages.props) · [Application](../mRemoteNG/mRemoteNG.csproj) · [Installer](../mRemoteNGInstaller/mRemoteNGInstaller.wixproj) · [NUnit adapter](../tests/NUnit.VSTest.props) · [Mutation tool](../tests/mutation/.config/dotnet-tools.json)

## Results

The six solution projects, both mutation projects, WiX and Stryker resolve **83 distinct package and tool IDs**. The app restores 52 of them, including build tools and transitive references. Compared with `b640e5115`, 24 versions changed, 59 remained the same and 25 entries left the graph. The SDK supplies more framework libraries. The test projects no longer pull in the legacy NUnit console and its extensions or the optional Microsoft.Testing.Platform bridge.

NuGet reported no outdated or deprecated direct or transitive packages in the solution, mutation tests or installer on the audit date. A clean package inventory says nothing about which runtime a deployed machine actually loads. See the [previous audit](https://github.com/robertpopa22/mRemoteNG/blob/8d173229be/docs/DEPENDENCIES.md) for the December 24 advisory history.

## Version choices

* **.NET 11.** Use the [Windows Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/11.0) that matches the process architecture. A self-contained build carries its runtime. When targeting .NET 11, Visual Studio 2026 Build Tools 18.12 or later must provide full MSBuild for the RDP COM references.
* **NUnit3TestAdapter 6.4.0.** The project passes test DLLs to VSTest. [PackageDownload](https://learn.microsoft.com/en-us/nuget/consume-packages/packagedownload-functionality) restores the pinned adapter as a tool. Its own props and targets supply the adapter and engine files. Keep the two VSTest dependencies in [NUnit.VSTest.props](../tests/NUnit.VSTest.props) up to date and verify discovery when upgrading. The [optional NUnit runner](https://docs.nunit.org/articles/vs-test-adapter/NUnit-And-Microsoft-Test-Platform.html) would require the Microsoft.Testing.Platform packages.
* **Telemetry.** Microsoft.Testing.Extensions.Telemetry 2.5.3 references a three-argument TrackEvent overload. [Application Insights 3.x](https://learn.microsoft.com/en-us/azure/azure-monitor/app/opentelemetry-dotnet-migrate) separates events from metrics. An assembly reference check confirmed one missing member with version 3.2.0. The VSTest path needs neither that extension nor Application Insights. No telemetry SDK was added to the application.
* **Windows components.** Windows supplies the RDP ActiveX control. WebView2's SDK and the installed browser runtime have separate lifecycles. The SQL Server SNI and WebView2 loader packages contain ARM64 assets. MySql.Data supplies only x64 MIT Kerberos DLLs for Windows. MySQL GSSAPI with those DLLs requires an x64 process.
* **PuTTYNG.** The modified PuTTY 0.85 client runs as a separate process. See the [native client inventory](../mRemoteNG/Native/README.md) for the source revision, target platforms and hashes.
* **Documentation.** [Sphinx 9.2.0 and sphinx-rtd-theme 3.1.1](../mRemoteNGDocumentation/requirements.txt) built the HTML documentation with warnings treated as errors.

## Local verification

* .NET SDK 11.0.101 and Visual Studio Build Tools 18.13.2 compiled Release for x64, x86 and ARM64. The x64 suite passed 4,253 tests. The seven shipping checks passed with both x64 and x86 processes. The ARM64 build was cross-compiled. A Windows on Arm run remains necessary.
* The mutation project passed 67 tests. The [Stryker pilot](FREE-VERIFICATION.md#strykernet-mutation-pilot) scored 99.18% on three modules.
* WiX 7.0.1 produced an x64 MSI in a packaging trial. The 186 application files and the installed-edition marker matched the source hashes. ICE61 flags the deliberate same-version upgrade policy in [Package.wxs](../mRemoteNGInstaller/Package.wxs). The isolated x64 lab upgraded the signed 1.84.0 nightly to 1.85.0, retained a synthetic settings file, verified one installed product and checked the installed executable with `--version`. This check does not exercise interactive profile loading.

## Repeat the checks

Use a clean Windows checkout with Visual Studio Build Tools and the .NET 11 SDK. Run the full build, then inspect all four restore roots against [NuGet.org](https://api.nuget.org/v3/index.json). See [NuGet auditing](https://learn.microsoft.com/en-us/nuget/concepts/auditing-packages) for the limits of the feed.

```powershell
foreach ($arch in 'x86', 'ARM64', 'x64') {
    pwsh -NoProfile -File ./build.ps1 -Rebuild -Arch $arch
    if ($LASTEXITCODE) { throw "Build failed for $arch" }
}
pwsh -NoProfile -File ./run-tests.ps1 -Headless -NoBuild
$roots = 'mRemoteNG.sln', 'tests/mutation/mRemoteNGMutationTests.csproj', 'tests/mutation/Source/mRemoteNGMutationSource.csproj', 'mRemoteNGInstaller/mRemoteNGInstaller.wixproj'
foreach ($project in $roots) {
    dotnet restore $project -p:NuGetAuditMode=all
    foreach ($check in '--vulnerable', '--deprecated', '--outdated') {
        dotnet list $project package --no-restore --include-transitive $check --source https://api.nuget.org/v3/index.json
    }
}
```

## Resolved inventory

**Before** refers to `b640e5115`. **Scope** lists the projects that restore the package. Framework and runtime packs, local Windows components and GitHub Actions are outside this table.

| NuGet ID | Before | Resolved | Reference | Scope |
| --- | --- | --- | --- | --- |
| [AWSSDK.Core](https://www.nuget.org/packages/AWSSDK.Core/4.1.100.4) | 4.1.100.3 | 4.1.100.4 | Direct | App, Connector, Tests, UI tests |
| [AWSSDK.EC2](https://www.nuget.org/packages/AWSSDK.EC2/4.1.103) | 4.1.103 | 4.1.103 | Direct | App, Connector, Tests, UI tests |
| [AWSSDK.Extensions.Numerics](https://www.nuget.org/packages/AWSSDK.Extensions.Numerics/4.1.100) | 4.1.100 | 4.1.100 | Transitive | App, Connector, Tests, UI tests |
| [Ben.Demystifier](https://www.nuget.org/packages/Ben.Demystifier/0.4.1) | 0.4.1 | 0.4.1 | Direct | App, Tests, UI tests |
| [BouncyCastle.Cryptography](https://www.nuget.org/packages/BouncyCastle.Cryptography/2.7.0) | 2.7.0 | 2.7.0 | Direct | App, Connector, Tests, UI tests |
| [Castle.Core](https://www.nuget.org/packages/Castle.Core/5.2.1) | 5.2.1 | 5.2.1 | Direct | App, Tests, UI tests |
| [ConsoleControl](https://www.nuget.org/packages/ConsoleControl/1.3.0) | 1.3.0 | 1.3.0 | Direct | App, Tests, UI tests |
| [ConsoleControlAPI](https://www.nuget.org/packages/ConsoleControlAPI/1.3.0) | 1.3.0 | 1.3.0 | Pinned transitive | App, Tests, UI tests |
| [coverlet.collector](https://www.nuget.org/packages/coverlet.collector/10.1.1) | 10.1.1 | 10.1.1 | Direct | Tests |
| [Cucumber.CucumberExpressions](https://www.nuget.org/packages/Cucumber.CucumberExpressions/20.3.0) | 20.2.0 | 20.3.0 | Pinned transitive | UI tests |
| [Cucumber.HtmlFormatter](https://www.nuget.org/packages/Cucumber.HtmlFormatter/25.0.1) | 25.0.1 | 25.0.1 | Pinned transitive | UI tests |
| [Cucumber.Messages](https://www.nuget.org/packages/Cucumber.Messages/35.0.0) | 35.0.0 | 35.0.0 | Direct | App, Tests, UI tests |
| [DockPanelSuite](https://www.nuget.org/packages/DockPanelSuite/3.1.1) | 3.1.1 | 3.1.1 | Direct | App, Tests, UI tests |
| [DockPanelSuite.ThemeVS2005](https://www.nuget.org/packages/DockPanelSuite.ThemeVS2005/3.1.1) | 3.1.1 | 3.1.1 | Direct | App, Tests, UI tests |
| [DockPanelSuite.ThemeVS2015](https://www.nuget.org/packages/DockPanelSuite.ThemeVS2015/3.1.1) | 3.1.1 | 3.1.1 | Direct | App, Tests, UI tests |
| [dotnet-stryker](https://www.nuget.org/packages/dotnet-stryker/5.2.0) | 5.2.0 | 5.2.0 | Tool | Mutation tool |
| [FlaUI.Core](https://www.nuget.org/packages/FlaUI.Core/5.0.0) | 5.0.0 | 5.0.0 | Direct | UI tests |
| [FlaUI.UIA3](https://www.nuget.org/packages/FlaUI.UIA3/5.0.0) | 5.0.0 | 5.0.0 | Direct | UI tests |
| [Gherkin](https://www.nuget.org/packages/Gherkin/43.1.2) | 43.1.2 | 43.1.2 | Direct | UI tests |
| [Google.Apis](https://www.nuget.org/packages/Google.Apis/1.80.0) | 1.80.0 | 1.80.0 | Pinned transitive | App, Tests, UI tests |
| [Google.Apis.Auth](https://www.nuget.org/packages/Google.Apis.Auth/1.80.0) | 1.80.0 | 1.80.0 | Pinned transitive | App, Tests, UI tests |
| [Google.Apis.Core](https://www.nuget.org/packages/Google.Apis.Core/1.80.0) | 1.80.0 | 1.80.0 | Pinned transitive | App, Tests, UI tests |
| [Google.Apis.Drive.v3](https://www.nuget.org/packages/Google.Apis.Drive.v3/1.79.0.4357) | 1.79.0.4357 | 1.79.0.4357 | Direct | App, Tests, UI tests |
| [Google.Protobuf](https://www.nuget.org/packages/Google.Protobuf/3.37.1) | 3.37.1 | 3.37.1 | Direct | App, Tests, UI tests |
| [Interop.UIAutomationClient](https://www.nuget.org/packages/Interop.UIAutomationClient/10.19041.0) | 10.19041.0 | 10.19041.0 | Transitive | UI tests |
| [K4os.Compression.LZ4](https://www.nuget.org/packages/K4os.Compression.LZ4/1.3.10) | 1.3.10 | 1.3.10 | Pinned transitive | App, Tests, UI tests |
| [K4os.Compression.LZ4.Streams](https://www.nuget.org/packages/K4os.Compression.LZ4.Streams/1.3.10) | 1.3.10 | 1.3.10 | Pinned transitive | App, Tests, UI tests |
| [K4os.Hash.xxHash](https://www.nuget.org/packages/K4os.Hash.xxHash/1.0.8) | 1.0.8 | 1.0.8 | Transitive | App, Tests, UI tests |
| [LiteDB](https://www.nuget.org/packages/LiteDB/5.0.21) | 5.0.21 | 5.0.21 | Direct | App, Tests, UI tests |
| [log4net](https://www.nuget.org/packages/log4net/3.7.0) | 3.7.0 | 3.7.0 | Direct | App, Tests, UI tests |
| [Meziantou.Analyzer](https://www.nuget.org/packages/Meziantou.Analyzer/3.0.366) | 3.0.365 | 3.0.366 | Direct | App, Connector, List, Plugins, Mutation source, Mutation, Tests, UI tests |
| [Microsoft-WindowsAPICodePack-Core](https://www.nuget.org/packages/Microsoft-WindowsAPICodePack-Core/1.1.5) | 1.1.5 | 1.1.5 | Transitive | App, Tests, UI tests |
| [Microsoft-WindowsAPICodePack-Shell](https://www.nuget.org/packages/Microsoft-WindowsAPICodePack-Shell/1.1.5) | 1.1.5 | 1.1.5 | Direct | App, Tests, UI tests |
| [Microsoft.Bcl.AsyncInterfaces](https://www.nuget.org/packages/Microsoft.Bcl.AsyncInterfaces/11.0.1) | 10.0.16 | 11.0.1 | Pinned transitive | UI tests |
| [Microsoft.Bcl.Cryptography](https://www.nuget.org/packages/Microsoft.Bcl.Cryptography/11.0.1) | 10.0.16 | 11.0.1 | Pinned transitive | App, Tests, UI tests |
| [Microsoft.CodeCoverage](https://www.nuget.org/packages/Microsoft.CodeCoverage/18.13.0) | 18.13.0 | 18.13.0 | Transitive | Mutation, Tests, UI tests |
| [Microsoft.Data.SqlClient](https://www.nuget.org/packages/Microsoft.Data.SqlClient/8.0.0) | 8.0.0 | 8.0.0 | Direct | App, Tests, UI tests |
| [Microsoft.Data.SqlClient.Extensions.Abstractions](https://www.nuget.org/packages/Microsoft.Data.SqlClient.Extensions.Abstractions/8.0.0) | 8.0.0 | 8.0.0 | Transitive | App, Tests, UI tests |
| [Microsoft.Data.SqlClient.Internal.Logging](https://www.nuget.org/packages/Microsoft.Data.SqlClient.Internal.Logging/8.0.0) | 8.0.0 | 8.0.0 | Transitive | App, Tests, UI tests |
| [Microsoft.Data.SqlClient.SNI.runtime](https://www.nuget.org/packages/Microsoft.Data.SqlClient.SNI.runtime/8.0.0) | 8.0.0 | 8.0.0 | Pinned transitive | App, Tests, UI tests |
| [Microsoft.Extensions.Caching.Memory](https://www.nuget.org/packages/Microsoft.Extensions.Caching.Memory/11.0.1) | 10.0.16 | 11.0.1 | Pinned transitive | App, Tests, UI tests |
| [Microsoft.Extensions.Configuration](https://www.nuget.org/packages/Microsoft.Extensions.Configuration/11.0.1) | 10.0.16 | 11.0.1 | Transitive | App, Tests, UI tests |
| [Microsoft.Extensions.Configuration.FileExtensions](https://www.nuget.org/packages/Microsoft.Extensions.Configuration.FileExtensions/11.0.1) | 10.0.16 | 11.0.1 | Transitive | App, Tests, UI tests |
| [Microsoft.Extensions.Configuration.Json](https://www.nuget.org/packages/Microsoft.Extensions.Configuration.Json/11.0.1) | 10.0.16 | 11.0.1 | Transitive | App, Tests, UI tests |
| [Microsoft.Extensions.Configuration.UserSecrets](https://www.nuget.org/packages/Microsoft.Extensions.Configuration.UserSecrets/11.0.1) | 10.0.16 | 11.0.1 | Direct | App, Tests, UI tests |
| [Microsoft.Extensions.DependencyModel](https://www.nuget.org/packages/Microsoft.Extensions.DependencyModel/11.0.1) | 10.0.16 | 11.0.1 | Direct | Mutation, Tests, UI tests |
| [Microsoft.Extensions.FileProviders.Physical](https://www.nuget.org/packages/Microsoft.Extensions.FileProviders.Physical/11.0.1) | 10.0.16 | 11.0.1 | Transitive | App, Tests, UI tests |
| [Microsoft.Extensions.FileSystemGlobbing](https://www.nuget.org/packages/Microsoft.Extensions.FileSystemGlobbing/11.0.1) | 10.0.16 | 11.0.1 | Transitive | App, Tests, UI tests |
| [Microsoft.NET.Test.Sdk](https://www.nuget.org/packages/Microsoft.NET.Test.Sdk/18.13.0) | 18.13.0 | 18.13.0 | Direct | Mutation, Tests, UI tests |
| [Microsoft.SqlServer.Server](https://www.nuget.org/packages/Microsoft.SqlServer.Server/1.0.0) | 1.0.0 | 1.0.0 | Transitive | App, Tests, UI tests |
| [Microsoft.TestPlatform.AdapterUtilities](https://www.nuget.org/packages/Microsoft.TestPlatform.AdapterUtilities/18.13.0) | 18.13.0 | 18.13.0 | Direct | Mutation, Tests, UI tests |
| [Microsoft.TestPlatform.ObjectModel](https://www.nuget.org/packages/Microsoft.TestPlatform.ObjectModel/18.13.0) | 18.13.0 | 18.13.0 | Transitive | Mutation, Tests, UI tests |
| [Microsoft.TestPlatform.TestHost](https://www.nuget.org/packages/Microsoft.TestPlatform.TestHost/18.13.0) | 18.13.0 | 18.13.0 | Transitive | Mutation, Tests, UI tests |
| [Microsoft.Web.WebView2](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.4443.33) | 1.0.4443.33 | 1.0.4443.33 | Direct | App, Tests, UI tests |
| [MySql.Data](https://www.nuget.org/packages/MySql.Data/26.10.0) | 26.10.0 | 26.10.0 | Direct | App, Tests, UI tests |
| [Newtonsoft.Json](https://www.nuget.org/packages/Newtonsoft.Json/13.0.4) | 13.0.4 | 13.0.4 | Direct | App, Connector, Tests, UI tests |
| [Newtonsoft.Json.Schema](https://www.nuget.org/packages/Newtonsoft.Json.Schema/4.0.2) | 4.0.2 | 4.0.2 | Direct | App, Tests, UI tests |
| [NSubstitute](https://www.nuget.org/packages/NSubstitute/6.2.0) | 6.2.0 | 6.2.0 | Direct | Tests |
| [NUnit](https://www.nuget.org/packages/NUnit/5.0.0) | 5.0.0 | 5.0.0 | Direct | Mutation, Tests, UI tests |
| [NUnit3TestAdapter](https://www.nuget.org/packages/NUnit3TestAdapter/6.4.0) | 6.4.0 | 6.4.0 | Tool | Mutation, Tests, UI tests |
| [Reqnroll](https://www.nuget.org/packages/Reqnroll/3.3.4) | 3.3.4 | 3.3.4 | Transitive | UI tests |
| [Reqnroll.NUnit](https://www.nuget.org/packages/Reqnroll.NUnit/3.3.4) | 3.3.4 | 3.3.4 | Direct | UI tests |
| [Reqnroll.Tools.MsBuild.Generation](https://www.nuget.org/packages/Reqnroll.Tools.MsBuild.Generation/3.3.4) | 3.3.4 | 3.3.4 | Transitive | UI tests |
| [Roslynator.Analyzers](https://www.nuget.org/packages/Roslynator.Analyzers/5.1.1) | 5.1.1 | 5.1.1 | Direct | App, Connector, List, Plugins, Mutation source, Mutation, Tests, UI tests |
| [SSH.NET](https://www.nuget.org/packages/SSH.NET/2026.0.1) | 2026.0.1 | 2026.0.1 | Direct | App, Tests, UI tests |
| [System.CodeDom](https://www.nuget.org/packages/System.CodeDom/11.0.1) | 10.0.16 | 11.0.1 | Transitive | Tests |
| [System.Configuration.ConfigurationManager](https://www.nuget.org/packages/System.Configuration.ConfigurationManager/11.0.1) | 10.0.16 | 11.0.1 | Pinned transitive | Tests |
| [System.Data.Odbc](https://www.nuget.org/packages/System.Data.Odbc/11.0.1) | 10.0.16 | 11.0.1 | Direct | App, Tests, UI tests |
| [System.Diagnostics.EventLog](https://www.nuget.org/packages/System.Diagnostics.EventLog/11.0.1) | 10.0.16 | 11.0.1 | Pinned transitive | Tests |
| [System.IO.Hashing](https://www.nuget.org/packages/System.IO.Hashing/11.0.1) | 11.0.1 | 11.0.1 | Pinned transitive | App, Connector, Tests, UI tests |
| [System.Management](https://www.nuget.org/packages/System.Management/11.0.1) | 10.0.16 | 11.0.1 | Direct | App, Tests, UI tests |
| [System.Runtime.Serialization.Formatters](https://www.nuget.org/packages/System.Runtime.Serialization.Formatters/11.0.1) | 10.0.16 | 11.0.1 | Direct | App, Tests, UI tests |
| [System.Security.Cryptography.Pkcs](https://www.nuget.org/packages/System.Security.Cryptography.Pkcs/11.0.1) | 10.0.16 | 11.0.1 | Pinned transitive | Tests |
| [System.Security.Cryptography.ProtectedData](https://www.nuget.org/packages/System.Security.Cryptography.ProtectedData/11.0.1) | 10.0.16 | 11.0.1 | Pinned transitive | Tests |
| [System.Security.Permissions](https://www.nuget.org/packages/System.Security.Permissions/11.0.1) | 10.0.16 | 11.0.1 | Pinned transitive | Tests |
| [System.Threading.RateLimiting](https://www.nuget.org/packages/System.Threading.RateLimiting/11.0.1) | 10.0.16 | 11.0.1 | Pinned transitive | App, Tests, UI tests |
| [System.Windows.Extensions](https://www.nuget.org/packages/System.Windows.Extensions/11.0.1) | 10.0.16 | 11.0.1 | Pinned transitive | Tests |
| [VaultSharp](https://www.nuget.org/packages/VaultSharp/1.17.5.1) | 1.17.5.1 | 1.17.5.1 | Direct | App, Connector, Tests, UI tests |
| [VncSharpCore](https://www.nuget.org/packages/VncSharpCore/1.2.1) | 1.2.1 | 1.2.1 | Direct | App, Tests, UI tests |
| [WixToolset.Sdk](https://www.nuget.org/packages/WixToolset.Sdk/7.0.1) | 7.0.1 | 7.0.1 | Tool | MSI SDK |
| [WixToolset.UI.wixext](https://www.nuget.org/packages/WixToolset.UI.wixext/7.0.1) | 7.0.1 | 7.0.1 | Tool | MSI |
| [WixToolset.Util.wixext](https://www.nuget.org/packages/WixToolset.Util.wixext/7.0.1) | 7.0.1 | 7.0.1 | Tool | MSI |
| [ZstdSharp.Port](https://www.nuget.org/packages/ZstdSharp.Port/0.9.1) | 0.9.1 | 0.9.1 | Pinned transitive | App, Tests, UI tests |

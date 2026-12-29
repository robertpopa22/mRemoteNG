# Contributing to mRemoteNG

This guide covers the Windows Community Edition. See the [dependency inventory](docs/DEPENDENCIES.md) for package versions and audit commands.

## Getting Started

### Prerequisites

- **Windows 10/11** (mRemoteNG is a Windows-only WinForms application)
- **Visual Studio 2026 or its Build Tools (18.12+)** with the following workloads:
  - .NET desktop development
  - Desktop development with C++  (for COM reference support)
- **.NET 11 SDK** on the current .NET 11 servicing release
- **Git for Windows** and **PowerShell 7**

### Building

> **Important:** Do NOT use `dotnet build` — it fails on COM references (`MSB4803`).
> mRemoteNG requires full MSBuild from Visual Studio.

```powershell
# Clone the repository
git clone https://github.com/robertpopa22/mRemoteNG.git
cd mRemoteNG

# Build using the build script (auto-detects VS installation)
pwsh -NoProfile -ExecutionPolicy Bypass -File build.ps1
```

The output will be in `mRemoteNG/bin/x64/Release/`.

### Running Tests

```powershell
# Build test projects (from VS Developer Command Prompt)
msbuild mRemoteNGTests\mRemoteNGTests.csproj -restore -m "-verbosity:minimal" "-p:Configuration=Release" "-p:Platform=x64"

# Run tests (use the DLL path, not the .csproj)
dotnet test "mRemoteNGTests\bin\x64\Release\mRemoteNGTests.dll" --verbosity normal
```

### Updating dependencies

When an upgrade removes an API, check the maintainer's migration notes and identify the component that actually calls it. Test the supported replacement against the existing behaviour. For a transitive dependency, check whether the project uses the feature that brought it in. Record the evidence and any remaining compatibility limits in the [dependency inventory](docs/DEPENDENCIES.md).

Build all three Windows targets. Verify the app, native clients and loader DLLs against their target architectures. Run the shipping tests on each matching host. A cross-build alone cannot show whether Windows can start the package or embed a terminal session.

## Branch Naming Convention

| Prefix | When | Example |
|--------|------|---------|
| `fix/<issue>-<desc>` | Bug fix | `fix/2735-rdp-smartsize-focus` |
| `feat/<issue>-<desc>` | New feature | `feat/1634-protocol-token` |
| `security/<desc>` | Security hardening | `security/ldap-sanitizer` |
| `chore/<desc>` | Infra, deps, CI | `chore/sqlclient-sni-runtime` |

**Rules:**
- Include the issue number after `/` when an issue exists
- Lowercase, kebab-case, max 50 chars after prefix
- No tool prefixes (`codex/`, `copilot/`) in branch names

## Pull Request Workflow

1. Fork the repository
2. Create a branch from `v1.78.2-dev`: `git checkout -b fix/<issue>-<desc>`
3. Make your changes
4. Ensure all tests pass locally
5. Push and create a PR targeting `v1.78.2-dev` on upstream

### PR Guidelines

- Keep PRs focused — one fix or feature per PR
- Include the issue number in the PR title (e.g., "Fix #2735: RDP SmartSize focus loss")
- Add tests for new functionality
- Don't introduce new warnings

## Architecture Overview

See [ARCHITECTURE.md](docs/ARCHITECTURE.md) for a detailed breakdown of the system layers.

Key directories:
- `mRemoteNG/Connection/` — Connection data model and protocol implementations
- `mRemoteNG/Config/` — Serializers, settings, and data providers
- `mRemoteNG/Security/` — Encryption, key derivation, credential handling
- `mRemoteNG/UI/` — WinForms controls, windows, menus, and theme support
- `mRemoteNG/Tree/` — Connection tree model and operations
- `ExternalConnectors/` — Vault integrations (1Password, SecretServer, Passwordstate)

## Code Style

- Follow existing patterns in the codebase
- Use `[SupportedOSPlatform("windows")]` on all new public classes
- Prefer `new()` target-typed construction where the type is obvious
- Use file-scoped namespaces only in new files if the surrounding code uses them
- No unnecessary `using` statements

## Reporting Issues

- Use [GitHub Issues](https://github.com/robertpopa22/mRemoteNG/issues) to report bugs
- Include your mRemoteNG version, OS version, and steps to reproduce
- Attach the error log from `%AppData%\mRemoteNG\` if applicable

## Star the project

If this project helps you, please [star the repository](https://github.com/robertpopa22/mRemoteNG).

Some of the community tools we use set a public-star minimum before they will work with a project. [Qodo's free plan for open source](https://docs.qodo.ai/open-source-program) requires at least 200 stars on this repository, or on another public repository in the same GitHub organization. Other tools we use ask for more than that. A star is what keeps those tools available here.

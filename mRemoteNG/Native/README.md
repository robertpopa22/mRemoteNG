# PuTTYNG client builds

The application launches PuTTYNG as a separate process. Both historical output paths (`PuTTYNG.exe` and `Resources/PuTTYNG.exe`) must contain the same executable for the selected platform. Preserve the [PuTTY licence](PuTTY-LICENCE.txt) with redistributed copies.

| Platform | Source file | SHA-256 |
| --- | --- | --- |
| x64 | `../PuTTYNG.exe` | `bb53cc0d204f943dcb2639b505a7825411413500d75063932e4295fd7d9cc784` |
| x86 | `x86/PuTTYNG.exe` | `b7a3072aa9d674d007498444a1e326896394dc67853047c47e5bed9411054bea` |
| ARM64 | `arm64/PuTTYNG.exe` | `7cc36cb8b8d9dae989371b03c79023f0baf1bcbe44b084238b1e18106b084328` |

The x64 client remains the existing build. The x86 and ARM64 clients use [PuTTY 0.85](https://www.chiark.greenend.org.uk/~sgtatham/putty/) at `a3cce3a48d4ab12e0fccb32998b9042d4f7c3ff1` with the [PuTTYNG](https://github.com/robertpopa22/PuTTYNG) integration changes. The builds retain `InternalName=PuTTY` to select the existing embedding path. A name of `PuTTYNG` would advertise additional command-line switches.

To reproduce the two new clients, use a fresh directory per build with Visual Studio 2026 Build Tools, MSVC 14.52, the target architecture's C++ tools, a Windows SDK and CMake 4.5.2. Run the [build recipe](Build-PuTTYNG.ps1) with PowerShell 7 and `-Architecture ARM64` or `-Architecture x86`. Supply an empty directory with `-BuildRoot`. The upstream tag and scripted changes are versioned. Toolchain and timestamp differences may change the output hash.

The x86 and ARM64 clients use the static MSVC C runtime (`/MT`). Check the PE machine, embedded manifest, product version and both output hashes before packaging. Use `dumpbin /imports` to verify the two clients' import tables for dependencies on the Visual C++ Redistributable. The clients in this source tree are unsigned. The ARM64 build still needs a Windows on Arm connection and embedding test.

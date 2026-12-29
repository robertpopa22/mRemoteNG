# Free verification tools

These checks complement the full build, test suite, UI checks and existing CI. They
do not replace them. Use local report directories outside the checkout. Do not
enable paid plans, usage credits, automatic top-ups or paid scanning add-ons.

## Credit budget and stop conditions

Before and after each hosted review, read the provider's current usage page and
record the time, balance, expiry/reset date, selected review mode and measured
delta in the local operations report. A configured app is not permission to spend.
Do not assume a failed request or retry costs nothing. Do not retry until its
usage has been reconciled. Stop if entitlement, price or remaining quota is unclear.

| Provider | Free budget | Operating limit |
|---|---|---|
| Greptile | Confirmed OSS grant: 100 credits/month. At setup the displayed balance was 100 **trial** credits expiring 2026-11-30; do not add an unseen OSS grant to that balance | Use at most 80 verified available credits per cycle; reserve 20. Start with Base mode and one bounded review; inspect its actual debit before another. No Plus, Apex, TREX or automatic retriggers without checking their cost and the reserve |
| CodeRabbit | Public-repository review entitlement; provider-specific rate limits, not a verified numerical credit grant | Read Usage before/after a review. No `--use-credits`, paid usage-based reviews, Deep Scan, Coding Agent or trial conversion. If the allowance is unavailable, stop the hosted review and continue local checks |
| Semgrep CE | No hosted credits | Use the pinned local CE command only; no cloud login, Pro engine or AI triage |
| Stryker.NET | No hosted credits | Local pilot and HTML/JSON reports only; no dashboard subscription |
| Qodo | Paused; no usable free entitlement verified | Do not invoke or reactivate paid reviews |

The budget applies to the **shared organization balance**, so usage by another
repository must be deducted too. Never infer the balance from this document or
from the absence of invoices. Do not add payment methods, buy credits, enable
automatic top-ups or replace a free quota with a paid subscription. Included-trial
credits expiring do not authorize conversion. These checks are performed when
the procedure runs; no unattended credit-monitoring service is installed.

## Semgrep Community Edition

Requires PowerShell 7 and [uv](https://docs.astral.sh/uv/). Run from any directory:

```powershell
pwsh -NoProfile -File ./scripts/Invoke-Semgrep.ps1 -OutputDirectory "$env:TEMP/mRemoteNG-semgrep"
```

The script pins Semgrep 1.185.0 and 15 upstream C# rule files at commit
`a5ad1714f00c9f7fde980cab0ea1d6dc6d414fd2`. It downloads the rules and their license
for local use; they are not redistributed under this repository's GPL license.
See the [Semgrep Rules License](https://semgrep.dev/legal/rules-license/).
The scanner uses the CE engine, no service login, an isolated settings file,
metrics disabled and no version check. Package/rule downloads still use the network;
source and scan reports are not uploaded by this command.

Scope: authored C# in `mRemoteNG`, `ExternalConnectors` and `mRemoteNG.Plugins`.
The generated 7.9 MB NSwag `ExternalConnectors/DSS/SecretServerRestClient.cs` is
excluded explicitly: forcing it into the scan caused rule timeouts. Its authored
interface remains in scope. CE's C# analysis has language and single-function
limits; this is not whole-program data-flow analysis.

Each run creates a unique directory with `semgrep.json` and `semgrep.sarif`.
Exit **0** means a complete scan without findings; **10** means a complete scan
with findings. Nonzero scanner exits are preserved before interpreting findings,
so a partial scan cannot become a clean result.

Baseline on 16 November 2026: **727 files, 15 rules, 3 findings**, approximately
99.4% parsed lines, **23 PartialParsing diagnostics, exit 3**, no timeouts.
The first follow-up fixed the KiTTY path finding, leaving two SQL findings and
the same 23 parser diagnostics. The parser follow-up now scans **727/727 files
with the same 15 rules, zero parser errors and zero timeouts**, exit **10** for
the two documented SQL findings below. The scanned path set is unchanged; only
the existing generated NSwag exclusion remains. No rules, findings or parser
errors were suppressed. A complete scan with findings is distinct from a clean
scan and from whole-program analysis.

The 23 affected files contained 25 C# 12 primary constructors unsupported by the
pinned CE parser. Equivalent explicit constructors retain signatures, defaults,
base calls, validation and initialization behavior. An isolated before/after
probe reproduced the parsing failure; all affected files then parsed with the
same 15 rules. The full repository scan confirmed that all 23 errors disappeared.
This matches the [upstream grammar-gap report](https://github.com/semgrep/semgrep/issues/11923).
Until the CE parser supports this syntax, keep these constructors explicit; do
not feed rewritten copies to the scanner or exclude the source. Re-run the
actual pinned rules after syntax changes and inspect both `errors` and skipped
paths, because a successful no-op rule does not prove that relevant code parsed.

### Finding dispositions

- **KiTTY path construction — fixed.** `GetSession` now accepts only a raw leaf
  filename before accessing the Sessions directory. Rooted, traversal and nested
  paths are rejected rather than silently redirected to another filename. A
  source-linked Windows probe with real temporary files accepted all five invalid
  paths before the change and rejected all five afterwards. NUnit regression
  coverage also preserves literal percent-encoded filenames: display decoding
  happens only after reading the file. The usual UI enumeration already supplies
  leaf names; the regression exercises direct calls to the public provider.
  This addresses path syntax, not filesystem links or directory permissions.
  A focused repeat of the same 15 rules on this file passed with no findings or
  parser diagnostics; the later full scan also has no parser diagnostics.
- **`MSSqlDatabaseConnector.cs:28` and `OdbcDatabaseConnector.cs:34` — false
  positives for the current callers.** All 43 `DbCommand` call sites in 17 files
  were traced. These factories construct commands before callers bind their
  parameters; the pinned CE rule taints a nonliteral string parameter inside the
  factory without following the callers. Commands use literal SQL, code-defined
  schema identifiers or bound application values. The only user-supplied SQL
  identifier is the database name in `DatabaseConnectionTester.TryCreateDatabaseAsync`:
  its validation precedes connection and command creation and prevents bracket or
  statement-delimiter injection. `DatabaseCreationValidationTests` covers those
  payloads. The regex's end anchor may permit a final newline; this does not allow
  an identifier breakout and is not described as strict whole-string matching.
  `SqlDatabaseMetaDataRetriever` uses validated fixed table names and schema
  definitions from `DataTableSerializer`; migration batches are source constants.
  `SqlSafeUpdateHelper` receives three literal DELETE statements, and
  `SqlMigrationHelper` rewrites source-defined batches with bound row values.
  Keep both raw findings visible and repeat this caller review when SQL
  construction changes. This is source review, not live database acceptance.

## Stryker.NET mutation pilot

Requires the .NET 11 SDK and PowerShell. No hosted account or dashboard is used:

```powershell
pwsh -NoProfile -File ./scripts/run-mutation-tests.ps1 -OutputDirectory "$env:TEMP/mRemoteNG-mutation"
```

The local tool manifest pins Stryker.NET 5.2.0. On 29 December 2026, the
three-module pilot scored **99.18%** with .NET SDK 11.0.101. Of 425 generated
mutants, 359 were killed,
5 timed out and 3 survived. The denominator excludes 36 ignored mutants and
22 compile errors. No mutants were uncovered. Earlier results below use a
different tool version and generated set.

The pilot under `tests/mutation`
links the real `MainWindowPlacement.cs`, `RdpAdaptiveResolution.cs` and
`RdpNetworkStats.cs` source files and their NUnit tests rather than copying
product behavior. The separate projects avoid COM build constraints and the
application suite's WinForms startup fixture. This does **not** measure the
entire application, its UI or COM ActiveX integration.

Read `reports/mutation-report.html` and `reports/mutation-report.json` under the
output directory. The initial result was **62.07%**: 65 generated mutants,
36 killed, 21 survived, 1 uncovered, 1 compile error and 6 ignored; no timeouts.
The follow-up adds nine behavioral cases (16 total): stacked monitors, largest
overlap, overlap/distance ties, oversized windows and nearest-screen selection on
both axes, plus a null-screen-list assertion. That raised the score to **94.83%** on the
same 65 mutants: **55 killed, 3 survived, 0 uncovered, 1 compile error, 6 ignored**;
no timeouts. Product logic, mutation scope, thresholds and exclusions are unchanged.
The three survivors changed comparisons in `Clamp` at equality; each branch returned
the same bound at that point. The next follow-up replaced that handwritten clamp
with `Math.Clamp(value, min, Math.Max(min, max))`, preserving the oversized-window
behavior, and added an exact-fit boundary case (17 cases total).
The original placement pilot scored **100.00%: 48 of 48 scored mutants killed**, with 54 generated,
5 ignored by the existing default block filter and 1 compile error. No survivors,
uncovered mutants or timeouts remain. Fewer mutants are generated because the
handwritten branches no longer exist; this is not a like-for-like 65-mutant run.
Scope, thresholds and exclusions are unchanged. The report's source was compared
with the product file.

On 9 December 2026 the pilot was expanded to link `RdpAdaptiveResolution.cs` and
`RdpNetworkStats.cs` alongside `MainWindowPlacement.cs` (67 NUnit tests total).
The initial three-file pass scored **68.56%** across 440 generated mutants
(75 uncovered in `RecordProbe` / `ComputeProbeWindow` plus 36 boundary survivors).
Adding explicit boundary tests for non-zero timestamps, exact window/threshold
cutoffs, asymmetric four-sample medians, `Reset()` queue clearing, probe loss-band
transitions and sleep-cancelled open outages raised the three-file pilot to
**99.15%**: **350 of 353 scored mutants eliminated** (345 killed, 5 timeouts,
3 equivalent survivors — `List<uint>(MaxSteps + 1)` initial capacity,
`_probeWindow.Count > 1` vs `>= 1` on monotonic timestamps, and empty-window
zero division saturation — 0 uncovered, 36 ignored, 51 compile errors). Per-file
scores are **100.00%** (`48/48`) on `MainWindowPlacement.cs`, **99.21%**
(`126/127`) on `RdpAdaptiveResolution.cs`, and **98.88%** (`176/178`) on
`RdpNetworkStats.cs`. This still covers only the three linked pure-logic modules.

## Sonar coverage verification

Keep the existing quality thresholds and product exclusions unchanged. Resolve
each finding from its source; an executable name such as `op.exe` is not a secret.
Record a confirmed false positive on the individual server issue, with evidence,
instead of hiding it by renaming code or disabling a rule.

The Sonar workflow collects Visual Studio XML from the same grouped test runner
as nightly, including the isolated UI tests. It also imports measured Pester
coverage for `lab-msi-edition.ps1`:

```powershell
Install-Module -Name Pester -RequiredVersion 6.2.0 -Repository PSGallery -Scope CurrentUser -Force
./scripts/Invoke-PowerShellTests.ps1 -OutputDirectory "$env:TEMP/mRemoteNG-powershell-tests"
```

The fixture lives in the test project. Its seven tests mock the VM boundary and
check host orchestration, failure reporting and cleanup. They never execute the
guest installer blocks. Pester measured 85/170 lines; the generic Sonar XML keeps
every measured missed line as uncovered, and its values were checked against the
raw Cobertura report. Reports must be written outside the checkout.

The workflow waits for the server Quality Gate and fails when that gate fails.
An upload, local coverage estimate or successful build alone is not a green gate;
read back the analysis revision, conditions and remaining findings after push.

Verified on 16 November 2026: analysis `162e7c9d-4982-4935-bdf4-2a3e93effa12`
matches published product `b685313c0`. The gate passed all six conditions with
**80.55% new-code coverage** against the unchanged 80% threshold, overall coverage
59.5%, A/A/A ratings and zero open bugs/vulnerabilities. Eleven findings were
fixed and one executable-name false positive was individually resolved. The
6,786 maintainability findings and documented Semgrep analysis limits remain;
this is not a claim of a finding-free codebase. No hosted review was invoked.

After the parser follow-up, analysis `ca6927af-a7b8-4b37-94bd-c137f9305cb9`
matches published product `900efb02d`: all six gate conditions still pass, new-code
coverage is **80.69%**, overall coverage 59.5%, ratings A/A/A and zero open
bugs/vulnerabilities. The maintainability total is 6,789. Nightly and Sonar each
passed 4,129 tests; Pester passed 7/7. Thresholds and exclusions remain unchanged.

## CodeRabbit OSS

The [public-repository plan](https://www.coderabbit.ai/oss) has no minimum-star
requirement. `.coderabbit.yaml` configures review behavior, disables automatic
approvals and code-writing finishing touches, and keeps early-access features off.
Account billing and usage-credit controls are separate from this YAML file.

Verified 16 November 2026: the GitHub App is installed **only** on this repository
and the repository is listed in CodeRabbit review settings. The provider started
an automatic Advanced trial through 30 November; the billing page explicitly
says it moves to Free and nothing is charged. Paid usage products are disabled
(zero active products, $0 usage), no payment was submitted and no invoice exists.
The same page's estimated-plan-price panel displays $90; that display is not a
paid subscription or an OSS acceptance receipt. Do not activate an upgrade.

CLI 0.9.5 is installed locally, but its OAuth login requests `public_repo` access
across the account in both regions. That broader grant was declined: the
maintainer authorized only this repository. CLI authentication/review is therefore
**not active**. Use the commands below only after a suitably scoped authentication
method has been verified.
The repository-scoped GitHub App published a walkthrough and review result on
[Dependabot PR #245](https://github.com/robertpopa22/mRemoteNG/pull/245#issuecomment-6913568679).

The fork uses `main` directly: do not create an artificial branch or PR just to
invoke a reviewer. After installing the official CLI and authenticating the
correct account, review a concrete commit range without creating a PR:

```powershell
coderabbit auth status
coderabbit review --agent --committed --base-commit <reviewed-base-sha>
```

For tracked work in progress use `--uncommitted` instead. Do not add
`--include-untracked` without checking every file; local operations material must
never be sent. Never add `--use-credits`. Confirm the included/free allowance and
record authentication, rate-limit or service errors as such, not as a passed
review. Repository configuration alone does not prove service activation or a
completed review.

## Greptile OSS

The [OSS application](https://www.greptile.com/pricing/open-source) is for the
public GPL-2.0 repository `robertpopa22/mRemoteNG`. Submission, vendor acceptance,
app installation and a completed review are separate evidence. Do not substitute
a paid trial or Pro subscription for OSS acceptance. Keep access scoped to this
repository and do not create PRs merely to exercise the service.

**Accepted on 16 November 2026:** Greptile confirmed GPL-2.0/public-repository
eligibility at 80 stars, enrolled the repository, and grants **100 credits each
month** to the organization's shared balance. The organization displays Open Source
and reviews are enabled for this repository. Greptile published a review on
[Dependabot PR #245](https://github.com/robertpopa22/mRemoteNG/pull/245#issuecomment-6944500903).
Greptile now pauses reviews for Dependabot. The initial trial credits expire on
30 November. Use the displayed balance for spending decisions. No payment
method or Pro upgrade was added. Automatic approvals remain disabled and optional
learning from usage was turned off. Both GitHub App grants are restricted to this
one repository; the maintainer explicitly approved their displayed code/workflow
write permissions.

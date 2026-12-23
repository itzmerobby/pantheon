---
name: terminal-shp
description: The user's guide for running terminal commands in shp (shell plus), a portable PowerShell 7 (pwsh) environment with a custom profile: portable tools, helpers, navigation, files, processes, environment, native programs, quoting, safety. Use when giving or running commands for an shp / pwsh terminal.
---

# Terminal: shp (shell plus)

## Assumptions

- The shell is `shp` ("shell plus"): portable PowerShell 7 (`pwsh.exe`, Core edition) on Windows, **not** Windows PowerShell 5.1 (`powershell.exe`).
- `shp.cmd` sets `PWSH_PROFILE` to `Tools\shp\profile.ps1` and launches `Tools\pwsh\pwsh.exe -NoLogo`.
- Do not assume Windows PowerShell 5.1 quirks apply. PowerShell 7+ syntax (`&&`, `||`, `? :`, `??`, `??=`, `?.`, `-AsHashtable`, `-AsByteStream`, `-Parallel`, `utf8NoBOM`, `Join-String`, `Get-Error`, `$PSStyle`) is available.
- State it when a command would differ in `cmd.exe`, bash, or Windows PowerShell 5.1.
- If a command fails with a parameter or syntax error that looks like a version problem, confirm with `$PSVersionTable.PSVersion`.
- Non-interactive / redirected invocations load `profile.ps1`, which may print a non-fatal `Set-PSReadLineOption` message when the console lacks virtual terminal processing. Ignore it unless the command itself fails.

## Portable environment (`profile.ps1`)

- `$Root` is the portable root directory (shown as `~` in the `SH+ <cwd>> ` prompt). `$ToolRoot` is `$Root\Tools`.
- `profile.ps1` prepends available portable tool directories to `$env:PATH` (do not assume system-installed versions): `vscode/bin`, `git\cmd`, `git\bin`, `nodejs`, `java\bin`, `dotnet`, `pwsh`, `gh\bin`, `gh`, `copilot`, `copilot\bin`, `agy`, `agy\bin`, `opencode`, `opencode\bin`.
- Environment variables set by the profile when those folders exist:
  - `JAVA_HOME` → `$ToolRoot\java`
  - `DOTNET_ROOT` → `$ToolRoot\dotnet`, `DOTNET_MULTILEVEL_LOOKUP = '0'`, `DOTNET_CLI_TELEMETRY_OPTOUT = '1'`, `DOTNET_NOLOGO = '1'`
  - `NPM_CONFIG_PREFIX` → `$ToolRoot\nodejs`
  - `POWERSHELL_TELEMETRY_OPTOUT = '1'`
- Helper functions defined by the profile:
  - `ll` — `Get-ChildItem -Force @args`
  - `..` — `Set-Location ..`
  - `which <name>` — returns the resolved executable path (`(Get-Command $name -ErrorAction SilentlyContinue).Source`)
  - `tools` — prints resolved paths for `git`, `node`, `npm`, `java`, `dotnet`, `pwsh`, `gh`, `copilot`, `agy`, `opencode`

## Safety

- Preview destructive commands first with `-WhatIf` (`Remove-Item`, `Move-Item`, `Stop-Process`, `Set-ItemProperty`, and most state-changing cmdlets support it).
- Never run `Remove-Item -Recurse -Force` on a path built from a variable that might be empty. Check it first: `if (-not $targetPath) { throw 'targetPath is empty' }`.
- Use `-LiteralPath` instead of `-Path` when a path may contain `[`, `]`, `*`, or `?`.
- Do not change system-wide settings (registry under `HKLM`, machine environment variables, services, firewall, execution policy) without saying so in the reply first.
- Prefer `-Scope CurrentUser` for settings that offer a scope (`Set-ExecutionPolicy`, `Install-Module`).
- Do not disable security features (Defender, UAC, SmartScreen) as a shortcut to fix an error.

## Writing commands

- Give one command or one short pipeline per code block, ready to paste.
- Use full cmdlet names and full parameter names (`Get-ChildItem -Recurse`, not `gci -r`). Aliases are fine only for the shortest interactive commands like `cd`, `ls`, and `ll`.
- Chain dependent steps with `&&` and fallback steps with `||`. Use `;` when steps should run regardless of the previous result.
- Work with objects: filter with `Where-Object`, shape with `Select-Object`, sort with `Sort-Object`. Do not parse text with regex when a property exists.
- Prefer `-ErrorAction Stop` with `try`/`catch` when a failure should halt the sequence.
- Use `Format-Table`/`Format-List` only as the last pipeline step, since it breaks further piping.
- For machine-readable output use `ConvertTo-Json -Depth 5` and `ConvertTo-Csv`.

## Navigation and files

- Show where you are with `Get-Location`. Change directory with `Set-Location -LiteralPath`.
- Include hidden and system items with `Get-ChildItem -Force` (or `ll`).
- Test before acting: `Test-Path -LiteralPath $path`.
- Build paths with `Join-Path`, never string concatenation.
- Read files with `Get-Content`; use `-Raw` when the whole text is needed as one string, `-Tail`/`-TotalCount` for large files, and `-AsByteStream` for binary reads.
- PowerShell 7 defaults to UTF-8 without a BOM for text output (`Set-Content`, `Out-File`, `>`). Still specify `-Encoding utf8NoBOM` when encoding matters explicitly.
- Copy, move, and delete with `Copy-Item`, `Move-Item`, `Remove-Item`. Use `-Recurse` only when needed.
- Find files by content with `Select-String -Path ... -Pattern ...` (or `git grep` inside a git repo).

## Processes, services, and ports

- List processes with `Get-Process`. Stop with `Stop-Process -Id <id>` and confirm with `-WhatIf` first.
- Find what holds a port: `Get-NetTCPConnection -LocalPort <port> | Select-Object LocalPort, State, OwningProcess`.
- Manage services with `Get-Service`, `Start-Service`, `Stop-Service`, `Restart-Service`. Say so when a service change affects the system.
- Start a program detached with `Start-Process`. Use `-Wait` to block, `-PassThru` to get the process object, and `-Verb RunAs` to elevate a non-elevated terminal.
- Check whether the current terminal is elevated:
  `([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)`

## Environment variables

- Read with `$env:NAME`. Set for the current session with `$env:NAME = 'value'`.
- Remember that `shp` sets portable tool variables (`JAVA_HOME`, `DOTNET_ROOT`, `NPM_CONFIG_PREFIX`, and prepended `PATH`) inside `profile.ps1`.
- Persist for the user with `[Environment]::SetEnvironmentVariable('NAME', 'value', 'User')`. Use `'Machine'` only when the user asks, and say that it affects every account.
- A persisted variable does not appear in terminals that are already open. Say that a new terminal is needed.
- Append to `PATH` without overwriting it: `$env:Path += ';C:\tools'` for the session.

## Running native programs

- Call a program whose path contains spaces or that starts with a quote with the call operator: `& 'C:\Program Files\Tool\tool.exe' --flag`.
- Check the result with `$LASTEXITCODE` after native commands (`&&`/`||` also respect `$LASTEXITCODE` in PowerShell 7).
- Prefer `curl.exe` explicitly when you mean curl, so commands stay unambiguous across shells and PowerShell versions.
- Avoid `Invoke-Expression`. Pass arguments as separate tokens or a splatted array instead of building a command string.
- Prefer checking which binary will run with `which <name>` or `tools` when portable vs system tools could collide.

## Quoting

- Single quotes `'...'` are literal. Double quotes `"..."` expand `$variables` and `$(subexpressions)`.
- Escape a literal `$` or `"` inside double quotes with the backtick: `` `$ `` and `` `" ``.
- To put a single quote inside a single-quoted string, double it: `'it''s'`.
- PowerShell 7.3+ passes native-command quotes much more reliably than 5.1, but single quotes around inline scripts remain the cleanest choice: `node -p 'process.versions.node'`.
- For long or awkward text, use a here-string (`@' ... '@` for literal, `@" ... "@` for expanding) and pass it through a variable or a file.

## Execution policy and scripts

- Run a script file with `.\script.ps1`. The leading `.\` is required for the current directory.
- Launch scripts with `pwsh` (or `shp`), not `powershell`: `pwsh -NoProfile -ExecutionPolicy Bypass -File .\script.ps1`.
- If scripts are blocked, set the policy for the current user: `Set-ExecutionPolicy -Scope CurrentUser RemoteSigned`.
- Start scripts with `Set-StrictMode -Version Latest` and `$ErrorActionPreference = 'Stop'`.
- For anything beyond a short pipeline, or anything that will be reused, write a `.ps1` file instead of a pasted block.

## Output to the user

- Say which directory a command expects to run from when it matters.
- When a command changes state, say what it changes before the code block.
- When a command may need a new terminal, a reboot, or a re-login, say so.
- When the user pastes an error, quote the exact message and fix that message. Do not guess at a different problem.

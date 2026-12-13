# Task board (deterministic)

A task is **DONE** only when its measure passes on GitHub Actions (`windows-latest`), never on the agent's word.
`scripts/scoreboard.ps1` prints the scoreboard for T01–T12 in the job summary of the `ci` workflow
(`gh run view <id> --log | grep "=>"`, or the run's Summary page).

## Rules for every agent

1. Work only in your own worktree and branch. Never push to `main`; the orchestrator merges.
2. **Frozen contracts**: `src/IntBackups.Domain/Model.cs`, the signatures in `Rules.cs`, `src/IntBackups.Application/Ports/Ports.cs`, the
   signatures in `UseCases/UseCases.cs`, the class names and constructors in `src/IntBackups.Infrastructure/Adapters.cs`, and **all
   existing test files**. Do not edit them. If a contract is wrong, stop and report it to the orchestrator.
3. Hexagonal dependency rule: Domain → nothing; Application → Domain; Infrastructure → Application; Desktop → all (composition root only).
   No `System.IO` in Domain or Application.
4. No local .NET SDK exists on this machine: push your branch and read the CI result (`gh run watch`, `gh run view --log-failed`).
5. Commit with conventional messages, e.g. `feat(core): T04 run backup happy path`. Author email is already configured.
6. When all your tasks show DONE on your branch, open a PR to `main` titled `<agent>: <tasks>` and stop.

## Tasks

| ID | Owner | Spec | Scope | Deterministic measure |
|---|---|---|---|---|
| T01 | core | RF-004, RF-005, RF-014 | `ArchiveNaming` | `dotnet test --filter Task=T01` passes |
| T02 | core | RF-008, RF-011, RF-007 | `OutcomeRules`, `Messages` | `Task=T02` passes |
| T03 | core | RF-001, RF-002, RF-009 | `TaskValidation`, `Schedule` | `Task=T03` passes |
| T04 | core | US1, US2, RF-003..006 | `RunBackup` happy path | `Task=T04` passes |
| T05 | core | RF-008, RF-014, edge cases | `RunBackup` failures | `Task=T05` passes |
| T06 | core | US4, RF-007 | `RunBackup` lock retry | `Task=T06` passes |
| T07 | core | RF-001, RF-002, RF-009, RF-010 | `SaveTask`, `RunDueTasks`, `GetDashboard` | `Task=T07` passes |
| T08 | infra | Entities | `JsonStore` | `Task=T08` passes |
| T09 | infra | RF-004, RF-006 | `ZipArchiver`, `Sha256Checksum` | `Task=T09` passes |
| T10 | infra | RF-008, RF-014 | `LocalFileSystem` | `Task=T10` passes |
| T11 | infra | RF-007 | `RestartManagerLockDetector` | `Task=T11` passes **on Windows** |
| T12 | infra | RF-002 | `SystemClock`, `TaskDelay` | `Task=T12` passes |
| T13 | desktop | RF-013 | WinUI 3 app shell + composition root | CI job `desktop` publishes `src/IntBackups.Desktop` (win-x64, self-contained, unpackaged) with exit 0 |
| T14 | desktop | US1–US4 end to end | `--smoke-test` mode | CI step runs the published exe with `--smoke-test` and exits 0 (see below) |
| T15 | desktop | RF-010..013, US3, CE-001, CE-003 | View models + tray + notifications | Every test tagged `Task=T15` in `tests/IntBackups.Presentation.Tests` passes; required test list below |
| T16 | desktop | Goal: installer | Inno Setup installer + release workflow | CI job `installer` builds `IntBackups-Setup-<version>.exe`, installs it with `/VERYSILENT /CURRENTUSER`, asserts the exe exists, uninstalls with exit 0, and uploads the setup as an artifact; on tag `v*` attaches it to a GitHub Release |

### T13 details
- `src/IntBackups.Desktop` (WinUI 3, Windows App SDK latest stable, `net10.0-windows10.0.19041.0`, `WindowsPackageType=None`,
  `WindowsAppSDKSelfContained=true`, `SelfContained=true`, `RuntimeIdentifier=win-x64`).
- `src/IntBackups.Presentation` (`net10.0`, CommunityToolkit.Mvvm): view models only, no WinUI types, so they test on any OS.
- Data in `%LOCALAPPDATA%\IntBackups`. Single instance: a second launch brings the first window forward.
- Closing the window hides it to the tray; the scheduler (`RunDueTasks` every 30 s, `DispatcherQueueTimer` or `PeriodicTimer`) keeps running.

### T14 smoke test
`IntBackups.Desktop.exe --smoke-test <dataDir> <sourceDir> <dest1> <dest2>` must, without showing a window: build the real composition
root with `JsonStore(dataDir)`, save a task "Smoke" with that source and both destinations, run `RunBackup` manually, print the
execution as JSON to stdout, and exit 0 only when the outcome is `Success` and both `dest*/Smoke/Smoke_<today>_manual.zip` exist.
The CI step then also checks the two files have the same SHA-256.

### T15 required tests (names are the measure)
- `MainViewModel_lists_tasks_with_light_colors`: Green `#2E7D32`, Yellow `#F9A825`, Red `#C62828`, None `#9E9E9E`.
- `BackupNow_runs_selected_task_as_manual_in_one_command` (CE-001: select task + one click).
- `BackupNow_is_disabled_without_selection_and_while_running`.
- `Unread_notices_panel_shows_messages_and_mark_read_removes_them`.
- `Tray_state_follows_overall_light` (icon key `tray-green|tray-yellow|tray-red|tray-none`).
- `TaskEditor_shows_destination_inside_source_warning` (RF-009, Spanish message).
- `TaskEditor_allows_any_number_of_destinations` (RF-001).
- `Technical_details_are_hidden_by_default` (RF-013: checksums, paths and errors only in a "Detalles" view).
- `Lock_prompt_text_is_spanish` → `"Cierra World Office para que se ejecute el respaldo"`.

UI language: Spanish. Large fonts (≥ 16 px body), one primary button "Hacer backup", task list on the left (US2).
Tray icon: `H.NotifyIcon.WinUI`; app notifications: in-app banner + `AppNotificationManager` toast.

### T16 details
- `installer/IntBackups.iss`: per-user install (`PrivilegesRequired=lowest`), Spanish wizard, Start menu and desktop shortcut,
  start at login (`HKCU\...\Run` with `--minimized`), no admin prompt.
- `.github/workflows/release.yml`: on `v*` tags, build, smoke test, package, `gh release create` with the setup exe.

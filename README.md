# IntBackups

Simple Windows 11 desktop app that backs up data folders (for example World Office databases) to several destinations at a fixed time, with a traffic-light status and a tray icon. Spec: [spec.md](spec.md).

**Install guide:** [docs/INSTALL-GUIDE.md](docs/INSTALL-GUIDE.md).

**Download:** get `IntBackups-Setup-<version>.exe` from the [Releases](../../releases) page and double-click it. No admin rights needed.

## Architecture (hexagonal)

```
Domain          pure rules: naming, outcome/traffic light, validation, schedule
Application     ports (interfaces) + use cases: RunBackup, SaveTask, RunDueTasks, GetDashboard
Infrastructure  driven adapters: JSON store, zip, SHA-256, file system, Windows Restart Manager
Presentation    view models (testable on any OS)
Desktop         WinUI 3 shell, tray icon, notifications, composition root
```

Work is split into deterministic tasks in [docs/TASKS.md](docs/TASKS.md); CI on `windows-latest` is the judge.

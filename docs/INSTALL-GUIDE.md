# Installation guide (for the person setting it up)

Time needed: about 15 minutes. Do it on grandpa's own Windows 11 user account; no admin password is needed.

## Before you start

- Have the external disk (and any other destination, e.g. a OneDrive or Google Drive folder) plugged in and working.
- Know where the data lives. For World Office, open World Office and look for the database/data folder in its settings,
  or ask the vendor. Don't guess: back up the folder that actually holds the company files.
- Close World Office while you test.

## 1. Download and install

1. Go to <https://github.com/devsergioherrera/int-backups/releases/latest> and click `IntBackups-Setup-x.y.z.exe`.
2. Open the downloaded file. Windows will show **"Windows protected your PC"** (the installer is not code-signed yet):
   click **More info** → **Run anyway**.
3. The wizard is in Spanish: click **Siguiente** → **Instalar** → keep **"Abrir Respaldos"** ticked → **Finalizar**.

What the installer does:
- Installs to `%LOCALAPPDATA%\Programs\IntBackups` (only for this Windows user).
- Creates a **Respaldos** shortcut on the desktop and in the Start menu.
- Starts the app automatically, hidden in the tray, every time Windows starts.

## 2. Create the backup task

1. In **Mis respaldos**, click **Nueva tarea**.
2. **Nombre**: something short, e.g. `WorldOffice`.
3. **Hora de cada día**: the time when the computer is usually on and World Office is closed (e.g. 18:00).
4. **Agregar carpeta**: pick the data folder(s).
5. **Agregar destino**: add every place for a copy (internal disk, external disk, cloud folder). There is no limit.
   A destination inside the data folder is rejected with a warning: pick another place.
6. Click **Guardar**.

### World Office installed on the PC (local)

World Office's live database is in use all day, so don't back that up. Back up the folder where World Office's
**scheduled backups** are written. If you don't know it, open the backup settings in World Office, or search for
the backup files in PowerShell (read only):

```powershell
Get-ChildItem C:\,D:\ -Recurse -Include *.bak,*.zip,*.rar -ErrorAction SilentlyContinue |
  Sort-Object LastWriteTime -Descending | Select-Object -First 30 LastWriteTime, Length, FullName
```

- The newest file with World Office's company name, dated at its scheduled hour, shows the folder.
- Set this app's time at least one hour after World Office's backup.
- Each run zips the whole folder. If old backups pile up there, the copies grow every day.
- If the folder is inside `Program Files`, Windows may deny access: change World Office to write to e.g. `C:\BackupsWO`.

## 3. Test it once, together

1. Select the task on the left and click **Hacer backup**.
2. The task should turn **green**. Open each destination: you'll find a `WorldOffice` folder containing
   `WorldOffice_YYYY-MM-DD_manual.zip`.
3. Test the warning: open World Office and click **Hacer backup** again. The app should say
   *"Cierra World Office para que se ejecute el respaldo"*. Close World Office: the backup starts at the next check (within 5 minutes).
   (It retries every 5 minutes for 30 minutes, then turns red.)
4. Check the tray icon (next to the clock, maybe under the **^** arrow). It shows the last result's color, and clicking it
   opens the app. Tip: drag it out of the **^** menu so grandpa always sees it.

## 4. Explain it to grandpa (2 minutes)

| Color | Meaning | What to do |
|---|---|---|
| 🟢 Green | Everything was copied | Nothing |
| 🟡 Yellow | One place failed (e.g. disk unplugged) | Plug in the disk, then press **Hacer backup** |
| 🔴 Red | The backup failed | Read the message in **Avisos sin leer**, or call you |

- Messages appear under **Avisos sin leer**; **Entendido** clears them.
- To back up right now: open **Respaldos**, click **Hacer backup**.
- Closing the window doesn't stop the app: it keeps running in the tray.

## Good to know

- **The computer must be on** at the scheduled time and the app running (it starts with Windows). A backup missed
  because the PC was off is not made up later. Pick a time when the PC is usually on, or press **Hacer backup**.
- Backups are never overwritten or deleted. Old zips pile up, so delete very old ones by hand now and then.
- Technical details (paths, checksums, errors) are under **Detalles** for you, hidden from grandpa by default.
- Settings and history: `%LOCALAPPDATA%\IntBackups`.
- **Restore**: open the zip from the most recent date on any destination and copy the folder back (with World Office closed).
- **Update**: download the new setup and run it over the old one; tasks are kept.
- **Uninstall**: Windows Settings → Apps → IntBackups → Uninstall. Existing backups stay on the destinations.

<h1 align="center">Recycle Bin Grief Counseling</h1>

<p align="center"><b>Every file you throw away deserves a proper send-off. The Department of Bereavement is here for you.</b><br>
Program No. 4 from the <a href="https://github.com/revjmoney/office-of-useless-software">Office of Useless Software</a>.</p>

<p align="center">
  <a href="https://buymeacoffee.com/revjmoney"><img src="docs/img/buy-me-a-coffee.svg" width="300" alt="Buy me a coffee"></a>
</p>

<p align="center">By Rev. J. Money · <a href="https://jmscnc.com">jmscnc.com</a></p>

## A notice from the Department of Bereavement

When a file is sent to the Recycle Bin, the Department regrets to inform you. A small notice appears in the corner of your screen. You may **Attend** the service or **Send flowers**. If you are busy, a quiet service is held without you, and Doris signs the guestbook on your behalf.

| Service | Detail |
|---|---|
| The notice | The file's name, what it was, how old it was and how much it weighed. Black border, one lily. It never takes your keyboard. |
| The funeral | A headstone, a eulogy written from the file's own particulars ("It served faithfully in Downloads, and was never opened."), an organ hymn composed for the Department, and a guestbook for you to sign. |
| Joint services | Several files deleted together share one service. |
| State funeral | More than 50 files, or more than 1 GB, at once. The flag goes to half mast and the departed pass in procession. The organ waits for you to press **Begin the service**. |
| Miracles | Restoring a file from the Bin is a miracle. The Department withdraws its condolences and sends an invoice for the flowers. |
| Interment | Emptying the Bin lays everything in it to rest. |
| Book of Remembrance | Every service, its mourners and your signatures, in the tray menu. |
| Mourners | Office regulars attend when they can. Doris sends her regards. |
| Samples | **Hold a sample funeral** and **Hold a sample state funeral** in the tray menu, for demonstrating to colleagues. `GriefCounseling.exe /demo` runs the whole repertoire; `/sample` holds one funeral. |

Files deleted with Shift+Delete, or from a command line, never pass through the Recycle Bin. They die unattended. The Department regrets this.

## Install

Windows 10 or 11 with .NET Framework 4.5 or later, which they include. Nothing to download. Build it with the compiler Windows already has:

```powershell
powershell -ExecutionPolicy Bypass -File .\Build.ps1
```

Then run `GriefCounseling.exe`. It waits in the tray (a small headstone) until something is deleted.

## What it really does to your PC

*This section is not a joke.*

- **Exit:** **Ctrl+Alt+Q** closes every window and quits, and so does **Leave** in the tray menu. Ctrl+Alt+Q is shared with the other programs from the Office of Useless Software: one press closes all of them. If a different program has taken the shortcut, Recycle Bin Grief Counseling refuses to start.
- **It only reads the Recycle Bin.** It watches the folder `X:\$Recycle.Bin\<your user id>` on each fixed drive and reads the small index files Windows keeps there: each deleted item's original path, size and deletion time. It also reads when the deleted item was created and, for a deleted folder, counts up to 51 of the files inside. **It never opens, restores, deletes, moves or changes anything in the Bin or anywhere else, and never reads what is inside a file.** It does not touch Windows settings.
- **Watching the Bin:** Windows tells the program when the Bin folders change, and the program also looks once every 30 seconds in case a change was missed. The watch is held with full sharing, so Explorer can still restore and empty the Bin as usual. External USB hard drives count as fixed drives: while the program runs, Windows may report them as in use when you try to remove them safely. Quit the program first (Ctrl+Alt+Q).
- **Restores** are recognized by checking whether a file with the same creation time and size is back at its old path.
- **Saved data:** `%LOCALAPPDATA%\GriefCounseling\book.txt` (the Book of Remembrance: date, kind of service, **file names** but not their folders, the closing line, flowers, guestbook entries; the last 500 services) and `settings.txt` (notices, quiet services, mute, a service count). Nothing else is written. **Clear the Book** in the Book window empties it.
- **Sound:** a soft chime with each notice, and the organ during a funeral you attend or begin. **Quiet services** turns the organ off; **Mute** turns everything off. Sounds are made by the program itself; nothing is downloaded.
- **Windows:** notices never take keyboard focus and stay out of the way of an auto-hidden taskbar. While a full-screen app (a game or a film) is in front, notices are skipped and a state funeral waits until it is gone.
- **Quiet hours:** honors the [Department of Quiet Hours](https://github.com/revjmoney/office-of-useless-software/blob/main/docs/quiet-protocol.md) (Office No. 7). While it says Bereavement is quiet, every death gets a quiet service at once (no notice, no chime, no organ) and miracles and interments are not announced. One state funeral may wait and opens two minutes after quiet ends; any more are held quietly. Samples and demonstrations you ask for still happen. Without Quiet Hours nothing changes.
- **No network, no telemetry, no autostart, no installer, no admin rights.** The only link is **About the Department**, which offers to open the Office's catalog in your browser when you ask.
- **Startup:** it reads each index file in the Bin once when it starts, so a very full Bin (tens of thousands of items) delays it by a moment.
- **Removal:** run `GriefCounseling.exe /forget` (or **Forget everything** in the tray menu) to delete that folder, then delete the program.

## Status

**Pre-release.** The automated tests pass with a simulated pair of monitors (one at 125%), a simulated Recycle Bin and windows placed off-screen. Reading the real Bin has been checked on one PC, with a scratch file and a scratch folder deleted, seen, restored and seen again, and a sample funeral has been shown on a real monitor at 125%. Notices and state funerals have not been seen on a real desktop yet.

```powershell
powershell -ExecutionPolicy Bypass -File .\Test.ps1
```

## Support

Grief is free. Coffee is not.

<p align="center">
  <a href="https://buymeacoffee.com/revjmoney"><img src="docs/img/buy-me-a-coffee.svg" width="300" alt="Buy me a coffee"></a>
</p>

For products that do something, visit **[jmscnc.com](https://jmscnc.com)**.

## License

[GPL-3.0](LICENSE). Copyright © 2026 Rev. J. Money, [jmscnc.com](https://jmscnc.com).

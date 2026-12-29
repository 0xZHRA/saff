# Performance

Measured on the 2.0.0 build, next to 1.2.0 (the last version called Prayer Times Taskbar), on the same PC on the same day.

**Machine:** Windows 11 Home (build 26300), Intel Core i7-12700H, 1920×1080 at 100% scale.
**Settings:** 3 prayers, timer running. Another always-on-top widget was running at the time.

| | 1.2.0 | 2.0.0 | How it was measured |
|---|---|---|---|
| File size | 151,552 bytes | 98,816 bytes | The `.exe`, fonts and icon included |
| CPU work | 13.3 to 16.9 million cycles per second | 2.5 to 3.3 million | `QueryProcessCycleTime` over 30 to 40 s, 2 to 3 runs |
| CPU time | 281 to 531 ms per minute | 31 to 125 ms | `TotalProcessorTime`, same runs. It moves in steps of about 16 ms, so it is rough |
| Start-up | 305 ms | 297 ms | From start until the widget is visible. Middle value of 12 runs each, taken in turns, just before the rename |
| Memory | 23.6 MB private | 22.9 MB private | `PrivateMemorySize64` |
| Handles | 262 kernel, 28 GDI | 256 kernel, 28 GDI | `HandleCount`, `GetGuiResources` |
| Network | none | none | There is no networking code |

## Where the savings come from

- **Only the timer is redrawn each second.** The prayer list is redrawn when it changes. Before, everything was redrawn every second.
- **One picture is kept and reused.** Windows reads the same memory the app draws into, so nothing is copied.
- **It looks at the taskbar 4 times a second,** to follow it and to hide for fullscreen apps, but only acts when something changed. When you hide the widget yourself, it checks every 5 seconds.
- **The fonts hold only the letters the app uses.** That is 52 KB instead of 122 KB.
- **Prayer times are calculated once a day** and kept.

## Measure it yourself

```powershell
$p = Start-Process .\Saff.exe -PassThru
Start-Sleep 10; $c0 = $p.TotalProcessorTime
Start-Sleep 60; $p.Refresh(); $c1 = $p.TotalProcessorTime
"CPU ms per minute: $(($c1 - $c0).TotalMilliseconds)"
"Private MB: $([math]::Round($p.PrivateMemorySize64 / 1MB, 1))"
```

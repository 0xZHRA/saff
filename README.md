<div align="center">

<img src="docs/images/hero.png" alt="Saff showing prayer times in the Windows taskbar" width="100%">

# Saff (صفّ)

**Prayer times, in line on your taskbar.**<br>
A tiny, offline Windows widget that shows prayer times in the taskbar.

[**Download for Windows**](https://github.com/0xZHRA/saff/releases/latest/download/Saff.zip)
&nbsp;·&nbsp; [Website](https://0xzhra.github.io/saff/)
&nbsp;·&nbsp; [العربية](README.ar.md)

![Windows 10 and 11](https://img.shields.io/badge/Windows-10%20%2F%2011-6B1F2A)
![Size: 97 KB](https://img.shields.io/badge/size-97%20KB-6B1F2A)
![Works offline](https://img.shields.io/badge/internet-not%20needed-6B1F2A)
![MIT license](https://img.shields.io/badge/license-MIT-6B1F2A)

<sub>Formerly "Prayer Times Taskbar" ([how to upgrade](#upgrading-from-prayer-times-taskbar)).</sub>

</div>

## Features

- **1, 2 or 3 prayers.** Fewer prayers means bigger text. You can hide the previous prayer.
- **16 Saudi cities.** Dhahran, Khobar, Dammam, Jubail, Al-Ahsa, Riyadh, Makkah, Madinah, Jeddah, Taif, Buraydah, Hail, Tabuk, Abha, Jazan and Najran.
- **Offline.** Times are calculated on your PC. There is no network code.
- **Movable.** Drag it along the taskbar if it covers something, then lock it in place.
- **Easy to hide.** Click the Saff icon next to the clock. It also hides for fullscreen apps on the same monitor.
- **Small details.** The text is dark on a light taskbar. On Fridays, Dhuhr shows as الجمعة.

The interface is in Arabic only for now.

## How the timer works

<img src="docs/images/timer.png" alt="Counts down before the prayer, up for 30 minutes after the adhan, then moves to the next prayer" width="100%">

It counts down to the next prayer, then up for 30 minutes after the adhan, then moves on. Sunrise never counts up. Click the widget to switch between the timer and a clock.

<img src="docs/images/sizes.png" alt="The widget with three, two and one prayers" width="100%">

## Install

You need Windows 10 or 11.

1. [Download the zip](https://github.com/0xZHRA/saff/releases/latest/download/Saff.zip), right-click it and choose **Extract All**.
2. Move `Saff.exe` to a permanent folder and open it.
3. If Windows shows "Windows protected your PC", click **More info**, then **Run anyway**. This appears because the app is not code-signed.
4. **Choose your city:** right-click the widget, then **المدينة** (City). The default is Dhahran.
5. To start it with Windows, right-click the widget and tick **التشغيل مع ويندوز**.

It starts at the left end of a centred Windows 11 taskbar (the right end on Arabic Windows), otherwise beside the tray icons.

## Upgrading from Prayer Times Taskbar

Do steps 1 to 3 above. Saff copies your old settings and startup entry, and closes the old version. Then you can delete `PrayerTimesTaskbar.exe`.

## Remove it

1. Right-click the widget and untick **التشغيل مع ويندوز**.
2. Right-click it again and choose **خروج** (Exit).
3. Delete `Saff.exe`.

Your settings stay in `HKCU\Software\Saff` in the registry and are safe to delete.

## Performance

| | |
|---|---|
| App | 97 KB, one file, fonts included |
| Download | 52 KB |
| Start-up | about 0.3 s |
| CPU | about 0.1% of one core |
| Memory | 23 MB private |

Measured on Windows 11 with an Intel Core i7-12700H. See [docs/PERFORMANCE.md](docs/PERFORMANCE.md).

## Accuracy

Saff uses the **Umm al-Qura** method: Fajr at 18.5°, Asr when a shadow is as long as its object (shadow factor 1), and Isha 90 minutes after Maghrib (120 in Ramadan). Elevation is not included.

Times are rounded the way the official tables do it. Checked against 750 times for 5 cities from a published copy of the 2026 tables, 96% matched exactly and none was more than 1 minute off. A minute or two of difference from your local mosque is normal.

It covers Saudi cities only (UTC+3). Prayer times stay in Saudi time whatever time zone your PC uses.

## Build from source

You don't need Visual Studio. Windows already has the C# compiler and .NET Framework 4.

```bat
git clone https://github.com/0xZHRA/saff
cd saff
build.bat
```

This makes `Saff.exe` from one source file, [`src/Saff.cs`](src/Saff.cs). For development:

- `build.bat /define:SHIFT` moves the clock by `SAFF_SHIFT` minutes (an environment variable), to test the timer.
- `build.bat /define:SHOTS` adds `--shot`, which saves the widget as a PNG.

## Contributing

Issues and pull requests are welcome. Ideas: more cities, an English interface, an iqama countdown.

To add a Saudi city, put `new City("name", lat, lng)` at the **end** of the `Cities` list. The saved setting is the position in the list, so any other place changes the city of current users. A city outside Saudi time needs a code change, because UTC+3 is fixed.

## Credits and licence

- Prayer time formulas: [PrayTimes.org](http://praytimes.org) by Hamid Zarrabi-Zadeh
- Font: [Tajawal](https://fonts.google.com/specimen/Tajawal) by Boutros Fonts, [SIL Open Font License 1.1](fonts/OFL.txt)
- Code: [MIT License](LICENSE)

# DCS Loadout Manager

A small Windows program for the weapon loadout presets of DCS World. Choose an aircraft, see its presets, create new ones,
change or delete them. The presets appear in the **Mission Editor** and in the **rearming window of the ground crew**.

![Screenshot](screenshot.png)

(The picture shows a simple outline. With DCS installed, the app shows the pictures of the aircraft from your DCS.)

## Install

Download from the [latest release](https://github.com/blitzkneisser/dcs-loadout-manager/releases/latest):

- **`LoadoutManager-Setup-<version>.exe`** (recommended): installs for the current user only, no admin rights needed,
  into `%LOCALAPPDATA%\Programs\DCSLoadoutManager`.
- **`LoadoutManager-<version>-portable.zip`**: unzip anywhere and start `LoadoutManager.exe`.

Requires Windows 10/11 (.NET Framework 4.x is part of Windows). The program is not code-signed, so Windows may show
"Windows protected your PC" on the first start: **More info** > **Run anyway**.

## Usage

1. Choose the aircraft in the list at the top left (type to search).
2. Choose a preset, or click **New** or **Duplicate**.
3. Click a station on the picture or in the boxes below. On the right are the weapons that DCS allows on this station.
4. Click a weapon to read what it does. **Mount** (or a double-click) puts it on the station, **Both sides** also on the
   opposite one, **Empty** (or Del) takes it off.
5. **Save** (Ctrl+S).

| Part | What it does |
| --- | --- |
| **Your presets / Presets of DCS** | Your own ones, and those that come with DCS. Changing one of DCS and saving it makes your own version with the same name, which DCS then uses instead. **Reset** brings the original back. |
| **Offered in the Mission Editor for** | The Mission Editor lists a preset only for these missions of a flight. The ground crew always shows all of them. |
| **Both sides** | Takes the left or right version of a weapon by itself. |
| **Red weapon** | DCS does not allow it on this station. |
| **Undo changes** | Back to the saved version. |

If there are unsaved changes, the program asks before you go to another preset or aircraft, or close it.

Keys: Ctrl+S save, Ctrl+N new, Ctrl+D duplicate, Del empty the station, left and right arrow next station, F5 read the files again.

### Unlocking weapons

Two switches turn the lock off, **at your own risk**. Only one is on at a time:

- **All weapons of this aircraft on every station**: everything that fits anywhere on the aircraft can go on each of its stations.
- **YOLO mode: every weapon in the game**: every weapon on every station of every aircraft.

Such weapons may look wrong, not work, or crash the mission. The Mission Editor accepts them. **The ground crew leaves them out**:
DCS checks every station again when rearming. Servers can refuse them.

### Good to know

- **DCS reads the presets when it starts.** If it is running, your changes appear after a restart. Do not save a loadout for the
  same aircraft inside DCS before that: DCS then writes its old list over the file.
- Before every change the file is copied to `backup\UnitPayloads` in the program folder (button **Backups**). To go back, close DCS
  and copy a file to `Saved Games\DCS\MissionEditor\UnitPayloads`, without the date in front of the name.
- Fuze and laser settings made in DCS stay as long as the weapon stays on its station. They cannot be changed here.
- Some aircraft need certain weapons in pairs (F-14) or rule out combinations (F-15E). The program knows these rules
  only after **Read data from DCS**.
- For the F-100D the presets of DCS cannot be shown, because DCS has them as a program. Your own ones work.

### Read data from DCS

The program brings a list of stations and weapons for DCS 2.9. DCS itself can write the exact list for your installation, with mods and with
the rules between stations. **Read data from DCS...** puts a small script into `Saved Games\DCS\Scripts\Hooks`. It runs once at
the next start of DCS, only reads, writes `Saved Games\DCS\LoadoutManager\dcs_export.tsv` and deletes itself. Press F5 afterwards.

## Privacy

The program collects no data. It uses the network only for its own updates: when **Check for updates on start** is on, or when you
click **Update**, it downloads `manifest.json` and the new version from the releases on GitHub.

## Build it yourself

`build.cmd` is all you need, it uses the C# compiler that is part of Windows. Structure, tests and release steps are described in
[docs/DEVELOPMENT.md](docs/DEVELOPMENT.md).

## Support

The app is free. **♥ Support** in the title bar shows two ways to support my work. The money pays for my AI subscriptions, which make
it possible for me to write new tools and missions: [Ko-fi](https://ko-fi.com/blitzkneisser) or
[Buy Me a Coffee](https://buymeacoffee.com/blitzkneisser). The app only opens the page in your browser when you click a button there.

## Credits and licence

- MIT License, see [LICENSE](LICENSE).
- The table of aircraft, stations and weapons in `data\` is generated with [pydcs](https://github.com/pydcs/dcs) (LGPL-3.0).
- The pictures of the aircraft are read from your own DCS installation while the program runs. They are not part of it.
- The weapon descriptions are short general hints, not a manual.
- DCS World is a trademark of Eagle Dynamics SA. This is an unofficial project, not affiliated with or endorsed by Eagle Dynamics.

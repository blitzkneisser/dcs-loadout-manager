# DCS Loadout Manager

Read `docs/DEVELOPMENT.md` before changing code: structure, file formats, rules of DCS and recipes for typical changes.
Update it in the same commit when one of these changes.

- C# 5 only (built by the csc.exe of .NET Framework 4.x).
- Run `tests\test.cmd`, and `tests\ui.cmd` after changes to the window. Tests work on copies, never on the real presets.
- Everything in English, no personal paths, no files of Eagle Dynamics (pictures, symbols, preset files, screenshots that show them).
- Every write to a preset file is preceded by a backup. Publishing and releases need the owner's OK.

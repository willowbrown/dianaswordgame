# Diana's Word Game

A challenging word-match game for Windows. Match each word to its definition before the clock runs out.
Streaks multiply your points, decoy definitions match nothing, and the words get harder every level.

**Download:** get `DianasWordGame-Setup.exe` from the [Releases page](https://github.com/willowbrown/dianaswordgame/releases/latest).
More at https://wilbrown.net/dianaswordgame/

## Building

Open `Diana'sWordGame.slnx` in Visual Studio 2026 (.NET 10, Windows Forms) and press F5.

`Installer/DianasWordGameSetup.iss` builds the installer with Inno Setup; the steps are in the comments at the top of that file.
Note: because the project folder name contains an apostrophe, `dotnet publish` has to write to a folder whose path does not.

# QuietSnow V2

[Русский](README.md)

Animated snowfall, window lights, snowmen and traffic for Windows. Download `QuietSnow-v2.exe` from [GitHub Releases](https://github.com/TechNickEvilCorp/Snowflake-on-Desktop/releases/latest).

- The **Displays** page lets you configure snow and lights per monitor and identify each display.
- The **Lights** page previews light placement, sag, colors, size and brightness.
- Open **Снег → Показать событие: машина в снегу** to demonstrate how the car slows down, spins its rear wheel and gets towed. The same menu has 30-minute and two-hour pauses.
- Open **Справка и обновления** for display diagnostics, release notes and updates.

To build on Windows, install Visual Studio 2022 or later with the .NET desktop build tools and run `.\QuietSnow.Source\Build.ps1`. The build produces `QuietSnow-v2.exe` in the repository root. Run `.\tests\Verify-Towing.ps1` and `.\tests\Verify-SnowDrive.ps1` to verify the road events.

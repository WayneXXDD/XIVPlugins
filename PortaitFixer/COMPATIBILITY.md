# PortraitFixer compatibility build

This fork builds only PortraitFixer. Original plugin author: Aida Enna. Original source: https://github.com/Aida-Enna/XIVPlugins

Version 1.0.1.8 rebuilds the upstream gearset hook correction for Dalamud API 15. The hook returns the game's original integer result and receives `RaptureGearsetModule*` and a gearset index.

The assembly and configuration identity remain `PortraitFixer`. The configuration source, settings interface, and `/pfixsave` and `/pfixconfig` commands are unchanged from the upstream source at the recorded base commit. The upstream repository omits its shared helper file; this build supplies only the four helpers PortraitFixer uses. Context menu labels are resolved from the game's localized Addon sheet and retain the menu's displayed callback indices.

GitHub Actions builds this project, checks the compiled hook signature and package contents, and publishes a stable package on the `plugin-repo` branch. The build uses a neutral commit author and noreply address and excludes debug files. Build reports explicitly distinguish automated verification from testing inside the game.

Only one copy of PortraitFixer should be enabled at a time. Retain its configuration when replacing the old installation. This build preserves the upstream saving sequence and its limitations; it does not claim to fix unrelated portrait-saving behavior.

# WorldBox Community Mod Bugfix & Compat Patch

Standalone **NeoModLoader (NML)** Harmony runtime patch mod for *WorldBox - God Simulator* (`0.51.2` / `build-719`), authored by **SeaKaByt**.

- **Steam Workshop:** https://steamcommunity.com/sharedfiles/filedetails/?id=3853880329

## Repository Structure

```text
worldbox-community-bugfix-patch/
├── Mod/                              # Pure NML mod package (deployed to WorldBox/Mods/ & uploaded to Steam Workshop)
│   ├── Code/
│   │   ├── Main.cs                   # BasicMod<Main> entry point & safe module installer
│   │   ├── PatchSettings.cs          # Live NML ModConfig switch bindings
│   │   └── Patches/
│   │       ├── DeadKingdomBuildingPatch.cs   # BUG-001: Diplomacy Overhaul × Walls & Sieges fix
│   │       └── FantasyRealmsRosterPatch.cs   # BUG-002: Fantasy Realms cached hero roster fix
│   ├── Locales/
│   │   ├── en.json                   # English NML settings UI
│   │   ├── cz.json                   # Simplified Chinese NML settings UI
│   │   └── ch.json                   # Traditional Chinese NML settings UI
│   ├── default_config.json           # Per-fix toggles in NML Mod Settings
│   ├── icon.png                      # 256x256 mod icon
│   ├── LICENSE                       # MIT License
│   ├── mod.json                      # NML manifest & OptionalDependencies load-order hints
│   └── README.md                     # Technical RCA & credits shipped with the mod
├── scripts/
│   └── verify-and-deploy.ps1         # Offline compile check using NML's own Roslyn DLLs + clean deploy to WorldBox
├── CommunityBugfixPatch.csproj       # IDE / GitHub Copilot IntelliSense project (outputs isolated to .build/)
└── WORKSHOP_DESCRIPTION.md           # Ready-to-paste Steam Workshop BBCode (English + 中文)
```

## Development & Verification Workflow

1. **Edit C# patches** under `Mod/Code/` (open repo root in VS Code / Visual Studio / Antigravity — `CommunityBugfixPatch.csproj` provides full IntelliSense against WorldBox's publicized `Assembly-CSharp`, `NeoModLoader.dll`, and `0Harmony.dll` while keeping build artifacts isolated in `.build/`).
2. **Verify & Deploy** with NML's exact Roslyn compiler:
   ```powershell
   .\scripts\verify-and-deploy.ps1
   ```
   This compiles `Mod/Code/**/*.cs` in-memory against WorldBox's exact managed assemblies and copies a clean, `.git`-free `Mod/` folder to `D:\SteamLibrary\steamapps\common\worldbox\Mods\CommunityBugfixPatch`.
3. **In-Game Test**: Launch WorldBox (Experimental Mode ON) and check `C:\Users\user\AppData\LocalLow\mkarpenko\WorldBox\Player.log` for `[Community Mod Bugfix & Compat Patch]`.

## Upstream Credits & Acknowledgements

- **Lapis0x0** — [外交大修 Diplomacy Overhaul](https://steamcommunity.com/sharedfiles/filedetails/?id=3817246294)
- **Rough_Sheriff42** — [Walls & Sieges](https://steamcommunity.com/sharedfiles/filedetails/?id=3827596767)
- **algapriahmed7** — [Fantasy Realms](https://steamcommunity.com/sharedfiles/filedetails/?id=3851246002)
- **Zhulu Team** — [逐鹿 ZhuluRebuild](https://steamcommunity.com/sharedfiles/filedetails/?id=3830289509)
- **Google Gemini (Antigravity)** — Root-cause log/IL forensics, Harmony runtime patch implementation, and bilingual technical documentation with **SeaKaByt**

# Steam Workshop Description (Copy-Paste BBCode)

Below is a ready-to-paste bilingual (English + 中文) Steam Workshop description using Steam BBCode.

---

```bbcode
[h1]Community Mod Bugfix & Compat Patch (NeoModLoader)[/h1]

A lightweight, standalone [b]Harmony runtime bugfix & cross-mod compatibility patch[/b] for popular WorldBox 0.51.x mods.
轻量级、独立的 [b]Harmony 运行时错误修复与跨模组兼容补丁[/b]（适用于 WorldBox 0.51.x 热门创意工坊模组）。

[list]
[*][b]No original files redistributed / 不重新打包原模组文件[/b]: Subscribe to the original mods as usual. You can use any single mod or all of them together — patches activate automatically only for the mods you have enabled!
按正常方式订阅原模组即可。你可以只装其中任意一个或全部同开，补丁会自动检测已启用的模组并按需生效！
[*][b]In-Game Toggles / 游戏内独立开关[/b]: Every fix can be toggled on/off anytime inside the NeoModLoader Mod Settings menu.
每一项修复均可在游戏内 NML 模组设置面板中随时单独开关。
[*][b]100% Balance-Neutral / 零平衡性篡改[/b]: Only fixes crashes, red error popups, and interrupted simulation ticks.
仅修复空指针崩溃、红字弹窗与被异常中断的模拟结算，不改动原作者的任何数值与玩法设定。
[/list]

[hr][/hr]

[h2]Credits & Supported Mods / 致谢与支持的原模组[/h2]
Huge thanks and full credit to the original mod authors for their incredible work! Upstream authors are warmly welcome to integrate any of these fixes directly into their mods:
衷心感谢以下原作者创作的优秀模组！所有修复代码完全开源，欢迎原作者随时将修复直接合入原模组：

[list]
[*][url=https://steamcommunity.com/sharedfiles/filedetails/?id=3817246294][b]外交大修 Diplomacy Overhaul[/b][/url] — by [b]Lapis0x0[/b]
[*][url=https://steamcommunity.com/sharedfiles/filedetails/?id=3827596767][b]Walls & Sieges[/b][/url] — by [b]Rough_Sheriff42[/b]
[*][url=https://steamcommunity.com/sharedfiles/filedetails/?id=3851246002][b]Fantasy Realms[/b][/url] — by [b]algapriahmed7[/b]
[/list]

[b]Open-Source Repository & AI Credit / 开源仓库与工具致谢[/b]:
[list]
[*]GitHub: [url=https://github.com/SeaKaByt/worldbox-community-bugfix-patch]https://github.com/SeaKaByt/worldbox-community-bugfix-patch[/url]
[*]Root-cause analysis, Harmony runtime patches, and bilingual documentation co-developed with [b]Google Gemini[/b] (Google Antigravity).
错误根因排查、Harmony 运行时补丁代码与双语技术文档由 [b]SeaKaByt[/b] 结合 [b]Google Gemini[/b] (Google Antigravity) 协作完成。
[/list]

[hr][/hr]

[h2]What Was Fixed? (Technical Details) / 修复详情与技术根因[/h2]

[h3]1. [BUG-001] Orphan Dead-Kingdom Building Crash (Diplomacy Overhaul × Walls & Sieges)[/h3]
[list]
[*][b]Symptom / 现象[/b]: When a kingdom collapses while leaving behind an orphan structure (`kingdom.data == null`), [i]Diplomacy Overhaul[/i] throws a `NullReferenceException` popup in `ChunkObjectContainer.addBuilding` and permanently disables its `sim_zones_buildings` performance optimization for the rest of the session.
当某个王国灭亡并残留引用了已销毁王国的建筑（`kingdom.data == null`）时，《外交大修》会在 `ChunkObjectContainer.addBuilding` 弹出红字空指针报错，并被迫在本次游戏中永久关闭 `sim_zones_buildings` 区块建筑性能优化。
[*][b]Root Cause / 根因[/b]: [i]Walls & Sieges[/i] uses a Harmony `Finalizer` (`ZonesGuardFinalizer`) on `SimObjectsZones.checkBuildings` to catch dead-kingdom crashes after the fact and hand orphan buildings to `ruins`. Because [i]Diplomacy Overhaul[/i]'s `SimZones_CheckBuildings.Prefix` runs [i]before[/i] the Finalizer, it hits the crash first inside its own `try/catch`, triggers `Debug.LogError`, and disables its chunk index optimization.
《Walls & Sieges》通过 `SimObjectsZones.checkBuildings` 的 Harmony `Finalizer` 事后捕获异常并将无主建筑移交废墟（`ruins`）；但《外交大修》的 `Prefix` 先于 `Finalizer` 执行，导致《外交大修》先撞上空指针并弹窗关闭优化。
[*][b]Fix / 修复方案[/b]: Adds a zero-allocation, two-pointer-check Harmony `Prefix` on `ChunkObjectContainer.addBuilding(Building)` that immediately reassigns any building with a disposed kingdom (`kingdom == null || kingdom.data == null`) to `ruins` before `kingdom.id` is read. Eliminates the error popup and keeps [i]Diplomacy Overhaul[/i]'s big-map performance optimization active!
在 `ChunkObjectContainer.addBuilding(Building)` 前置挂载零内存分配的轻量级指针检查，一旦发现建筑关联的王国已销毁，在读取 `kingdom.id` 前立即将其移交 `ruins`。彻底消除报错弹窗，并保住《外交大修》在大地图上的性能优化！
[/list]

[h3]2. [BUG-002] Dead-Adventurer Cached Roster Crash (Fantasy Realms)[/h3]
[list]
[*][b]Symptom / 现象[/b]: Silent `NullReferenceException` every guild tick (`MedievalFantasy.GuildServicesSystem.GuildOf <- Patrol <- Serve`) whenever a hero in a city with a Hunter Guild dies between roster rebuild passes, aborting all remaining guild services for that city (Merchant gold, Mage wards/lessons, Academy lessons, Adventurer bounties). Also affects `HeistSystem` assassin selection.
当拥有猎人公会的城市中有冒险者在两次名册刷新之间阵亡时，`GuildServicesSystem.Patrol` 调用 `GuildOf` 会触发空指针异常，导致该城市当次结算中排在后面的商人公会产金、法师护盾、学院授课和冒险者悬赏全部被中断；盗贼公会的 `HeistSystem` 同样存在该隐患。
[*][b]Fix / 修复方案[/b]: Attaches a Harmony `Postfix` on `AdventurerSystem.RosterOf(City)` to prune dead/disposed actors (`hero == null || hero.data == null || !hero.isAlive()`) in-place, plus defense-in-depth null guards on `GuildServicesSystem.GuildOf(Actor)` and `AdventurerSystem.Level(Actor)`.
对 `AdventurerSystem.RosterOf(City)` 挂载 Harmony `Postfix` 原地清理已阵亡/已销毁的角色引用，同时对 `GuildOf` 与 `Level` 增加空指针兜底保护，一次修复全部关联系统。
[/list]
[h3]3. [BUG-003] Null-Kingdom Building Crash in WildKingdomsManager (v0.1.1 — Diplomacy Overhaul `wild_buildings_lazy`)[/h3]
[list]
[*][b]Symptom / 现象[/b]: Red error popup (`[外交大修] 性能优化 wild_buildings_lazy 出错`) with `NullReferenceException at WildKingdomsManager.updateDirtyBuildings() [0x00027]`, disabling *Diplomacy Overhaul*'s lazy wild-building optimization.
触发 `[外交大修] 性能优化 wild_buildings_lazy 出错` 红字弹窗（`WildKingdomsManager.updateDirtyBuildings` 空指针），被迫关闭野生建筑懒加载优化。
[*][b]Root Cause & Fix / 根因与修复[/b]: Vanilla `WildKingdomsManager.updateDirtyBuildings()` reads `b.kingdom.wild` without checking `b.kingdom != null`. Our `v0.1.1` Harmony `Prefix` safely rescues any live building with `kingdom == null || kingdom.data == null` to `ruins` before reading `kingdom.wild`, keeping `wild_buildings_lazy` active with zero crashes.
原版 `WildKingdomsManager.updateDirtyBuildings()` 遍历建筑时直接读 `b.kingdom.wild` 而未判空。`v0.1.1` 新增 Harmony `Prefix`，在读取 `kingdom.wild` 前先将无王国/亡国残留建筑安全移交 `ruins`，保住《外交大修》的 `wild_buildings_lazy` 优化不再报错。
[/list]

[h3]4. [BUG-004 & BUG-005] Diplomacy Overhaul Dead-Clan Branch & Bloc Nameplate Crashes (v0.1.2)[/h3]
[list]
[*][b]BUG-004 (`议会 · 支系认定`)[/b]: In `Branches.Run()`, `Seed(created)` ran before `Expire()`, causing `Branches.Dirty` to read `pBranch.clan.id` on an extinct clan (`clan.data == null`). Fixed with a Harmony `Prefix` that safely skips `Branches.Dirty` for dead/disposed clans.
修复《外交大修》`Branches.Run()` 中 `Seed` 早于 `Expire` 执行导致对已灭亡氏族调用 `Branches.Dirty` 触发空指针的问题。
[*][b]BUG-005 (`界面显示 · 集团视图名牌`)[/b]: `BlocMapView.PlateName` read `pEntry.kingdom.data.name` without null-checking when a kingdom collapsed between map refreshes. Fixed with a Harmony `Prefix` that falls back cleanly to the bloc name.
修复开启集团视图时因王国刚灭亡导致 `BlocMapView.PlateName` 读取空 `kingdom.data.name` 崩溃的问题。
[/list]
```

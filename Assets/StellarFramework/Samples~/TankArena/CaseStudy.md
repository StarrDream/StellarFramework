# Tank Arena 完整案例解析 / Tank Arena Case Study

## 中文

Tank Arena 是框架内置的可玩短局生存战示例，用来直观展示 MSV 架构与常用 Kit 如何在真实游戏循环里配合工作。

### 1. 运行示例

1. 打开场景 `Assets/StellarFramework/Samples/TankArena/Scene/FrameworkDemo.unity`。
2. 等待编译完成后点击 **Play**。
3. 操作方式：
   - 桌面端：`WASD` 移动，鼠标拖动右侧区域瞄准，`Space` 开火。
   - 移动端：左侧摇杆移动，右侧摇杆瞄准（自动模式下自动锁定最近敌人，切为手动模式后按住右侧摇杆开火）。
4. 点击暂停面板中的 **SYSTEMS**，可以实时看到当前战斗阶段、配置来源、最近事件、对象池复用计数、语言状态和热更包版本。

> 编辑器内预览运行的是本地编译程序集，不下载远端 DLL，也不替代正式的 `YooAsset + HybridCLR` 真机发布验证。

### 2. 运行流程拆解

1. `HotUpdateMain.Main()` 调用 `TankArenaGame.Launch()`，从 `Resources` 实例化 `GameHost.prefab`。
2. 根节点初始化 `SettingsKit`、`SaveKit` 和 `TankArenaArchitecture`，再通过 `ConfigKit` 读取默认参数（优先读取本机覆盖配置）。
3. `BuildWorld()` 实例化 `Arena.prefab`，`BuildInterface()` 实例化 `HUD.prefab` 并挂接按钮、摇杆与 `UIAdaptationKit`。
4. `TankArenaModel` 持有分数、波次、装甲、击毁数和状态；`TankArenaService` 处理伤害、维修、波次推进和状态切换。
5. 战斗事件经 `EventKit` 广播，HUD 订阅 `BindableKit` 属性自动刷新，炮弹与特效数据对象由 `PoolKit` 复用，战局结束后由 `SaveKit` 落盘战绩。

### 3. 案例中各 Kit 的落地位置

| Kit | 案例中的职责 | 参考源码 |
| --- | --- | --- |
| Architecture / BindableKit | `TankArenaModel` 保存状态，HUD 订阅只读属性刷新 | `Runtime/TankArenaArchitecture.cs`、`Runtime/TankArenaGame.cs` |
| FSMKit | 管理 `Active` / `Paused` / `Game Over` 战斗状态切换 | `Runtime/TankArenaArchitecture.cs` |
| ActionKit | 驱动按钮反馈与短时 UI 动画序列 | `Runtime/TankArenaGame.cs` |
| EventKit | 广播击毁、波次、受伤、维修事件并在 Systems 面板展示 | `Runtime/TankArenaArchitecture.cs`、`Runtime/TankArenaGame.cs` |
| ConfigKit | 读取刷怪频率、移动速度、弹速与波次配置 | `Runtime/TankArenaGame.cs`、`StreamingAssets/TankArena/demo-config.json` |
| SaveKit | 持久化最高分、累计击毁数与出击次数（槽位 `tank-arena-profile`） | `Runtime/TankArenaGame.cs` |
| SettingsKit | 持久化屏幕震动开关偏好 | `Runtime/TankArenaGame.cs` |
| LocalizationKit | 实时切换中英文与具名格式化战绩文案 | `Runtime/TankArenaLocalizationService.cs` |
| UIAdaptationKit | 根据安全区、分辨率与横竖屏断点适配 HUD | `Resources/TankArena/Generated/Profiles/UIAdaptationProfile.asset` |
| PoolKit | 复用炮弹和命中特效对应的数据对象 | `Runtime/TankArenaGame.cs` |
| LogKit | 记录配置加载、存档与战局诊断日志 | `Runtime/TankArenaGame.cs` |

### 4. 自定义修改资产的注意事项

- 场景与 UI 均由 Prefab 驱动（`GameHost.prefab`、`Arena.prefab`、`HUD.prefab`、`EnemyLight.prefab`、`EnemyHeavy.prefab` 等），运行时代码不手工 `CreatePrimitive` 或动态拼装 UI 树。
- `TankArenaGame.BuildInterface()` 按节点名查找 `HUD.prefab` 内的控件；如果重命名或删改按钮、摇杆或文本节点，需要同步更新绑定代码。
- 配置覆盖路径：`Application.persistentDataPath/TankArena/demo-config.json`（默认配置位于 `Assets/StreamingAssets/TankArena/demo-config.json`）。

---

## English

Tank Arena is a playable short-session survival sample demonstrating how StellarFramework's MSV architecture and core Kits work together in a real game loop.

### 1. Running the Sample

1. Open `Assets/StellarFramework/Samples/TankArena/Scene/FrameworkDemo.unity`.
2. Press **Play** once compilation finishes.
3. Controls:
   - Desktop: `WASD` to move, drag the right area with the mouse to aim, `Space` to fire.
   - Mobile: Left joystick moves, right joystick aims (Auto mode targets the nearest enemy; Manual mode fires while holding the right joystick).
4. Open **SYSTEMS** from the pause panel to inspect live battle state, active config source, recent events, pool reuse counters, language, and package version.

> Editor playback runs the locally compiled assembly; it does not download remote DLLs and does not replace real device `YooAsset + HybridCLR` release testing.

### 2. Runtime Flow

1. `HotUpdateMain.Main()` invokes `TankArenaGame.Launch()`, instantiating `GameHost.prefab` from `Resources`.
2. The host initializes `SettingsKit`, `SaveKit`, and `TankArenaArchitecture`, then loads balance parameters through `ConfigKit`.
3. `BuildWorld()` spawns `Arena.prefab` and `BuildInterface()` spawns `HUD.prefab`, wiring controls and `UIAdaptationKit`.
4. `TankArenaModel` holds score, wave, armor, kills, and battle phase; `TankArenaService` executes combat, repair, scoring, and state transitions.
5. `EventKit` broadcasts combat events, `BindableKit` updates HUD widgets, `PoolKit` recycles projectile/effect records, and `SaveKit` persists match stats on game over.

### 3. Kit Mapping

| Kit | Role in Tank Arena | Source Reference |
| --- | --- | --- |
| Architecture / BindableKit | `TankArenaModel` state + read-only HUD bindings | `Runtime/TankArenaArchitecture.cs`, `Runtime/TankArenaGame.cs` |
| FSMKit | Transitions between `Active`, `Paused`, and `Game Over` | `Runtime/TankArenaArchitecture.cs` |
| ActionKit | Short UI feedback and animation sequences | `Runtime/TankArenaGame.cs` |
| EventKit | Broadcasts kill, wave, damage, and repair events | `Runtime/TankArenaArchitecture.cs`, `Runtime/TankArenaGame.cs` |
| ConfigKit | Loads spawn rates, speeds, projectile speed, and waves | `Runtime/TankArenaGame.cs`, `StreamingAssets/TankArena/demo-config.json` |
| SaveKit | Saves high score, total kills, and runs (`tank-arena-profile`) | `Runtime/TankArenaGame.cs` |
| SettingsKit | Persists screen shake toggle | `Runtime/TankArenaGame.cs` |
| LocalizationKit | Switches ZH/EN text with named format arguments | `Runtime/TankArenaLocalizationService.cs` |
| UIAdaptationKit | Adjusts HUD for safe areas, resolutions, and breakpoints | `Resources/TankArena/Generated/Profiles/UIAdaptationProfile.asset` |
| PoolKit | Reuses projectile and hit-effect data records | `Runtime/TankArenaGame.cs` |
| LogKit | Logs config, save, battle, and adaptation events | `Runtime/TankArenaGame.cs` |

### 4. Editing Sample Assets

- All visuals live in Prefabs (`GameHost.prefab`, `Arena.prefab`, `HUD.prefab`, `EnemyLight.prefab`, `EnemyHeavy.prefab`, etc.)—runtime code does not procedurally construct primitives or UI hierarchies.
- `TankArenaGame.BuildInterface()` binds HUD nodes by hierarchy name; keep binding lookups updated if you rename or remove HUD elements.
- Default config: `Assets/StreamingAssets/TankArena/demo-config.json`; local override: `Application.persistentDataPath/TankArena/demo-config.json`.

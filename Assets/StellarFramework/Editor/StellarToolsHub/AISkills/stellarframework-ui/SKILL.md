---
name: stellarframework-ui
description: Use when building or reviewing UI panels, sub-views, modal dialogs, multi-instance popups, screen safe-area/breakpoint adaptation, or UGUI/TMP localization in a Unity project using StellarFramework 2.0.
---

# StellarFramework 2.0 UI, Adaptation & Localization

Follow this skill for `UIKit`, `UIAdaptationKit`, and `LocalizationKit` work.

## 1. UIKit 2.0 Golden Path (`StellarUIPanel`)

`UIKit` (`StellarFramework.UI`) is the single UI entry point. Keep prefab ownership and open/close symmetry intact.

- **Prefer `StellarUIPanel` over raw `UIPanelBase`** when a panel connects to MSV:
  - `StellarUIPanel` implements `IView`, exposes `public override IReadOnlyArchitecture Architecture`, automatically calls `OnBind()` on open and `OnUnbind()` on close/destroy.
  - Use `RegisterCleanup(Action)` or `RegisterCleanup(IDisposable)` inside `OnBind()` to auto-dispose `ResScope` instances or `IUnRegister.UnRegister` callbacks without leaking subscriptions.
- **Root node fallback**: `UIPanelBase.Root` uses the `"root"` child if present and smoothly falls back to `gameObject` otherwise.
- **Standard single-instance panels**:
  - `UIKit.Open<T>(data)` / `await UIKit.OpenAsync<T>(data)`
  - `UIKit.Close<T>()` / `await UIKit.CloseAsync<T>()`
- **Navigation stack** (built directly into `UIKit`):
  - `UIKit.Push<T>()` / `await UIKit.PushAsync<T>()`
  - `UIKit.Pop()`, `UIKit.PopTo<T>()`, `UIKit.ClearStack()`
- **Multi-instance panels** (toasts, item tooltips, damage/confirm popups):
  - Mark panel `IsMultiInstance => true` (or configure on prefab) and manage instances via `UIKit.OpenInstance<T>()`, `await UIKit.OpenInstanceAsync<T>()`, `UIKit.CloseInstance(panel)`, `await UIKit.CloseInstanceAsync(panel)`, `UIKit.GetInstances<T>()`, and `UIKit.CloseAllInstances<T>()`.
- **Hosted SubViews / Tabs (`UISubViewBase`)**:
  - Register child views inside a host `UIPanelBase` with `RegisterSubView`, `ShowSubView`, `HideSubView`, `HideAllSubViews`, and `DisposeSubViews` so tab lifecycles automatically follow the parent panel.
- **Modal backdrop, SortingOrder & transition shield**:
  - Use `UIPanelBase` modal backdrop configuration, per-layer `SortingOrder` stride (1000 per layer, 100 step per panel), `PlayOpenAnimationAsync` / `PlayCloseAnimationAsync`, and `UIKit.IsInputBlocked` instead of hand-coding global raycast blockers or hard-coded canvas sorting numbers.

## 2. UIAdaptationKit (SafeArea, Rounded Corners, Cutout & Breakpoints)

- Use `UIAdaptationKit`'s profile (`uiadaptation.core` / `uiadaptation.tools`), SafeArea strategy, **Rounded Corner edge insets** (`UIRoundedCornerInsets`, `UIAdaptationProfile.ConfigureRoundedCorners`, `UIRoundedCornerPadding` — reads Android 12+ `WindowInsets.getRoundedCorner` natively and supports tall-screen fallback ratios on iOS/legacy Android without affecting 16:9 flat monitors), Cutout avoidance, and screen breakpoints/layout variants.
- Do not replace `UIAdaptationKit` with hardcoded device-model checks or arbitrary per-screen pixel offsets.
- Remember the canonical profile IDs are `uiadaptation.core` and `uiadaptation.tools`.

## 3. LocalizationKit (UGUI Text, TMP & Localized Images)

- Use the installed `LocalizationKit` service and locale tables; do not hardcode fallback strings or invent translation keys without checking the project's localization assets.
- For localized UI **images/sprites**: use `LocalizedImageView` + `LocalizationSpriteCatalogAsset` for bundled assets, or `ResKitLocalizedImageView` (`localizationkit.reskit`) for hot-updatable YooAsset/Addressables/Resources sprites (atomic swap + automatic old `ResScope` release).
- For TextMeshPro projects, check whether `localizationkit.tmp` is installed before adding TMP components or bindings.
- Always verify an actual runtime language switch updates static labels, localized images, and formatted/dynamic texts.

## 4. UGUI Layout Iron Rules & Bundled Automation Scripts

### UGUI Layout Iron Rules (Never Violate)
1. **Prefab-First + `UIKitCodeGen` / `UIAutoBind`**: Never bypass `UIKit` by spawning raw `new GameObject("Canvas")` or hand-assembling complex HUDs with magic pixel offsets in C#. Use `UIKitCodeGen.CreateUIWorkspace` / `UIKitEditor.CreateUIRootPrefab` + `UIAutoBind` (`Panel.Designer.cs` + `Panel.cs`).
2. **Non-Overlapping Anchored Regions**: Divide screens into mutually exclusive anchored zones (Top / Bottom / Left / Right / Center) inside `SafeAreaRoot` (`PanelLayoutRegion.SafeArea`) for interactive HUDs. Never sum fixed `preferredWidth` values wider than `1280px` on a single horizontal bar without `flexibleWidth`.
3. **Verify Layout Before Shipping**: Always run `uikit_helper.py audit-layout` to verify 0 sibling bounding-box overlaps and 0 viewport overflows at both `1920x1080` and `1280x720`.

### Bundled Scripts (Python 3 Stdlib Only)
- **Inspect UIRoot, Settings, Panels & Designer bindings**:
  `python .agents/skills/stellarframework-ui/scripts/uikit_helper.py inspect --project-root .`
- **Audit UGUI `.prefab` YAML for overlapping siblings, overflows, missing CanvasGroup & raw Canvas bypasses**:
  `python .agents/skills/stellarframework-ui/scripts/uikit_helper.py audit-layout --project-root .`
- **Scaffold a `UIKitCodeGen`-compatible `StellarUIPanel` + `.Designer.cs`**:
  `python .agents/skills/stellarframework-ui/scripts/uikit_helper.py scaffold-panel --name Shop --namespace MyGame.UI --app GameApp --out Assets/_Project/Scripts/UI --layer Popup --region SafeArea`
- **Print Dev UIKit workflow cheat sheet**:
  `python .agents/skills/stellarframework-ui/scripts/uikit_helper.py guide`
- **Inspect & audit UIAdaptationKit + LocalizationKit**:
  `python .agents/skills/stellarframework-ui/scripts/ui_adaptation_localization_helper.py inspect --project-root .`
  `python .agents/skills/stellarframework-ui/scripts/ui_adaptation_localization_helper.py audit --project-root .`

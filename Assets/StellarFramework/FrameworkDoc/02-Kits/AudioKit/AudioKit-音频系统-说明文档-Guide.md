# AudioKit Guide / 音频系统说明文档

## 中文

### 定位与依赖

`AudioKit` 是 StellarFramework v2.1.1 的音频播放门面（命名空间 `StellarFramework.Audio`，程序集 `StellarFramework.AudioKit`），负责 BGM 交叉淡入淡出、2D/3D/循环 SFX、`AudioHandle` 单实例控制、同名音效冷却与并发限流、以及全局暂停与音量管理。

- 运行时依赖：`StellarFramework.PoolKit`、`StellarFramework.SingletonKit`、`com.cysharp.unitask`（`>= 2.0.0`）。
- 资源加载通过 `IAudioLoader` 隔离：默认内置 `ResourcesAudioLoader`；接入 `ResKit` 时安装可选适配程序集 `StellarFramework.AudioKit.ResKit`。

### 初始化方式

在首次播放音频前调用 `AudioKit.Init(...)`。支持无 `AudioMixer` 模式和标准 `AudioMixer` 模式：

```csharp
using StellarFramework.Audio;
using StellarFramework.Res;
using UnityEngine;
using UnityEngine.Audio;

public class AudioBootstrap : MonoBehaviour
{
    [SerializeField] private AudioMixer _mixer;

    private void Awake()
    {
        // 1) 无 Mixer 快速初始化（默认使用 ResourcesAudioLoader，直接控制 AudioSource.volume）
        AudioKit.Init();

        // 2) 使用 AudioMixer + ResourcesAudioLoader
        // AudioKit.Init(_mixer);

        // 3) 使用 AudioMixer + ResKit 适配器（需安装 StellarFramework.AudioKit.ResKit）
        // AudioKitResKit.Init<ResourcesResLoader>(_mixer);

        // 4) 无 Mixer + ResKit 适配器
        // AudioKit.Init(null, new DefaultResKitAudioLoader<ResourcesResLoader>());
    }
}
```

#### AudioMixer 约定

传入非空 `AudioMixer` 时，必须满足 `AudioDefines` 约定，否则初始化会报错中止：

- 必需 Group：`BGM`、`SFX`。
- 可选通道 Group（匹配 `AudioChannel`）：`SFX`、`UI`、`Voice`、`Ambient`；若未配置对应 Group，自动回退到 `SFX`。
- 暴露的音量参数名：`BGMVolume`、`SFXVolume`（内部将 `0~1` 线性音量换算为 `-80dB ~ 0dB`）。

### BGM 与 SFX 播放

```csharp
using StellarFramework.Audio;
using UnityEngine;

public class AudioUsageExample : MonoBehaviour
{
    private AudioHandle _loopHandle;

    public void PlayBgmAndSfx(Transform emitter)
    {
        // BGM：双轨 A/B 交叉淡入淡出（使用 Time.unscaledDeltaTime）；重复请求相同路径会被忽略
        AudioKit.PlayMusic("Audio/BGM_Town", fadeDuration: 0.8f);

        // 2D 音效
        AudioKit.PlaySound("Audio/UI_Click", SoundPriority.High);

        // 3D 固定坐标 / 跟随 Transform 音效
        AudioKit.PlaySound3D("Audio/Explosion", emitter.position, SoundPriority.Normal);
        AudioKit.PlaySound3D("Audio/Engine", emitter, new AudioPlayOptions
        {
            Volume = 0.85f,
            Pitch = 1.0f,
            PitchJitter = 0.05f,
            Loop = true,
            Priority = SoundPriority.Normal,
            Channel = AudioChannel.Ambient,
            MinDistance = 2f,
            MaxDistance = 25f,
            RolloffMode = AudioRolloffMode.Linear,
            CooldownSeconds = 0.1f,
            MaxConcurrentSameClip = 3
        });

        // 从 AudioPlayOptions.Default 派生的循环音效，保存句柄以便后续控制
        var options = AudioPlayOptions.Default;
        options.Loop = true;
        options.Channel = AudioChannel.Sfx;
        _loopHandle = AudioKit.PlaySound("Audio/ChargeLoop", options);
    }

    public void ControlHandle()
    {
        if (_loopHandle.IsActive)
        {
            _loopHandle.SetPitch(1.25f);
            _loopHandle.SetVolume(0.6f);
            _loopHandle.Pause();
            _loopHandle.Resume();
            _loopHandle.Stop(fadeOutSeconds: 0.3f);
        }
    }
}
```

### 音量、静音、暂停与持久化

```csharp
// 音量（0~1）与开关
AudioKit.MusicVolume = 0.7f;
AudioKit.SoundVolume = 0.9f;
AudioKit.MusicOn = true;
AudioKit.SoundOn = false; // 关闭 SoundOn 会立即停止全部活跃 SFX

// 全局暂停/恢复（如切后台或暂停菜单）与停止
AudioKit.PauseAll();
AudioKit.ResumeAll();
AudioKit.StopAllSounds();
AudioKit.StopMusic();

// 同名音效全局限流（默认均为 0 表示不限制）
AudioKit.DefaultSameClipCooldownSeconds = 0.05f;
AudioKit.DefaultMaxConcurrentSameClip = 4;

// 由 SettingsKit 统一管理持久化时，在 Init 之前关闭 PlayerPrefs 自动读写
AudioKit.PersistSettingsToPlayerPrefs = false;
```

### 自定义 IAudioLoader

```csharp
using System.Threading;
using Cysharp.Threading.Tasks;
using StellarFramework.Audio;
using UnityEngine;

public sealed class CustomAudioLoader : IAudioLoader
{
    public UniTask<AudioClip> LoadAudioAsync(string path, CancellationToken cancellationToken)
    {
        return UniTask.FromResult(Resources.Load<AudioClip>(path));
    }

    public void Release() { }
}
```

### 生命周期与注意事项

- `AudioManager` 是 `[Singleton(lifeCycle: SingletonLifeCycle.Global)]` 的 `MonoSingleton<AudioManager>`，并带有 `[RequireComponent(typeof(AudioListener))]`，注意避免与场景主相机上的 `AudioListener` 冲突产生 Unity 重复监听器警告。
- 退出或销毁前如需避免触发懒创建，先判断 `AudioManager.HasInstance`。
- 并发声道上限为 `AudioDefines.MAX_SOUND_VOICES`（64）；满载时会尝试按 `SoundPriority` 驱逐低优先级音效，无法驱逐时返回 `AudioHandle.Invalid`。
- 构造 `AudioPlayOptions` 请优先从 `AudioPlayOptions.Default` 开始赋值，避免 `Volume`/`Pitch` 为 `0` 或 3D 距离未配置。
- `Loop = true` 的音效不会自动回收，必须在逻辑结束或切场景时调用 `handle.Stop(...)` 或 `AudioKit.StopAllSounds()`。
- 使用不同 `AudioMixer` 或 `IAudioLoader` 重新调用 `AudioKit.Init` 时，会先清理旧播放状态并调用旧 loader 的 `Release()`。

---

## English

### Overview & Dependencies

`AudioKit` is the audio facade in StellarFramework v2.1.1 (namespace `StellarFramework.Audio`, assembly `StellarFramework.AudioKit`). It provides dual-track BGM crossfading, 2D/3D/looping SFX playback, per-instance `AudioHandle` control, per-clip cooldown and concurrency throttling, and global pause/volume management.

- Runtime dependencies: `StellarFramework.PoolKit`, `StellarFramework.SingletonKit`, and `com.cysharp.unitask` (`>= 2.0.0`).
- Asset loading is abstracted behind `IAudioLoader`: `ResourcesAudioLoader` is built in; install the optional `StellarFramework.AudioKit.ResKit` assembly for ResKit integration.

### Initialization

Call `AudioKit.Init(...)` before playing any audio. Both mixerless mode and `AudioMixer` mode are supported:

```csharp
using StellarFramework.Audio;
using StellarFramework.Res;
using UnityEngine;
using UnityEngine.Audio;

public class AudioBootstrap : MonoBehaviour
{
    [SerializeField] private AudioMixer _mixer;

    private void Awake()
    {
        // 1) Quick mixerless init (uses ResourcesAudioLoader and drives AudioSource.volume directly)
        AudioKit.Init();

        // 2) AudioMixer + ResourcesAudioLoader
        // AudioKit.Init(_mixer);

        // 3) AudioMixer + ResKit adapter (requires StellarFramework.AudioKit.ResKit)
        // AudioKitResKit.Init<ResourcesResLoader>(_mixer);

        // 4) Mixerless + ResKit adapter
        // AudioKit.Init(null, new DefaultResKitAudioLoader<ResourcesResLoader>());
    }
}
```

#### AudioMixer Contract

When passing a non-null `AudioMixer`, it must match `AudioDefines` or initialization will fail with an error:

- Required groups: `BGM` and `SFX`.
- Optional channel groups (matching `AudioChannel`): `SFX`, `UI`, `Voice`, `Ambient` (missing groups fall back to `SFX`).
- Exposed volume parameters: `BGMVolume` and `SFXVolume` (linear `0..1` values are converted to `-80dB..0dB`).

### Playing BGM & SFX

```csharp
using StellarFramework.Audio;
using UnityEngine;

public class AudioUsageExample : MonoBehaviour
{
    private AudioHandle _loopHandle;

    public void PlayBgmAndSfx(Transform emitter)
    {
        // BGM: dual-track A/B crossfade (unscaled time); re-requesting the current path is a no-op
        AudioKit.PlayMusic("Audio/BGM_Town", fadeDuration: 0.8f);

        // 2D SFX
        AudioKit.PlaySound("Audio/UI_Click", SoundPriority.High);

        // 3D SFX at fixed position or following a Transform
        AudioKit.PlaySound3D("Audio/Explosion", emitter.position, SoundPriority.Normal);
        AudioKit.PlaySound3D("Audio/Engine", emitter, new AudioPlayOptions
        {
            Volume = 0.85f,
            Pitch = 1.0f,
            PitchJitter = 0.05f,
            Loop = true,
            Priority = SoundPriority.Normal,
            Channel = AudioChannel.Ambient,
            MinDistance = 2f,
            MaxDistance = 25f,
            RolloffMode = AudioRolloffMode.Linear,
            CooldownSeconds = 0.1f,
            MaxConcurrentSameClip = 3
        });

        // Start from AudioPlayOptions.Default and keep the handle for looping SFX
        var options = AudioPlayOptions.Default;
        options.Loop = true;
        options.Channel = AudioChannel.Sfx;
        _loopHandle = AudioKit.PlaySound("Audio/ChargeLoop", options);
    }

    public void ControlHandle()
    {
        if (_loopHandle.IsActive)
        {
            _loopHandle.SetPitch(1.25f);
            _loopHandle.SetVolume(0.6f);
            _loopHandle.Pause();
            _loopHandle.Resume();
            _loopHandle.Stop(fadeOutSeconds: 0.3f);
        }
    }
}
```

### Volume, Mute, Pause & Persistence

```csharp
// Volumes (0..1) and mute switches
AudioKit.MusicVolume = 0.7f;
AudioKit.SoundVolume = 0.9f;
AudioKit.MusicOn = true;
AudioKit.SoundOn = false; // Disabling SoundOn immediately stops all active SFX

// Global pause/resume (e.g., pause menu or app background) and stop
AudioKit.PauseAll();
AudioKit.ResumeAll();
AudioKit.StopAllSounds();
AudioKit.StopMusic();

// Global per-clip throttling (0 = unlimited)
AudioKit.DefaultSameClipCooldownSeconds = 0.05f;
AudioKit.DefaultMaxConcurrentSameClip = 4;

// Disable built-in PlayerPrefs persistence before Init when SettingsKit manages settings
AudioKit.PersistSettingsToPlayerPrefs = false;
```

### Custom IAudioLoader

```csharp
using System.Threading;
using Cysharp.Threading.Tasks;
using StellarFramework.Audio;
using UnityEngine;

public sealed class CustomAudioLoader : IAudioLoader
{
    public UniTask<AudioClip> LoadAudioAsync(string path, CancellationToken cancellationToken)
    {
        return UniTask.FromResult(Resources.Load<AudioClip>(path));
    }

    public void Release() { }
}
```

### Lifecycle & Pitfalls

- `AudioManager` is a `[Singleton(lifeCycle: SingletonLifeCycle.Global)]` `MonoSingleton<AudioManager>` with `[RequireComponent(typeof(AudioListener))]`. Avoid keeping a second active `AudioListener` on your scene camera.
- Check `AudioManager.HasInstance` during teardown if you want to avoid lazily instantiating `AudioManager`.
- Active SFX voices are capped at `AudioDefines.MAX_SOUND_VOICES` (64). When full, lower-priority voices are evicted based on `SoundPriority`; if eviction fails, `AudioHandle.Invalid` is returned.
- Always initialize `AudioPlayOptions` from `AudioPlayOptions.Default` to prevent accidental zero volume/pitch or unconfigured 3D rolloff ranges.
- Looping SFX (`Loop = true`) never auto-recycle; stop them explicitly with `handle.Stop(...)` or `AudioKit.StopAllSounds()`.
- Re-calling `AudioKit.Init` with a different mixer or loader tears down active playback and calls `Release()` on the previous `IAudioLoader`.

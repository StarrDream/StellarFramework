using UnityEngine;
using UnityEngine.Audio;

namespace StellarFramework.Audio
{
    /// <summary>
    /// AudioKit 静态门面。
    /// 负责向业务层提供 BGM、2D/3D/循环 SFX、Handle 控制、冷却与并发保护及全局暂停/音量开关入口，资源加载由 IAudioLoader 隔离。
    /// </summary>
    public static class AudioKit
    {
        /// <summary>
        /// 是否自动将音量与开关写入 PlayerPrefs（默认 true）。
        /// 当项目使用 SettingsKit 统一托管持久化时可设为 false。
        /// </summary>
        public static bool PersistSettingsToPlayerPrefs
        {
            get => AudioManager.PersistToPlayerPrefs;
            set => AudioManager.PersistToPlayerPrefs = value;
        }

        /// <summary>全局默认同名音效触发冷却时间（秒，默认 0 表示不限制）。</summary>
        public static float DefaultSameClipCooldownSeconds
        {
            get => AudioManager.DefaultSameClipCooldownSeconds;
            set => AudioManager.DefaultSameClipCooldownSeconds = Mathf.Max(0f, value);
        }

        /// <summary>全局默认同名音效最大并发数（默认 0 表示不限制）。</summary>
        public static int DefaultMaxConcurrentSameClip
        {
            get => AudioManager.DefaultMaxConcurrentSameClip;
            set => AudioManager.DefaultMaxConcurrentSameClip = Mathf.Max(0, value);
        }

        /// <summary>
        /// 无 AudioMixer 快速初始化（适合原型或未配置混音器的项目，直接通过 AudioSource.volume 控制音量）。
        /// </summary>
        public static void Init(IAudioLoader customLoader = null)
        {
            AudioManager.Instance.Init(null, customLoader ?? new ResourcesAudioLoader());
        }

        /// <summary>
        /// 初始化音频系统，使用 Unity Resources 默认加载策略。
        /// 应在首次播放音频前调用。
        /// </summary>
        /// <param name="mixer">配置好的混音器</param>
        public static void Init(AudioMixer mixer)
        {
            if (mixer == null)
            {
                Debug.LogError("[AudioKit] 初始化失败: 传入的 AudioMixer 为空");
                return;
            }

            AudioManager.Instance.Init(mixer, new ResourcesAudioLoader());
        }

        /// <summary>
        /// 初始化音频系统并注入自定义资源加载策略。
        /// </summary>
        /// <param name="mixer">配置好的混音器；可为 null 以启用无 Mixer 模式。</param>
        /// <param name="customLoader">自定义音频资源加载器，例如 ResKit/Addressables/YooAsset Adapter。</param>
        public static void Init(AudioMixer mixer, IAudioLoader customLoader)
        {
            if (customLoader == null)
            {
                Debug.LogError("[AudioKit] 初始化失败: 传入的 customLoader 为空");
                return;
            }

            AudioManager.Instance.Init(mixer, customLoader);
        }

        /// <summary>
        /// 播放 BGM。若已有音乐正在播放，由 AudioManager 按 fadeDuration 处理切换。
        /// </summary>
        public static void PlayMusic(string path, float fadeDuration = 0.5f)
        {
            AudioManager.Instance.PlayMusic(path, fadeDuration);
        }

        /// <summary>停止当前 BGM。</summary>
        public static void StopMusic()
        {
            AudioManager.Instance.StopMusic();
        }

        /// <summary>播放不带空间衰减的 2D 音效，返回可控 <see cref="AudioHandle"/>。</summary>
        public static AudioHandle PlaySound(string path, SoundPriority priority = SoundPriority.Normal)
        {
            AudioPlayOptions options = AudioPlayOptions.Default;
            options.Priority = priority;
            return AudioManager.Instance.PlaySoundInternal(path, Vector3.zero, null, false, options);
        }

        /// <summary>使用完整 <see cref="AudioPlayOptions"/> 播放 2D 音效（支持循环、音高随机、通道与冷却）。</summary>
        public static AudioHandle PlaySound(string path, AudioPlayOptions options)
        {
            return AudioManager.Instance.PlaySoundInternal(path, Vector3.zero, null, false, options);
        }

        /// <summary>在固定世界坐标播放 3D 音效。</summary>
        public static AudioHandle PlaySound3D(string path, Vector3 position, SoundPriority priority = SoundPriority.Normal)
        {
            AudioPlayOptions options = AudioPlayOptions.Default;
            options.Priority = priority;
            return AudioManager.Instance.PlaySoundInternal(path, position, null, true, options);
        }

        /// <summary>在固定世界坐标使用完整参数播放 3D 音效。</summary>
        public static AudioHandle PlaySound3D(string path, Vector3 position, AudioPlayOptions options)
        {
            return AudioManager.Instance.PlaySoundInternal(path, position, null, true, options);
        }

        /// <summary>
        /// 播放跟随指定 Transform 的 3D 音效。
        /// </summary>
        public static AudioHandle PlaySound3D(string path, Transform target, SoundPriority priority = SoundPriority.Normal)
        {
            if (target == null)
            {
                Debug.LogError("[AudioKit] PlaySound3D 失败: 跟随目标 target 为空");
                return AudioHandle.Invalid;
            }

            AudioPlayOptions options = AudioPlayOptions.Default;
            options.Priority = priority;
            return AudioManager.Instance.PlaySoundInternal(path, target.position, target, true, options);
        }

        /// <summary>播放跟随指定 Transform 且带完整参数的 3D 音效。</summary>
        public static AudioHandle PlaySound3D(string path, Transform target, AudioPlayOptions options)
        {
            if (target == null)
            {
                Debug.LogError("[AudioKit] PlaySound3D 失败: 跟随目标 target 为空");
                return AudioHandle.Invalid;
            }

            return AudioManager.Instance.PlaySoundInternal(path, target.position, target, true, options);
        }

        /// <summary>停止全部活跃音效（不影响 BGM）。</summary>
        public static void StopAllSounds()
        {
            if (AudioManager.HasInstance)
            {
                AudioManager.Instance.StopAllSounds();
            }
        }

        /// <summary>全局暂停 BGM 与全部活跃音效（适用于切后台或暂停界面）。</summary>
        public static void PauseAll()
        {
            if (AudioManager.HasInstance)
            {
                AudioManager.Instance.SetAllPaused(true);
            }
        }

        /// <summary>恢复由 <see cref="PauseAll"/> 暂停的 BGM 与音效。</summary>
        public static void ResumeAll()
        {
            if (AudioManager.HasInstance)
            {
                AudioManager.Instance.SetAllPaused(false);
            }
        }

        /// <summary>BGM 音量（0~1）。已初始化时优先读取内存实时状态。</summary>
        public static float MusicVolume
        {
            get => AudioManager.HasInstance && AudioManager.Instance.IsAudioInitialized
                ? AudioManager.Instance.MusicVolume
                : PlayerPrefs.GetFloat(AudioDefines.PREFS_MusicVolume, 1.0f);
            set => AudioManager.Instance.SetMusicVolume(value);
        }

        /// <summary>SFX 音量（0~1）。已初始化时优先读取内存实时状态。</summary>
        public static float SoundVolume
        {
            get => AudioManager.HasInstance && AudioManager.Instance.IsAudioInitialized
                ? AudioManager.Instance.SoundVolume
                : PlayerPrefs.GetFloat(AudioDefines.PREFS_SoundVolume, 1.0f);
            set => AudioManager.Instance.SetSoundVolume(value);
        }

        /// <summary>BGM 总开关。</summary>
        public static bool MusicOn
        {
            get => AudioManager.HasInstance && AudioManager.Instance.IsAudioInitialized
                ? AudioManager.Instance.IsMusicOn
                : PlayerPrefs.GetInt(AudioDefines.PREFS_MusicOn, 1) == 1;
            set => AudioManager.Instance.SetMusicOn(value);
        }

        /// <summary>SFX 总开关。</summary>
        public static bool SoundOn
        {
            get => AudioManager.HasInstance && AudioManager.Instance.IsAudioInitialized
                ? AudioManager.Instance.IsSoundOn
                : PlayerPrefs.GetInt(AudioDefines.PREFS_SoundOn, 1) == 1;
            set => AudioManager.Instance.SetSoundOn(value);
        }
    }
}

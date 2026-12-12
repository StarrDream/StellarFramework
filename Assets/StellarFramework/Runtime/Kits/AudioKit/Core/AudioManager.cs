using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using StellarFramework.Pool;
using UnityEngine;
using UnityEngine.Audio;

namespace StellarFramework.Audio
{
    /// <summary>
    /// 音效优先级
    /// </summary>
    public enum SoundPriority
    {
        Low = 0,
        Normal = 1,
        High = 2,
        Critical = 3
    }

    [RequireComponent(typeof(AudioListener))]
    [Singleton(lifeCycle: SingletonLifeCycle.Global)]
    public class AudioManager : MonoSingleton<AudioManager>
    {
        internal static bool PersistToPlayerPrefs = true;
        internal static float DefaultSameClipCooldownSeconds = 0f;
        internal static int DefaultMaxConcurrentSameClip = 0;
        private static AudioManager _liveInstance;

        /// <summary>当前是否已存在存活的 AudioManager 实例（不会触发懒创建）。</summary>
        public static bool HasInstance => _liveInstance != null;

        protected override void Awake()
        {
            base.Awake();
            _liveInstance = this;
        }

        private IAudioLoader _audioLoader;
        private AudioMixer _mixer;
        private AudioMixerGroup _bgmGroup;
        private AudioMixerGroup _sfxGroup;
        private readonly Dictionary<AudioChannel, AudioMixerGroup> _channelGroups =
            new Dictionary<AudioChannel, AudioMixerGroup>();

        private AudioSource _bgmSourceA;
        private AudioSource _bgmSourceB;
        private bool _isUsingSourceA = true;
        private string _currentBgmPath;
        private string _requestedBgmPath;
        private float _bgmFadeFactorA = 1f;
        private float _bgmFadeFactorB = 0f;

        private FactoryObjectPool<AudioSource> _sfxPool;

        private sealed class ActiveSoundInfo
        {
            public uint HandleId;
            public string ClipPath;
            public AudioSource Source;
            public Transform FollowTarget;
            public SoundPriority Priority;
            public float BaseVolume;
            public bool IsPaused;
            public bool IsFadingOut;
            public bool IsLoading;
            public bool CancelRequested;
        }

        private readonly List<ActiveSoundInfo> _activeSounds = new List<ActiveSoundInfo>(AudioDefines.MAX_SOUND_VOICES);
        private readonly Dictionary<uint, ActiveSoundInfo> _soundsById = new Dictionary<uint, ActiveSoundInfo>(AudioDefines.MAX_SOUND_VOICES);
        private readonly Dictionary<string, float> _lastClipPlayTime = new Dictionary<string, float>(StringComparer.Ordinal);
        private readonly CancellationTokenSource _managerCTS = new CancellationTokenSource();

        private CancellationTokenSource _bgmSwitchCTS;
        private bool _isInitialized;
        private bool _isAllPaused;
        private uint _nextHandleId = 1;

        private float _musicVolume = 1.0f;
        private float _soundVolume = 1.0f;
        private bool _isMusicOn = true;
        private bool _isSoundOn = true;

        public bool IsAudioInitialized => _isInitialized;
        public float MusicVolume => _musicVolume;
        public float SoundVolume => _soundVolume;
        public bool IsMusicOn => _isMusicOn;
        public bool IsSoundOn => _isSoundOn;

        public void Init(AudioMixer mixer, IAudioLoader loader)
        {
            if (loader == null)
            {
                Debug.LogError($"[AudioManager] 初始化失败: loader 为空, TriggerObject={gameObject.name}");
                return;
            }

            if (_isInitialized)
            {
                if (ReferenceEquals(_mixer, mixer) && ReferenceEquals(_audioLoader, loader))
                {
                    Debug.LogWarning(
                        $"[AudioManager] 检测到重复初始化，已忽略, TriggerObject={gameObject.name}, Mixer={mixer?.name ?? "None"}");
                    return;
                }

                ShutdownRuntimeState();
            }

            _mixer = mixer;
            _audioLoader = loader;
            _bgmGroup = null;
            _sfxGroup = null;
            _channelGroups.Clear();

            if (_mixer != null)
            {
                AudioMixerGroup[] bgmGroups = _mixer.FindMatchingGroups(AudioDefines.MIXER_GROUP_BGM);
                AudioMixerGroup[] sfxGroups = _mixer.FindMatchingGroups(AudioDefines.MIXER_GROUP_SFX);

                if (bgmGroups == null || bgmGroups.Length == 0 || sfxGroups == null || sfxGroups.Length == 0)
                {
                    Debug.LogError(
                        $"[AudioManager] 初始化失败: AudioMixer 缺少 BGM 或 SFX Group, TriggerObject={gameObject.name}, Mixer={mixer.name}");
                    return;
                }

                _bgmGroup = bgmGroups[0];
                _sfxGroup = sfxGroups[0];
                CacheOptionalChannelGroup(AudioChannel.Sfx, AudioDefines.MIXER_GROUP_SFX);
                CacheOptionalChannelGroup(AudioChannel.Ui, "UI");
                CacheOptionalChannelGroup(AudioChannel.Voice, "Voice");
                CacheOptionalChannelGroup(AudioChannel.Ambient, "Ambient");
            }

            InitializeBGM();
            InitializeSFXPool();
            LoadSettings();

            _isInitialized = true;
            Debug.Log($"[AudioManager] 初始化完成, Mixer={_mixer?.name ?? "None"}, TriggerObject={gameObject.name}");
        }

        private void CacheOptionalChannelGroup(AudioChannel channel, string groupName)
        {
            if (_mixer == null) return;
            AudioMixerGroup[] matched = _mixer.FindMatchingGroups(groupName);
            _channelGroups[channel] = (matched != null && matched.Length > 0) ? matched[0] : _sfxGroup;
        }

        private AudioMixerGroup ResolveChannelGroup(AudioChannel channel)
        {
            if (_channelGroups.TryGetValue(channel, out AudioMixerGroup group) && group != null)
            {
                return group;
            }

            return _sfxGroup;
        }

        private void Update()
        {
            for (int i = _activeSounds.Count - 1; i >= 0; i--)
            {
                ActiveSoundInfo info = _activeSounds[i];
                if (info == null)
                {
                    _activeSounds.RemoveAt(i);
                    continue;
                }

                if (info.IsLoading)
                {
                    continue;
                }

                if (info.Source == null)
                {
                    RemoveSoundEntryAt(i, info);
                    continue;
                }

                if (!info.IsPaused && !_isAllPaused && !info.Source.isPlaying)
                {
                    _sfxPool?.Recycle(info.Source);
                    RemoveSoundEntryAt(i, info);
                    continue;
                }

                if (info.FollowTarget != null)
                {
                    info.Source.transform.position = info.FollowTarget.position;
                }
            }
        }

        protected override void OnDestroy()
        {
            if (ReferenceEquals(_liveInstance, this))
            {
                _liveInstance = null;
            }

            ShutdownRuntimeState();

            if (!_managerCTS.IsCancellationRequested)
            {
                _managerCTS.Cancel();
            }

            _managerCTS.Dispose();
            base.OnDestroy();
        }

        private void ShutdownRuntimeState()
        {
            StopMusic();
            CancelBgmSwitch();

            if (_audioLoader != null)
            {
                _audioLoader.Release();
                _audioLoader = null;
            }

            StopAllSounds();
            _lastClipPlayTime.Clear();

            if (_bgmSourceA != null)
            {
                _bgmSourceA.Stop();
            }

            if (_bgmSourceB != null)
            {
                _bgmSourceB.Stop();
            }

            _currentBgmPath = null;
            _requestedBgmPath = null;
            _isAllPaused = false;
            _isInitialized = false;
        }

        private void InitializeBGM()
        {
            if (_bgmSourceA == null)
            {
                _bgmSourceA = CreateSource("BGM_Track_A", _bgmGroup);
            }

            if (_bgmSourceB == null)
            {
                _bgmSourceB = CreateSource("BGM_Track_B", _bgmGroup);
            }

            _bgmSourceA.outputAudioMixerGroup = _bgmGroup;
            _bgmSourceB.outputAudioMixerGroup = _bgmGroup;
            _bgmSourceA.loop = true;
            _bgmSourceB.loop = true;
            _bgmSourceA.spatialBlend = 0f;
            _bgmSourceB.spatialBlend = 0f;
        }

        private void InitializeSFXPool()
        {
            _sfxPool = new FactoryObjectPool<AudioSource>(
                factoryMethod: () => CreateSource("SFX_Pool_Item", _sfxGroup),
                allocateMethod: source =>
                {
                    if (source != null)
                    {
                        source.outputAudioMixerGroup = _sfxGroup;
                        source.gameObject.SetActive(true);
                    }
                },
                recycleMethod: source =>
                {
                    if (source == null)
                    {
                        return;
                    }

                    source.Stop();
                    source.clip = null;
                    source.loop = false;
                    source.transform.SetParent(transform);
                    source.transform.localPosition = Vector3.zero;
                    source.spatialBlend = 0f;
                    source.volume = 1f;
                    source.pitch = 1f;
                    source.gameObject.SetActive(false);
                },
                destroyMethod: source =>
                {
                    if (source != null)
                    {
                        Destroy(source.gameObject);
                    }
                },
                maxCount: AudioDefines.MAX_SOUND_VOICES
            );
        }

        private AudioSource CreateSource(string name, AudioMixerGroup group)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform);
            AudioSource source = go.AddComponent<AudioSource>();
            source.outputAudioMixerGroup = group;
            return source;
        }

        // ================= SFX =================

        public AudioHandle PlaySoundInternal(string path, Vector3 position, Transform attachTarget, bool is3D,
            AudioPlayOptions options)
        {
            if (!_isInitialized)
            {
                Debug.LogError($"[AudioManager] 播放音效失败: 系统未初始化, Path={path}, TriggerObject={gameObject.name}");
                return AudioHandle.Invalid;
            }

            if (!_isSoundOn || string.IsNullOrEmpty(path))
            {
                return AudioHandle.Invalid;
            }

            float cooldown = options.CooldownSeconds > 0f ? options.CooldownSeconds : DefaultSameClipCooldownSeconds;
            if (cooldown > 0f)
            {
                float now = Time.unscaledTime;
                if (_lastClipPlayTime.TryGetValue(path, out float lastTime) && (now - lastTime) < cooldown)
                {
                    return AudioHandle.Invalid;
                }

                _lastClipPlayTime[path] = now;
            }

            int sameClipCap = options.MaxConcurrentSameClip > 0
                ? options.MaxConcurrentSameClip
                : DefaultMaxConcurrentSameClip;
            if (sameClipCap > 0 && CountActiveSoundsForClip(path) >= sameClipCap)
            {
                return AudioHandle.Invalid;
            }

            if (_activeSounds.Count >= AudioDefines.MAX_SOUND_VOICES)
            {
                if (!TryEvictLowPrioritySound(options.Priority))
                {
                    Debug.LogWarning(
                        $"[AudioManager] 音效池已满且无法剔除，丢弃音效, Path={path}, Priority={options.Priority}, ActiveCount={_activeSounds.Count}");
                    return AudioHandle.Invalid;
                }
            }

            uint handleId = _nextHandleId++;
            if (_nextHandleId == 0) _nextHandleId = 1;

            var info = new ActiveSoundInfo
            {
                HandleId = handleId,
                ClipPath = path,
                FollowTarget = attachTarget,
                Priority = options.Priority,
                BaseVolume = Mathf.Clamp01(options.Volume <= 0f && options.Pitch <= 0f ? 1f : options.Volume),
                IsLoading = true
            };
            _activeSounds.Add(info);
            _soundsById[handleId] = info;

            PlaySoundAsync(info, path, position, attachTarget, is3D, options).Forget();
            return new AudioHandle(handleId);
        }

        private int CountActiveSoundsForClip(string path)
        {
            int count = 0;
            for (int i = 0; i < _activeSounds.Count; i++)
            {
                if (string.Equals(_activeSounds[i]?.ClipPath, path, StringComparison.Ordinal))
                {
                    count++;
                }
            }

            return count;
        }

        public bool IsSoundHandleActive(uint handleId)
        {
            return _soundsById.ContainsKey(handleId);
        }

        public void StopSound(uint handleId, float fadeOutSeconds)
        {
            if (!_soundsById.TryGetValue(handleId, out ActiveSoundInfo info) || info == null)
            {
                return;
            }

            if (info.IsLoading || info.Source == null || fadeOutSeconds <= 0f)
            {
                info.CancelRequested = true;
                RecycleAndRemoveSound(info);
                return;
            }

            if (info.IsFadingOut)
            {
                return;
            }

            info.IsFadingOut = true;
            FadeOutAndStopAsync(info, fadeOutSeconds).Forget();
        }

        public void SetSoundPaused(uint handleId, bool paused)
        {
            if (!_soundsById.TryGetValue(handleId, out ActiveSoundInfo info) || info == null)
            {
                return;
            }

            info.IsPaused = paused;
            if (info.Source == null) return;
            if (paused)
            {
                info.Source.Pause();
            }
            else if (!_isAllPaused)
            {
                info.Source.UnPause();
            }
        }

        public void SetSoundVolume(uint handleId, float volume)
        {
            if (!_soundsById.TryGetValue(handleId, out ActiveSoundInfo info) || info == null)
            {
                return;
            }

            info.BaseVolume = Mathf.Clamp01(volume);
            if (info.Source != null)
            {
                info.Source.volume = ComputeEffectiveSoundVolume(info.BaseVolume);
            }
        }

        public void SetSoundPitch(uint handleId, float pitch)
        {
            if (!_soundsById.TryGetValue(handleId, out ActiveSoundInfo info) || info == null || info.Source == null)
            {
                return;
            }

            info.Source.pitch = Mathf.Clamp(pitch, -3f, 3f);
        }

        public void StopAllSounds()
        {
            for (int i = _activeSounds.Count - 1; i >= 0; i--)
            {
                ActiveSoundInfo info = _activeSounds[i];
                if (info == null) continue;
                info.CancelRequested = true;
                if (info.Source != null)
                {
                    info.Source.Stop();
                    _sfxPool?.Recycle(info.Source);
                    info.Source = null;
                }
            }

            _activeSounds.Clear();
            _soundsById.Clear();
        }

        public void SetAllPaused(bool paused)
        {
            if (_isAllPaused == paused) return;
            _isAllPaused = paused;

            if (_bgmSourceA != null && _bgmSourceA.clip != null)
            {
                if (paused) _bgmSourceA.Pause();
                else _bgmSourceA.UnPause();
            }

            if (_bgmSourceB != null && _bgmSourceB.clip != null)
            {
                if (paused) _bgmSourceB.Pause();
                else _bgmSourceB.UnPause();
            }

            for (int i = 0; i < _activeSounds.Count; i++)
            {
                ActiveSoundInfo info = _activeSounds[i];
                if (info?.Source == null) continue;
                if (paused)
                {
                    info.Source.Pause();
                }
                else if (!info.IsPaused)
                {
                    info.Source.UnPause();
                }
            }
        }

        private async UniTaskVoid FadeOutAndStopAsync(ActiveSoundInfo info, float fadeOutSeconds)
        {
            float startVol = info.Source != null ? info.Source.volume : 0f;
            float elapsed = 0f;
            try
            {
                while (elapsed < fadeOutSeconds)
                {
                    if (this == null || !_isInitialized || info.CancelRequested || info.Source == null)
                    {
                        return;
                    }

                    elapsed += Time.unscaledDeltaTime;
                    float t = Mathf.Clamp01(elapsed / fadeOutSeconds);
                    info.Source.volume = Mathf.Lerp(startVol, 0f, t);
                    await UniTask.Yield(PlayerLoopTiming.Update, _managerCTS.Token);
                }
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                RecycleAndRemoveSound(info);
            }
        }

        private bool TryEvictLowPrioritySound(SoundPriority newPriority)
        {
            ActiveSoundInfo candidate = null;
            SoundPriority minPriority = SoundPriority.Critical;

            for (int i = 0; i < _activeSounds.Count; i++)
            {
                ActiveSoundInfo info = _activeSounds[i];
                if (info == null)
                {
                    continue;
                }

                if (info.Priority < minPriority)
                {
                    minPriority = info.Priority;
                    candidate = info;
                }
            }

            if (candidate != null && minPriority < newPriority)
            {
                candidate.CancelRequested = true;
                RecycleAndRemoveSound(candidate);
                return true;
            }

            return false;
        }

        private void RecycleAndRemoveSound(ActiveSoundInfo info)
        {
            if (info == null) return;
            if (info.Source != null)
            {
                info.Source.Stop();
                _sfxPool?.Recycle(info.Source);
                info.Source = null;
            }

            _soundsById.Remove(info.HandleId);
            _activeSounds.Remove(info);
        }

        private void RemoveSoundEntryAt(int index, ActiveSoundInfo info)
        {
            if (info != null)
            {
                _soundsById.Remove(info.HandleId);
            }

            _activeSounds.RemoveAt(index);
        }

        private async UniTaskVoid PlaySoundAsync(ActiveSoundInfo info, string path, Vector3 position,
            Transform attachTarget, bool is3D, AudioPlayOptions options)
        {
            try
            {
                AudioClip clip = await _audioLoader.LoadAudioAsync(path, _managerCTS.Token);
                if (this == null || !_isInitialized || !_isSoundOn || info.CancelRequested || clip == null)
                {
                    RecycleAndRemoveSound(info);
                    return;
                }

                AudioSource source = _sfxPool.Allocate();
                if (source == null)
                {
                    Debug.LogError(
                        $"[AudioManager] 播放音效失败: 从对象池分配 AudioSource 为空, Path={path}, TriggerObject={gameObject.name}");
                    RecycleAndRemoveSound(info);
                    return;
                }

                info.Source = source;
                info.IsLoading = false;

                source.outputAudioMixerGroup = ResolveChannelGroup(options.Channel);
                source.clip = clip;
                source.loop = options.Loop;
                source.volume = ComputeEffectiveSoundVolume(info.BaseVolume);
                float basePitch = options.Pitch <= 0f ? 1f : options.Pitch;
                float jitter = Mathf.Abs(options.PitchJitter);
                source.pitch = jitter > 0f
                    ? Mathf.Clamp(basePitch + UnityEngine.Random.Range(-jitter, jitter), -3f, 3f)
                    : basePitch;

                source.spatialBlend = is3D ? 1.0f : 0.0f;
                if (is3D)
                {
                    source.minDistance = options.MinDistance > 0f ? options.MinDistance : 1.0f;
                    source.maxDistance = options.MaxDistance > source.minDistance ? options.MaxDistance : 20.0f;
                    source.rolloffMode = options.RolloffMode;
                    source.transform.position = attachTarget != null ? attachTarget.position : position;
                }

                source.Play();
                if (info.IsPaused || _isAllPaused)
                {
                    source.Pause();
                }
            }
            catch (OperationCanceledException) when (_managerCTS.IsCancellationRequested)
            {
                RecycleAndRemoveSound(info);
            }
        }

        private float ComputeEffectiveSoundVolume(float baseVolume)
        {
            float clamped = Mathf.Clamp01(baseVolume);
            if (_mixer != null)
            {
                return clamped;
            }

            return _isSoundOn ? clamped * _soundVolume : 0f;
        }

        private float ComputeEffectiveMusicVolume(float fadeFactor)
        {
            float clamped = Mathf.Clamp01(fadeFactor);
            if (_mixer != null)
            {
                return clamped;
            }

            return _isMusicOn ? clamped * _musicVolume : 0f;
        }

        // ================= BGM =================

        public void PlayMusic(string path, float fadeDuration)
        {
            if (!_isInitialized)
            {
                Debug.LogError($"[AudioManager] 播放 BGM 失败: 系统未初始化, Path={path}, TriggerObject={gameObject.name}");
                return;
            }

            if (string.IsNullOrEmpty(path))
            {
                Debug.LogError($"[AudioManager] 播放 BGM 失败: path 为空, TriggerObject={gameObject.name}");
                return;
            }

            if (_currentBgmPath == path || _requestedBgmPath == path)
            {
                return;
            }

            CancelBgmSwitch();

            _requestedBgmPath = path;
            CancellationTokenSource switchCts = CancellationTokenSource.CreateLinkedTokenSource(_managerCTS.Token);
            _bgmSwitchCTS = switchCts;
            PlayMusicAsync(path, Mathf.Max(0f, fadeDuration), switchCts).Forget();
        }

        private async UniTaskVoid PlayMusicAsync(string path, float fadeDuration, CancellationTokenSource switchCts)
        {
            CancellationToken token = switchCts.Token;

            try
            {
                AudioClip clip = await _audioLoader.LoadAudioAsync(path, token);
                if (clip == null || this == null || !_isInitialized || token.IsCancellationRequested)
                {
                    if (ReferenceEquals(_bgmSwitchCTS, switchCts))
                    {
                        _requestedBgmPath = null;
                    }

                    return;
                }

                AudioSource targetSource = _isUsingSourceA ? _bgmSourceB : _bgmSourceA;
                AudioSource currentSource = _isUsingSourceA ? _bgmSourceA : _bgmSourceB;

                if (targetSource == null || currentSource == null)
                {
                    Debug.LogError(
                        $"[AudioManager] 切换 BGM 失败: BGM Source 丢失, Path={path}, TriggerObject={gameObject.name}");

                    if (ReferenceEquals(_bgmSwitchCTS, switchCts))
                    {
                        _requestedBgmPath = null;
                    }

                    return;
                }

                targetSource.clip = clip;
                targetSource.volume = 0f;
                targetSource.Play();
                if (_isAllPaused)
                {
                    targetSource.Pause();
                }

                _currentBgmPath = path;
                _requestedBgmPath = path;

                if (fadeDuration <= 0f)
                {
                    currentSource.Stop();
                    SetBgmFadeFactors(!_isUsingSourceA, 1f, 0f);
                    _isUsingSourceA = !_isUsingSourceA;
                    return;
                }

                float timer = 0f;
                while (timer < fadeDuration)
                {
                    if (this == null || !_isInitialized || token.IsCancellationRequested)
                    {
                        return;
                    }

                    timer += Time.unscaledDeltaTime;
                    float t = Mathf.Clamp01(timer / fadeDuration);
                    SetBgmFadeFactors(!_isUsingSourceA, t, currentSource.isPlaying ? 1f - t : 0f);
                    await UniTask.Yield(PlayerLoopTiming.Update, token);
                }

                currentSource.Stop();
                SetBgmFadeFactors(!_isUsingSourceA, 1f, 0f);
                _isUsingSourceA = !_isUsingSourceA;
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
            }
            finally
            {
                if (ReferenceEquals(_bgmSwitchCTS, switchCts))
                {
                    if (_currentBgmPath != path)
                    {
                        _requestedBgmPath = null;
                    }

                    switchCts.Dispose();
                    _bgmSwitchCTS = null;
                }
            }
        }

        private void SetBgmFadeFactors(bool targetIsA, float targetFactor, float currentFactor)
        {
            if (targetIsA)
            {
                _bgmFadeFactorA = targetFactor;
                _bgmFadeFactorB = currentFactor;
            }
            else
            {
                _bgmFadeFactorB = targetFactor;
                _bgmFadeFactorA = currentFactor;
            }

            ApplyDirectBgmVolumes();
        }

        private void ApplyDirectBgmVolumes()
        {
            if (_bgmSourceA != null) _bgmSourceA.volume = ComputeEffectiveMusicVolume(_bgmFadeFactorA);
            if (_bgmSourceB != null) _bgmSourceB.volume = ComputeEffectiveMusicVolume(_bgmFadeFactorB);
        }

        public void StopMusic()
        {
            CancelBgmSwitch();
            _currentBgmPath = null;
            _requestedBgmPath = null;

            if (_bgmSourceA != null)
            {
                _bgmSourceA.Stop();
                _bgmSourceA.clip = null;
                _bgmFadeFactorA = 0f;
                _bgmSourceA.volume = 0f;
            }

            if (_bgmSourceB != null)
            {
                _bgmSourceB.Stop();
                _bgmSourceB.clip = null;
                _bgmFadeFactorB = 0f;
                _bgmSourceB.volume = 0f;
            }
        }

        // ================= Settings =================

        private void LoadSettings()
        {
            if (PersistToPlayerPrefs)
            {
                _musicVolume = PlayerPrefs.GetFloat(AudioDefines.PREFS_MusicVolume, 1.0f);
                _soundVolume = PlayerPrefs.GetFloat(AudioDefines.PREFS_SoundVolume, 1.0f);
                _isMusicOn = PlayerPrefs.GetInt(AudioDefines.PREFS_MusicOn, 1) == 1;
                _isSoundOn = PlayerPrefs.GetInt(AudioDefines.PREFS_SoundOn, 1) == 1;
            }

            ApplyCurrentMusicVolume();
            ApplyCurrentSoundVolume();
        }

        public void SetMusicVolume(float v)
        {
            _musicVolume = Mathf.Clamp01(v);
            if (PersistToPlayerPrefs)
            {
                PlayerPrefs.SetFloat(AudioDefines.PREFS_MusicVolume, _musicVolume);
            }

            ApplyCurrentMusicVolume();
        }

        public void SetSoundVolume(float v)
        {
            _soundVolume = Mathf.Clamp01(v);
            if (PersistToPlayerPrefs)
            {
                PlayerPrefs.SetFloat(AudioDefines.PREFS_SoundVolume, _soundVolume);
            }

            ApplyCurrentSoundVolume();
        }

        public void SetMusicOn(bool isOn)
        {
            _isMusicOn = isOn;
            if (PersistToPlayerPrefs)
            {
                PlayerPrefs.SetInt(AudioDefines.PREFS_MusicOn, isOn ? 1 : 0);
            }

            ApplyCurrentMusicVolume();
        }

        public void SetSoundOn(bool isOn)
        {
            _isSoundOn = isOn;
            if (PersistToPlayerPrefs)
            {
                PlayerPrefs.SetInt(AudioDefines.PREFS_SoundOn, isOn ? 1 : 0);
            }

            ApplyCurrentSoundVolume();

            if (!isOn)
            {
                StopAllSounds();
            }
        }

        private void ApplyCurrentMusicVolume()
        {
            if (_mixer != null)
            {
                ApplyMixerVolume(AudioDefines.MIXER_PARAM_BGM_VOLUME, _isMusicOn ? _musicVolume : 0f);
            }
            else
            {
                ApplyDirectBgmVolumes();
            }
        }

        private void ApplyCurrentSoundVolume()
        {
            if (_mixer != null)
            {
                ApplyMixerVolume(AudioDefines.MIXER_PARAM_SFX_VOLUME, _isSoundOn ? _soundVolume : 0f);
            }
            else
            {
                for (int i = 0; i < _activeSounds.Count; i++)
                {
                    ActiveSoundInfo info = _activeSounds[i];
                    if (info?.Source != null)
                    {
                        info.Source.volume = ComputeEffectiveSoundVolume(info.BaseVolume);
                    }
                }
            }
        }

        /// <summary>
        /// 将 0~1 线性音量转换为 AudioMixer 的对数分贝值
        /// </summary>
        private void ApplyMixerVolume(string paramName, float linearVolume)
        {
            if (_mixer == null)
            {
                return;
            }

            float dbVolume = linearVolume <= 0.0001f ? -80f : Mathf.Log10(linearVolume) * 20f;
            _mixer.SetFloat(paramName, dbVolume);
        }

        private void CancelBgmSwitch()
        {
            if (_bgmSwitchCTS == null)
            {
                return;
            }

            if (!_bgmSwitchCTS.IsCancellationRequested)
            {
                _bgmSwitchCTS.Cancel();
            }
        }
    }
}

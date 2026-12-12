using System;
using UnityEngine;

namespace StellarFramework.Audio
{
    /// <summary>
    /// 音效通道分类。
    /// 若 AudioMixer 中存在同名 Group 则自动路由至该 Group；不存在时平滑回退到默认 SFX Group。
    /// </summary>
    public enum AudioChannel
    {
        Sfx = 0,
        Ui = 1,
        Voice = 2,
        Ambient = 3
    }

    /// <summary>
    /// 单次音效播放的可选参数。
    /// 使用 <see cref="Default"/> 获取标准默认值，避免硬编码 3D 衰减或音高。
    /// </summary>
    public struct AudioPlayOptions
    {
        /// <summary>单次播放音量倍率（0~1）。</summary>
        public float Volume;
        /// <summary>基础音高倍率（默认 1.0）。</summary>
        public float Pitch;
        /// <summary>音高随机抖动幅度（例如 0.05 表示在 [Pitch-0.05, Pitch+0.05] 间随机）。</summary>
        public float PitchJitter;
        /// <summary>是否循环播放（常用于环境音、持续技能音；需要通过 <see cref="AudioHandle.Stop"/> 结束）。</summary>
        public bool Loop;
        /// <summary>声道优先级。</summary>
        public SoundPriority Priority;
        /// <summary>目标音效通道。</summary>
        public AudioChannel Channel;
        /// <summary>3D 音效最小衰减距离。</summary>
        public float MinDistance;
        /// <summary>3D 音效最大衰减距离。</summary>
        public float MaxDistance;
        /// <summary>3D 音效衰减曲线模式。</summary>
        public AudioRolloffMode RolloffMode;
        /// <summary>同名音效最小触发间隔（秒）；大于 0 时在冷却期内忽略重复触发。</summary>
        public float CooldownSeconds;
        /// <summary>同名音效允许同时播放的最大实例数；小于等于 0 表示使用全局默认限制。</summary>
        public int MaxConcurrentSameClip;

        /// <summary>返回推荐默认播放参数。</summary>
        public static AudioPlayOptions Default => new AudioPlayOptions
        {
            Volume = 1f,
            Pitch = 1f,
            PitchJitter = 0f,
            Loop = false,
            Priority = SoundPriority.Normal,
            Channel = AudioChannel.Sfx,
            MinDistance = 1f,
            MaxDistance = 20f,
            RolloffMode = AudioRolloffMode.Linear,
            CooldownSeconds = 0f,
            MaxConcurrentSameClip = 0
        };
    }

    /// <summary>
    /// 单次音效播放句柄。
    /// 用于对已触发的 2D/3D/循环音效执行停止、淡出、暂停、恢复及实时音量/音高控制。
    /// </summary>
    public readonly struct AudioHandle : IEquatable<AudioHandle>
    {
        /// <summary>表示未播放或被冷却/声道上限拒绝的无效句柄。</summary>
        public static readonly AudioHandle Invalid = default;

        internal readonly uint Id;

        internal AudioHandle(uint id)
        {
            Id = id;
        }

        /// <summary>句柄是否指向一次有效提交的播放请求。</summary>
        public bool IsValid => Id != 0;

        /// <summary>该句柄对应的音效当前是否仍在播放或加载中。</summary>
        public bool IsActive => IsValid && AudioManager.HasInstance && AudioManager.Instance.IsSoundHandleActive(Id);

        /// <summary>停止该音效；<paramref name="fadeOutSeconds"/> 大于 0 时先平滑淡出再回收。</summary>
        public void Stop(float fadeOutSeconds = 0f)
        {
            if (IsValid && AudioManager.HasInstance)
            {
                AudioManager.Instance.StopSound(Id, fadeOutSeconds);
            }
        }

        /// <summary>暂停该音效。</summary>
        public void Pause()
        {
            if (IsValid && AudioManager.HasInstance)
            {
                AudioManager.Instance.SetSoundPaused(Id, true);
            }
        }

        /// <summary>恢复该音效播放。</summary>
        public void Resume()
        {
            if (IsValid && AudioManager.HasInstance)
            {
                AudioManager.Instance.SetSoundPaused(Id, false);
            }
        }

        /// <summary>动态调整该音效实例的相对音量（0~1）。</summary>
        public void SetVolume(float volume)
        {
            if (IsValid && AudioManager.HasInstance)
            {
                AudioManager.Instance.SetSoundVolume(Id, volume);
            }
        }

        /// <summary>动态调整该音效实例的音高。</summary>
        public void SetPitch(float pitch)
        {
            if (IsValid && AudioManager.HasInstance)
            {
                AudioManager.Instance.SetSoundPitch(Id, pitch);
            }
        }

        public bool Equals(AudioHandle other) => Id == other.Id;
        public override bool Equals(object obj) => obj is AudioHandle other && Equals(other);
        public override int GetHashCode() => (int)Id;
        public static bool operator ==(AudioHandle left, AudioHandle right) => left.Id == right.Id;
        public static bool operator !=(AudioHandle left, AudioHandle right) => left.Id != right.Id;
    }
}

using System;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;
using UnityEngine.Networking;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace StellarFramework.Editor
{
    public enum FrameworkInstallKind
    {
        UpmGit = 0,
        DevSource = 1,
        LocalSource = 2,
        Unknown = 3
    }

    public sealed class FrameworkReleaseInfo
    {
        public string TagName = string.Empty;
        public string Version = string.Empty;
        public string ReleaseName = string.Empty;
        public string ReleaseUrl = string.Empty;
        public string PublishedAt = string.Empty;
        public string Body = string.Empty;
    }

    /// <summary>
    /// StellarFramework 框架版本检查与 UPM 更新服务。
    /// 支持自动静默检查、手动检查、忽略指定版本，以及 UPM 安装形态下的一键升级。
    /// </summary>
    [InitializeOnLoad]
    public static class StellarUpdateService
    {
        public const string RepositorySlug = "StarrDream/StellarFramework";
        public const string LatestReleaseApiUrl = "https://api.github.com/repos/StarrDream/StellarFramework/releases/latest";
        public const string ReleasesPageUrl = "https://github.com/StarrDream/StellarFramework/releases";
        public const string UpmGitBaseUrl = "https://github.com/StarrDream/StellarFramework.git?path=/Assets/StellarFramework";
        public const string FallbackVersion = "2.1.0";

        private const string PrefAutoCheck = "StellarFramework.Update.AutoCheck";
        private const string PrefIgnoredVersion = "StellarFramework.Update.IgnoredVersion";
        private const string PrefLastCheckTicks = "StellarFramework.Update.LastCheckUtcTicks";
        private const string PrefCachedTag = "StellarFramework.Update.CachedTag";
        private const string PrefCachedVersion = "StellarFramework.Update.CachedVersion";
        private const string PrefCachedName = "StellarFramework.Update.CachedName";
        private const string PrefCachedUrl = "StellarFramework.Update.CachedUrl";
        private const string PrefCachedPublishedAt = "StellarFramework.Update.CachedPublishedAt";
        private const string SessionAutoCheckedKey = "StellarFramework.Update.SessionChecked";

        private const double AutoCheckCooldownHours = 24.0;

        private static UnityWebRequest _checkRequest;
        private static Action<bool, string> _checkCallback;
        private static AddRequest _updateRequest;
        private static Action<bool, string> _updateCallback;
        private static string _updatingTargetVersion = string.Empty;
        private static string _lastError = string.Empty;
        private static FrameworkReleaseInfo _latestRelease;
        private static bool _cacheLoaded;

        public static event Action OnStateChanged;

        public static bool IsChecking => _checkRequest != null;
        public static bool IsUpdating => _updateRequest != null;
        public static string LastError => _lastError ?? string.Empty;
        public static string UpdatingTargetVersion => _updatingTargetVersion ?? string.Empty;

        public static bool AutoCheckEnabled
        {
            get => EditorPrefs.GetBool(PrefAutoCheck, true);
            set
            {
                if (AutoCheckEnabled == value)
                {
                    return;
                }

                EditorPrefs.SetBool(PrefAutoCheck, value);
                OnStateChanged?.Invoke();
            }
        }

        public static string IgnoredVersion
        {
            get => EditorPrefs.GetString(PrefIgnoredVersion, string.Empty);
            private set
            {
                EditorPrefs.SetString(PrefIgnoredVersion, value ?? string.Empty);
                OnStateChanged?.Invoke();
            }
        }

        public static DateTime? LastCheckedUtc
        {
            get
            {
                string raw = EditorPrefs.GetString(PrefLastCheckTicks, string.Empty);
                if (long.TryParse(raw, out long ticks) && ticks > 0)
                {
                    return new DateTime(ticks, DateTimeKind.Utc);
                }

                return null;
            }
        }

        public static FrameworkReleaseInfo LatestRelease
        {
            get
            {
                EnsureCacheLoaded();
                return _latestRelease;
            }
        }

        public static string CurrentVersion => DetectCurrentVersion();

        public static FrameworkInstallKind InstallKind => DetectInstallKind();

        public static bool HasUpdate
        {
            get
            {
                FrameworkReleaseInfo release = LatestRelease;
                if (release == null || string.IsNullOrWhiteSpace(release.Version))
                {
                    return false;
                }

                return CompareSemVer(release.Version, CurrentVersion) > 0;
            }
        }

        public static bool IsCurrentUpdateIgnored
        {
            get
            {
                FrameworkReleaseInfo release = LatestRelease;
                if (release == null || string.IsNullOrWhiteSpace(release.Version))
                {
                    return false;
                }

                return !string.IsNullOrWhiteSpace(IgnoredVersion) &&
                       string.Equals(NormalizeVersion(IgnoredVersion), NormalizeVersion(release.Version), StringComparison.OrdinalIgnoreCase);
            }
        }

        public static bool HasVisibleUpdate => HasUpdate && !IsCurrentUpdateIgnored;

        static StellarUpdateService()
        {
            if (Application.isBatchMode)
            {
                return;
            }

            EditorApplication.delayCall += TryAutoCheckOnLoad;
        }

        private static void TryAutoCheckOnLoad()
        {
            if (!AutoCheckEnabled || SessionState.GetBool(SessionAutoCheckedKey, false))
            {
                return;
            }

            SessionState.SetBool(SessionAutoCheckedKey, true);
            StartCheck(force: false);
        }

        public static void IgnoreLatestUpdate()
        {
            FrameworkReleaseInfo release = LatestRelease;
            if (release == null || string.IsNullOrWhiteSpace(release.Version))
            {
                return;
            }

            IgnoredVersion = NormalizeVersion(release.Version);
        }

        public static void ClearIgnoredVersion()
        {
            IgnoredVersion = string.Empty;
        }

        public static string BuildUpmInstallUrl(string tagOrVersion)
        {
            string normalized = NormalizeVersion(tagOrVersion);
            if (string.IsNullOrWhiteSpace(normalized))
            {
                return UpmGitBaseUrl;
            }

            string tag = tagOrVersion.StartsWith("v", StringComparison.OrdinalIgnoreCase)
                ? tagOrVersion.Trim()
                : "v" + normalized;
            return $"{UpmGitBaseUrl}#{tag}";
        }

        public static bool StartCheck(bool force, Action<bool, string> onCompleted = null)
        {
            EnsureCacheLoaded();

            if (_checkRequest != null)
            {
                onCompleted?.Invoke(false, ToolsHubLocalization.T("正在检查更新，请稍候。", "Update check is already in progress."));
                return false;
            }

            if (!force && LastCheckedUtc.HasValue)
            {
                double elapsedHours = (DateTime.UtcNow - LastCheckedUtc.Value).TotalHours;
                if (elapsedHours >= 0 && elapsedHours < AutoCheckCooldownHours)
                {
                    onCompleted?.Invoke(true, ToolsHubLocalization.T("已使用缓存的版本检查结果。", "Using cached release check result."));
                    return false;
                }
            }

            _lastError = string.Empty;
            _checkCallback = onCompleted;
            _checkRequest = UnityWebRequest.Get(LatestReleaseApiUrl);
            _checkRequest.timeout = 12;
            _checkRequest.SetRequestHeader("User-Agent", "StellarFramework-Unity-ToolsHub/" + CurrentVersion);
            _checkRequest.SetRequestHeader("Accept", "application/vnd.github+json");
            _checkRequest.SendWebRequest();
            EditorApplication.update += PollCheckRequest;
            OnStateChanged?.Invoke();
            return true;
        }

        public static bool StartUpdateToLatest(Action<bool, string> onCompleted = null)
        {
            FrameworkReleaseInfo release = LatestRelease;
            if (release == null || string.IsNullOrWhiteSpace(release.Version))
            {
                string msg = ToolsHubLocalization.T("尚未检测到可更新的版本，请先检查更新。", "No target release found. Please check for updates first.");
                onCompleted?.Invoke(false, msg);
                return false;
            }

            return StartUpdateToVersion(release.TagName, onCompleted);
        }

        public static bool StartUpdateToVersion(string tagOrVersion, Action<bool, string> onCompleted = null)
        {
            if (_updateRequest != null)
            {
                string msg = ToolsHubLocalization.T("正在更新框架，请等待当前任务完成。", "Framework update is already running.");
                onCompleted?.Invoke(false, msg);
                return false;
            }

            FrameworkInstallKind kind = InstallKind;
            if (kind != FrameworkInstallKind.UpmGit)
            {
                string msg = kind == FrameworkInstallKind.DevSource
                    ? ToolsHubLocalization.T(
                        "当前为 StellarFramework.Dev 开发源码仓，为防止覆盖源码已禁用 UPM 自动覆盖更新，请通过 Git 拉取更新。",
                        "Current project is StellarFramework.Dev source repository. UPM overwrite is disabled; pull via Git instead.")
                    : ToolsHubLocalization.T(
                        "当前工程通过本地源码或 .unitypackage 引入，请前往 GitHub Releases 页面下载或切换为 UPM 安装。",
                        "Installed via local source / .unitypackage. Open GitHub Releases or switch to UPM Git URL to auto-update.");
                onCompleted?.Invoke(false, msg);
                return false;
            }

            string installUrl = BuildUpmInstallUrl(tagOrVersion);
            _updatingTargetVersion = NormalizeVersion(tagOrVersion);
            _updateCallback = onCompleted;
            _updateRequest = Client.Add(installUrl);
            EditorApplication.update += PollUpdateRequest;
            OnStateChanged?.Invoke();
            return true;
        }

        private static void PollCheckRequest()
        {
            if (_checkRequest == null)
            {
                EditorApplication.update -= PollCheckRequest;
                return;
            }

            if (!_checkRequest.isDone)
            {
                return;
            }

            UnityWebRequest finished = _checkRequest;
            Action<bool, string> callback = _checkCallback;
            _checkRequest = null;
            _checkCallback = null;
            EditorApplication.update -= PollCheckRequest;

            try
            {
                if (finished.result != UnityWebRequest.Result.Success)
                {
                    _lastError = string.IsNullOrWhiteSpace(finished.error)
                        ? $"HTTP {finished.responseCode}"
                        : finished.error;
                    callback?.Invoke(false, _lastError);
                    OnStateChanged?.Invoke();
                    return;
                }

                string json = finished.downloadHandler?.text ?? string.Empty;
                FrameworkReleaseInfo parsed = ParseGitHubLatestReleaseJson(json);
                if (parsed == null || string.IsNullOrWhiteSpace(parsed.Version))
                {
                    _lastError = ToolsHubLocalization.T("无法解析 GitHub Release 版本信息。", "Failed to parse GitHub release metadata.");
                    callback?.Invoke(false, _lastError);
                    OnStateChanged?.Invoke();
                    return;
                }

                _latestRelease = parsed;
                SaveCache(parsed);
                EditorPrefs.SetString(PrefLastCheckTicks, DateTime.UtcNow.Ticks.ToString());
                _lastError = string.Empty;

                string summary = HasUpdate
                    ? ToolsHubLocalization.T("发现新版本 v{0}（当前 v{1}）", "New release v{0} available (current v{1})", parsed.Version, CurrentVersion)
                    : ToolsHubLocalization.T("当前已是最新版本 v{0}", "Up to date (v{0})", CurrentVersion);
                callback?.Invoke(true, summary);
                OnStateChanged?.Invoke();
            }
            finally
            {
                finished.Dispose();
            }
        }

        private static void PollUpdateRequest()
        {
            if (_updateRequest == null)
            {
                EditorUtility.ClearProgressBar();
                EditorApplication.update -= PollUpdateRequest;
                return;
            }

            if (!_updateRequest.IsCompleted)
            {
                EditorUtility.DisplayProgressBar(
                    ToolsHubLocalization.T("StellarFramework 框架更新", "StellarFramework Update"),
                    ToolsHubLocalization.T("正在通过 UPM 更新至 v{0}...", "Updating to v{0} via UPM...", _updatingTargetVersion),
                    0.6f);
                return;
            }

            AddRequest finished = _updateRequest;
            string targetVer = _updatingTargetVersion;
            Action<bool, string> callback = _updateCallback;

            _updateRequest = null;
            _updateCallback = null;
            _updatingTargetVersion = string.Empty;
            EditorUtility.ClearProgressBar();
            EditorApplication.update -= PollUpdateRequest;

            if (finished.Status == StatusCode.Success)
            {
                ClearIgnoredVersion();
                string okMsg = ToolsHubLocalization.T("已通过 UPM 更新至 v{0}，等待 Unity 重新编译。", "Updated to v{0} via UPM. Waiting for Unity recompile.", targetVer);
                Debug.Log($"[StellarFramework] {okMsg}");
                callback?.Invoke(true, okMsg);
            }
            else
            {
                string err = finished.Error?.message ?? finished.Status.ToString();
                _lastError = err;
                Debug.LogError($"[StellarFramework] UPM update failed: {err}");
                callback?.Invoke(false, err);
            }

            OnStateChanged?.Invoke();
        }

        public static FrameworkReleaseInfo ParseGitHubLatestReleaseJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return null;
            }

            object parsed = StellarMcpJson.Deserialize(json);
            if (!(parsed is System.Collections.Generic.Dictionary<string, object> dict))
            {
                return null;
            }

            string tag = GetString(dict, "tag_name");
            string version = NormalizeVersion(tag);
            if (string.IsNullOrWhiteSpace(version))
            {
                return null;
            }

            string name = GetString(dict, "name");
            string htmlUrl = GetString(dict, "html_url");
            string publishedAt = GetString(dict, "published_at");
            string body = GetString(dict, "body");

            return new FrameworkReleaseInfo
            {
                TagName = tag,
                Version = version,
                ReleaseName = string.IsNullOrWhiteSpace(name) ? tag : name,
                ReleaseUrl = string.IsNullOrWhiteSpace(htmlUrl) ? ReleasesPageUrl : htmlUrl,
                PublishedAt = publishedAt,
                Body = body
            };
        }

        public static string NormalizeVersion(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return string.Empty;
            }

            string trimmed = raw.Trim();
            if (trimmed.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            {
                trimmed = trimmed.Substring(1);
            }

            return trimmed;
        }

        public static int CompareSemVer(string left, string right)
        {
            string a = NormalizeVersion(left);
            string b = NormalizeVersion(right);
            if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase))
            {
                return 0;
            }

            SplitPreRelease(a, out string aCore, out string aPre);
            SplitPreRelease(b, out string bCore, out string bPre);

            int[] aParts = ParseNumericSegments(aCore);
            int[] bParts = ParseNumericSegments(bCore);
            int max = Math.Max(aParts.Length, bParts.Length);
            for (int i = 0; i < max; i++)
            {
                int av = i < aParts.Length ? aParts[i] : 0;
                int bv = i < bParts.Length ? bParts[i] : 0;
                if (av != bv)
                {
                    return av.CompareTo(bv);
                }
            }

            if (string.IsNullOrEmpty(aPre) && !string.IsNullOrEmpty(bPre)) return 1;
            if (!string.IsNullOrEmpty(aPre) && string.IsNullOrEmpty(bPre)) return -1;
            return string.Compare(aPre, bPre, StringComparison.OrdinalIgnoreCase);
        }

        public static string DetectCurrentVersion()
        {
            try
            {
                PackageInfo pkg = PackageInfo.FindForAssembly(typeof(StellarUpdateService).Assembly);
                if (pkg != null && !string.IsNullOrWhiteSpace(pkg.version))
                {
                    return NormalizeVersion(pkg.version);
                }
            }
            catch
            {
                // Ignore early probe errors.
            }

            string frameworkRoot = StellarFrameworkPathUtility.GetFrameworkRootAbsolutePath();
            string packageJsonPath = Path.Combine(frameworkRoot, "package.json");
            if (TryReadJsonStringField(packageJsonPath, "version", out string pkgVer))
            {
                return NormalizeVersion(pkgVer);
            }

            string releaseCatalogPath = Path.Combine(frameworkRoot, "KitCatalog", "RepositoryReleaseCatalog.json");
            if (TryReadJsonStringField(releaseCatalogPath, "releaseVersion", out string catalogVer))
            {
                return NormalizeVersion(catalogVer);
            }

            return FallbackVersion;
        }

        public static FrameworkInstallKind DetectInstallKind()
        {
            string projectRoot = StellarFrameworkPathUtility.GetProjectRoot();
            string publisherScript = Path.Combine(projectRoot, "Tools", "RepositoryPublisher", "publish_repositories.py");
            if (File.Exists(publisherScript))
            {
                return FrameworkInstallKind.DevSource;
            }

            string manifestPath = Path.Combine(projectRoot, "Packages", "manifest.json");
            if (File.Exists(manifestPath))
            {
                try
                {
                    string manifestText = File.ReadAllText(manifestPath);
                    Match match = Regex.Match(
                        manifestText,
                        "\"com\\.starrdream\\.stellarframework\"\\s*:\\s*\"([^\"]+)\"",
                        RegexOptions.IgnoreCase);
                    if (match.Success)
                    {
                        string spec = match.Groups[1].Value;
                        if (spec.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                            spec.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                            spec.StartsWith("git", StringComparison.OrdinalIgnoreCase) ||
                            spec.IndexOf(".git", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            return FrameworkInstallKind.UpmGit;
                        }

                        return FrameworkInstallKind.LocalSource;
                    }
                }
                catch
                {
                    // Ignore manifest read issues.
                }
            }

            if (Directory.Exists(Path.Combine(projectRoot, "Assets", "StellarFramework")))
            {
                return FrameworkInstallKind.LocalSource;
            }

            return FrameworkInstallKind.Unknown;
        }

        private static void EnsureCacheLoaded()
        {
            if (_cacheLoaded)
            {
                return;
            }

            _cacheLoaded = true;
            string cachedVer = EditorPrefs.GetString(PrefCachedVersion, string.Empty);
            if (string.IsNullOrWhiteSpace(cachedVer))
            {
                return;
            }

            _latestRelease = new FrameworkReleaseInfo
            {
                TagName = EditorPrefs.GetString(PrefCachedTag, "v" + cachedVer),
                Version = cachedVer,
                ReleaseName = EditorPrefs.GetString(PrefCachedName, "v" + cachedVer),
                ReleaseUrl = EditorPrefs.GetString(PrefCachedUrl, ReleasesPageUrl),
                PublishedAt = EditorPrefs.GetString(PrefCachedPublishedAt, string.Empty)
            };
        }

        private static void SaveCache(FrameworkReleaseInfo info)
        {
            EditorPrefs.SetString(PrefCachedTag, info.TagName ?? string.Empty);
            EditorPrefs.SetString(PrefCachedVersion, info.Version ?? string.Empty);
            EditorPrefs.SetString(PrefCachedName, info.ReleaseName ?? string.Empty);
            EditorPrefs.SetString(PrefCachedUrl, info.ReleaseUrl ?? ReleasesPageUrl);
            EditorPrefs.SetString(PrefCachedPublishedAt, info.PublishedAt ?? string.Empty);
        }

        private static bool TryReadJsonStringField(string filePath, string key, out string value)
        {
            value = string.Empty;
            if (!File.Exists(filePath))
            {
                return false;
            }

            try
            {
                string text = File.ReadAllText(filePath);
                Match match = Regex.Match(text, $"\"{Regex.Escape(key)}\"\\s*:\\s*\"([^\"]+)\"");
                if (match.Success)
                {
                    value = match.Groups[1].Value;
                    return !string.IsNullOrWhiteSpace(value);
                }
            }
            catch
            {
                // Ignore read issues.
            }

            return false;
        }

        private static string GetString(System.Collections.Generic.Dictionary<string, object> dict, string key)
        {
            if (dict != null && dict.TryGetValue(key, out object val) && val != null)
            {
                return val.ToString();
            }

            return string.Empty;
        }

        private static void SplitPreRelease(string version, out string core, out string pre)
        {
            int dash = version.IndexOf('-');
            if (dash < 0)
            {
                core = version;
                pre = string.Empty;
                return;
            }

            core = version.Substring(0, dash);
            pre = version.Substring(dash + 1);
        }

        private static int[] ParseNumericSegments(string core)
        {
            if (string.IsNullOrWhiteSpace(core))
            {
                return new[] { 0 };
            }

            string[] parts = core.Split('.');
            int[] result = new int[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                int.TryParse(parts[i], out result[i]);
            }

            return result;
        }
    }
}

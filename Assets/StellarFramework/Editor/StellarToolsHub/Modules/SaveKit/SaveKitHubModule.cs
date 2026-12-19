#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using StellarFramework;
using UnityEditor;
using UnityEngine;

namespace StellarFramework.Editor.SaveKitTools
{
    [StellarTool("SaveKit 存档中心", "框架核心", 6,
        RequiredAssemblyNames = new[] { "StellarFramework.SaveKit.Core" })]
    public sealed class SaveKitHubModule : ToolModule
    {
        private enum Tab { Slots, Inspector, Migration, Profiler, Diagnostics }

        private Tab _tab;
        private Vector2 _scroll;
        private string _externalPath = string.Empty;
        private string _importSlot = "imported";
        private string _message = string.Empty;
        private SaveSnapshot _snapshot;
        private SaveSlotInfo[] _slots = Array.Empty<SaveSlotInfo>();
        private SaveSectionEntry _previewEntry;
        private string _previewSourcePath;
        private bool _hexPreview;
        private long _hexOffset;
        private string _hexJumpOffset = "0";

        private const int DefaultMaxPreviewBytes = 64 * 1024;
        private const int DefaultHexPageBytes = 256;

        private int PreviewLimit => SaveKit.Options == null ? DefaultMaxPreviewBytes : SaveKit.Options.MaxPreviewBytes;
        private int HexPageSize => SaveKit.Options == null ? DefaultHexPageBytes : SaveKit.Options.MaxHexPageBytes;

        public override string Icon => "d_SaveAs";
        public override string Description => L(
            "安全查看、验证和恢复 SaveKit 存档；外部存档默认只读，不会直接修改玩家原文件。",
            "Safely inspect, validate, and restore SaveKit saves; external saves open read-only without modifying the original player file.");

        public override void OnEnable()
        {
            if (!SaveKit.IsInitialized) SaveKit.Initialize();
            RefreshSlots();
        }

        public override void OnGUI()
        {
            DrawHeader();
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            switch (_tab)
            {
                case Tab.Slots: DrawSlots(); break;
                case Tab.Inspector: DrawInspector(); break;
                case Tab.Migration: DrawMigration(); break;
                case Tab.Profiler: DrawProfiler(); break;
                case Tab.Diagnostics: DrawDiagnostics(); break;
            }
            EditorGUILayout.EndScrollView();
        }

        private void DrawHeader()
        {
            using (new GUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                _tab = (Tab)GUILayout.Toolbar((int)_tab,
                    new[]
                    {
                        L("存档槽位", "Slots"),
                        L("检查器", "Inspector"),
                        L("迁移", "Migration"),
                        L("性能分析", "Profiler"),
                        L("诊断", "Diagnostics")
                    }, EditorStyles.toolbarButton);
                if (GUILayout.Button(L("刷新", "Refresh"), EditorStyles.toolbarButton, GUILayout.Width(64))) RefreshSlots();
            }

            EditorGUILayout.HelpBox(
                L("Open External Save 只读解析外部文件；Import Copy 会创建测试副本。所有外部文件均受大小、Section 数量和容器校验限制。",
                    "Open External Save parses external files read-only; Import Copy creates a test copy. All external files are validated for size, section count, and container integrity."),
                MessageType.Info);
            if (!string.IsNullOrEmpty(_message)) EditorGUILayout.HelpBox(_message, MessageType.None);
        }

        private void DrawSlots()
        {
            Section(L("本地存档", "Local Saves"));
            if (_slots.Length == 0)
            {
                EditorGUILayout.HelpBox(L("当前没有可用的 .sav 文件。", "No .sav files available."), MessageType.Info);
            }
            else
            {
                foreach (SaveSlotInfo slot in _slots)
                {
                    using (new GUILayout.VerticalScope(EditorStyles.helpBox))
                    {
                        string slotName = slot.Metadata == null ? L("未知 Slot", "Unknown Slot") : slot.Metadata.SlotId.Value;
                        EditorGUILayout.LabelField(slotName, EditorStyles.boldLabel);
                        EditorGUILayout.LabelField(L("修订版本", "Revision"), slot.Metadata == null ? "-" : slot.Metadata.Revision.ToString());
                        EditorGUILayout.LabelField(L("大小", "Size"), FormatBytes(slot.FileSizeBytes));
                        EditorGUILayout.LabelField(L("健康度", "Health"), slot.IsHealthy ? L("健康", "Healthy") : slot.HealthMessage ?? L("无效", "Invalid"));
                        EditorGUILayout.LabelField(L("备份", "Backup"), slot.HasBackup ? L("可用", "Available") : L("无", "None"));
                        using (new GUILayout.HorizontalScope())
                        {
                            if (GUILayout.Button(L("检查", "Inspect"), GUILayout.Height(24))) OpenSlot(slotName);
                            if (GUILayout.Button(L("加载并恢复", "Load & Restore"), GUILayout.Height(24))) LoadSlot(slotName);
                            if (slot.HasBackup && GUILayout.Button(L("恢复备份", "Restore Backup"), GUILayout.Height(24))) RestoreBackup(slotName);
                            if (GUILayout.Button(L("删除", "Delete"), GUILayout.Height(24)) &&
                                EditorUtility.DisplayDialog(
                                    L("删除存档", "Delete Save"),
                                    L("确定删除 {0} 的 current、backup 和 tmp 吗？", "Delete current, backup, and tmp files for {0}?", slotName),
                                    L("删除", "Delete"),
                                    L("取消", "Cancel")))
                            {
                                SaveResult result = SaveKit.DeleteAsync(slotName).GetAwaiter().GetResult();
                                _message = result.IsSuccess ? L("存档已删除。", "Save deleted.") : result.ErrorMessage;
                                RefreshSlots();
                            }
                        }
                    }
                }
            }

            Section(L("外部存档", "External Save"));
            using (new GUILayout.HorizontalScope())
            {
                _externalPath = EditorGUILayout.TextField(L("文件", "File"), _externalPath);
                if (GUILayout.Button(L("选择", "Browse"), GUILayout.Width(64)))
                {
                    string selected = EditorUtility.OpenFilePanel(L("打开外部存档", "Open External Save"), string.Empty, "sav");
                    if (!string.IsNullOrEmpty(selected)) _externalPath = selected;
                }
                if (GUILayout.Button(L("只读打开", "Open Read-Only"), GUILayout.Width(108))) OpenExternal();
            }
            using (new GUILayout.HorizontalScope())
            {
                _importSlot = EditorGUILayout.TextField(L("导入副本 Slot", "Import Copy Slot"), _importSlot);
                if (GUILayout.Button(L("导入副本", "Import Copy"), GUILayout.Width(100))) ImportCopy();
            }
        }

        private void DrawInspector()
        {
            Section(L("只读检查器", "Read-Only Inspector"));
            if (_snapshot == null)
            {
                EditorGUILayout.HelpBox(L("请先在 Slots 页面打开本地或外部存档。", "Open a local or external save from the Slots tab first."), MessageType.Info);
                return;
            }

            SaveMetadata metadata = _snapshot.Metadata;
            EditorGUILayout.LabelField(L("槽位", "Slot"), metadata.SlotId.Value);
            EditorGUILayout.LabelField(L("容器版本", "Container"), metadata.ContainerVersion.ToString());
            EditorGUILayout.LabelField(L("修订版本", "Revision"), metadata.Revision.ToString());
            EditorGUILayout.LabelField(L("应用版本", "Application"), metadata.ApplicationVersion);
            EditorGUILayout.LabelField(L("创建时间", "Created"), metadata.CreatedUtc.ToString("u"));
            EditorGUILayout.LabelField(L("更新时间", "Updated"), metadata.UpdatedUtc.ToString("u"));
            EditorGUILayout.LabelField(L("分段数量", "Sections"), _snapshot.Sections.Count.ToString());
            foreach (SaveSectionEntry entry in _snapshot.Sections)
            {
                using (new GUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField(entry.Descriptor.Id.Value, EditorStyles.boldLabel);
                    EditorGUILayout.LabelField(L("Schema 版本", "Schema"), entry.Descriptor.SchemaVersion.ToString());
                    EditorGUILayout.LabelField(L("序列化器", "Serializer"), entry.Descriptor.SerializerId);
                    EditorGUILayout.LabelField(L("负载大小", "Payload"), FormatBytes(entry.Descriptor.PayloadLength));
                    EditorGUILayout.LabelField(L("校验和", "Checksum"), entry.Descriptor.Checksum.ToString("X16"));
                    using (new GUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button(L("原始预览", "Raw Preview"), GUILayout.Width(105))) ShowRawPreview(entry);
                        if (GUILayout.Button(L("十六进制预览", "Hex Preview"), GUILayout.Width(105))) ShowHexPreview(entry, 0);
                    }
                }
            }

            DrawPayloadPreview();
        }

        private void DrawMigration()
        {
            Section(L("迁移", "Migration"));
            if (_snapshot == null)
            {
                EditorGUILayout.HelpBox(L("请先打开存档。", "Open a save file first."), MessageType.Info);
                return;
            }

            EditorGUILayout.HelpBox(
                L("此页面展示版本/类型链。Dry Run 只读取、校验、反序列化、迁移和验证，不执行 Restore、不写回 Save。",
                    "Displays the schema version/type chain. Dry Run only reads, validates, deserializes, migrates, and verifies without restoring or writing back."),
                MessageType.Info);
            if (GUILayout.Button(L("运行迁移 Dry Run", "Run Migration Dry Run"), GUILayout.Height(26))) RunMigrationDryRun();
            foreach (SaveSectionEntry entry in _snapshot.Sections)
            {
                string current = L("不可用", "Unavailable");
                if (SaveKit.TryGetSection(entry.Descriptor.Id, out ISaveSection section))
                {
                    current = section.SchemaVersion.ToString();
                    EditorGUILayout.LabelField(entry.Descriptor.Id.Value,
                        L("已存储 {0} ({1})  ->  当前 {2} ({3})",
                            "Stored {0} ({1})  ->  Current {2} ({3})",
                            entry.Descriptor.SchemaVersion,
                            GetStoredTypeLabel(entry, section),
                            current,
                            section.DataType.FullName));
                    if (entry.Descriptor.SchemaVersion < section.SchemaVersion)
                    {
                        if (SaveKit.TryBuildMigrationChain(entry.Descriptor.Id, entry.Descriptor.SchemaVersion,
                            section.SchemaVersion, out IReadOnlyList<ISaveMigration> chain, out string error))
                        {
                            foreach (ISaveMigration migration in chain)
                            {
                                EditorGUILayout.LabelField(L("  迁移步骤", "  Migration"),
                                    $"{migration.FromVersion} -> {migration.ToVersion}: {migration.FromType.FullName} -> {migration.ToType.FullName}");
                            }
                        }
                        else
                        {
                            EditorGUILayout.HelpBox(L("迁移图不可用: {0}", "Migration Graph Unavailable: {0}", error), MessageType.Warning);
                        }
                    }
                }
                else
                {
                    EditorGUILayout.LabelField(entry.Descriptor.Id.Value,
                        L("已存储 {0} -> 当前 Schema: 不可用 / 迁移图: 不可用",
                            "Stored {0} -> Current Schema: Unavailable / Migration Graph: Unavailable",
                            entry.Descriptor.SchemaVersion));
                }
            }
        }

        private void DrawProfiler()
        {
            Section(L("最近一次操作", "Last Operation"));
            SaveOperationDiagnostics diagnostics = SaveKit.GetDiagnostics();
            if (diagnostics == null)
            {
                EditorGUILayout.HelpBox(L("尚未执行 SaveKit 操作。", "No SaveKit operation has been executed yet."), MessageType.Info);
                return;
            }

            EditorGUILayout.LabelField(L("操作类型", "Operation"), diagnostics.Operation);
            EditorGUILayout.LabelField(L("槽位", "Slot"), diagnostics.SlotId.Value);
            EditorGUILayout.LabelField(L("捕获耗时", "Capture"), FormatMs(diagnostics.CaptureDurationMs));
            EditorGUILayout.LabelField(L("序列化耗时", "Serialize"), FormatMs(diagnostics.SerializeDurationMs));
            EditorGUILayout.LabelField(L("校验耗时", "Checksum"), FormatMs(diagnostics.ChecksumDurationMs));
            EditorGUILayout.LabelField(L("IO 耗时", "IO"), FormatMs(diagnostics.IoDurationMs));
            EditorGUILayout.LabelField(L("提交耗时", "Commit"), FormatMs(diagnostics.CommitDurationMs));
            EditorGUILayout.LabelField(L("总耗时", "Total"), FormatMs(diagnostics.TotalDurationMs));
            EditorGUILayout.LabelField(L("原始 / 最终大小", "Raw / Final"), $"{FormatBytes(diagnostics.RawBytes)} / {FormatBytes(diagnostics.FinalBytes)}");
            EditorGUILayout.LabelField(L("迁移次数", "Migrations"), diagnostics.MigrationCount.ToString());
            if (diagnostics.Sections.Count > 0)
            {
                Section(L("Section 详情", "Section Details"));
                foreach (SaveSectionDiagnostics section in diagnostics.Sections)
                {
                    EditorGUILayout.LabelField(section.SectionId.Value,
                        L("已存储 {0} -> 当前 {1}", "Stored {0} -> Current {1}", section.StoredSchemaVersion, section.CurrentSchemaVersion));
                    EditorGUILayout.LabelField(L("  序列化器 / 类型", "  Serializer / Type"),
                        $"{section.SerializerId ?? "-"} / {section.StoredType ?? "-"} -> {section.CurrentType ?? "-"}");
                    EditorGUILayout.LabelField(L("  负载 / 迁移步数", "  Payload / Migration"),
                        $"{FormatBytes(section.PayloadBytes)} / {section.MigrationSteps}");
                }
            }
        }

        private void DrawDiagnostics()
        {
            Section(L("运行时诊断", "Runtime Diagnostics"));
            SaveKitOptions options = SaveKit.Options;
            EditorGUILayout.LabelField(L("已初始化", "Initialized"), SaveKit.IsInitialized ? L("是", "Yes") : L("否", "No"));
            EditorGUILayout.LabelField(L("存储后端", "Storage"), SaveKit.Storage == null ? "-" : SaveKit.Storage.Description);
            EditorGUILayout.LabelField(L("默认序列化器", "Default Serializer"), SaveKit.DefaultSerializerId);
            EditorGUILayout.LabelField(L("容器版本", "Container Version"), SaveKitOptions.CurrentContainerVersion.ToString());
            EditorGUILayout.LabelField(L("最大 Section 数", "Max Section Count"), options == null ? "-" : options.MaxSectionCount.ToString());
            EditorGUILayout.LabelField(L("最大负载", "Max Payload"), options == null ? "-" : FormatBytes(options.MaxPayloadBytes));
            EditorGUILayout.LabelField(L("预览上限", "Preview Limit"), options == null ? "-" : FormatBytes(options.MaxPreviewBytes));
            EditorGUILayout.LabelField(L("Hex 页大小", "Hex Page"), options == null ? "-" : L("{0} 字节", "{0} bytes", options.MaxHexPageBytes));
            SaveOperationDiagnostics diagnostics = SaveKit.GetDiagnostics();
            if (diagnostics != null && diagnostics.LastError != SaveErrorCode.None)
            {
                EditorGUILayout.HelpBox(BuildErrorDetails(diagnostics), MessageType.Warning);
                if (GUILayout.Button(L("复制详情", "Copy Details"))) EditorGUIUtility.systemCopyBuffer = BuildErrorDetails(diagnostics);
            }
        }

        private void RefreshSlots()
        {
            try
            {
                _slots = SaveKit.GetSlotsAsync().GetAwaiter().GetResult().ToArray();
                _message = L("已扫描 {0} 个 Slot。", "Scanned {0} slot(s).", _slots.Length);
            }
            catch (Exception exception) { _message = exception.Message; }
        }

        private void OpenSlot(string slotName)
        {
            try
            {
                ISaveStorage storage = SaveKit.Storage;
                if (storage == null) { _message = L("SaveKit Storage 尚未初始化。", "SaveKit Storage is not initialized."); return; }
                using (Stream stream = storage.OpenReadAsync(SaveSlotId.From(slotName), SaveStorageFileKind.Current, CancellationToken.None).GetAwaiter().GetResult())
                {
                    if (!SaveContainerReader.TryRead(stream, SaveKit.Options, out _snapshot, out SaveErrorCode code, out string message))
                    {
                        _snapshot = null;
                        _message = $"{code}: {message}";
                    }
                    else _message = L("已只读打开本地存档。", "Opened local save in read-only mode.");
                }
                _previewSourcePath = storage.GetFilePath(SaveSlotId.From(slotName), SaveStorageFileKind.Current);
                _tab = Tab.Inspector;
            }
            catch (Exception exception) { _message = exception.Message; }
        }

        private void LoadSlot(string slotName)
        {
            SaveResult result = SaveKit.LoadAsync(slotName).GetAwaiter().GetResult();
            _message = result.IsSuccess ? L("存档加载成功。", "Save loaded successfully.") : $"{result.ErrorCode}: {result.ErrorMessage}";
            RefreshSlots();
        }

        private void RestoreBackup(string slotName)
        {
            if (!EditorUtility.DisplayDialog(
                L("恢复备份", "Restore Backup"),
                L("将已验证的 Backup 恢复为 current，并保留 Backup。继续吗？", "Restore the verified backup as current while keeping the backup. Continue?"),
                L("恢复", "Restore"),
                L("取消", "Cancel"))) return;
            try
            {
                ISaveStorage storage = SaveKit.Storage;
                if (storage == null) { _message = L("SaveKit Storage 尚未初始化。", "SaveKit Storage is not initialized."); return; }
                storage.RestoreBackupAsync(SaveSlotId.From(slotName), CancellationToken.None).GetAwaiter().GetResult();
                _message = L("Backup 已恢复。", "Backup restored.");
                RefreshSlots();
            }
            catch (Exception exception) { _message = exception.Message; }
        }

        private void OpenExternal()
        {
            if (string.IsNullOrEmpty(_externalPath) || !File.Exists(_externalPath)) { _message = L("外部文件不存在。", "External file does not exist."); return; }
            try
            {
                using (var stream = new FileStream(_externalPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    if (!SaveContainerReader.TryRead(stream, SaveKit.Options, out _snapshot, out SaveErrorCode code, out string message))
                    {
                        _snapshot = null;
                        _message = $"{code}: {message}";
                    }
                    else _message = L("已只读打开外部存档，原文件未修改。", "Opened external save read-only; original file was not modified.");
                }
                _previewSourcePath = _externalPath;
                _tab = Tab.Inspector;
            }
            catch (Exception exception) { _message = exception.Message; }
        }

        private void RunMigrationDryRun()
        {
            try
            {
                SaveResult result = SaveKit.RunMigrationDryRunAsync(_snapshot).GetAwaiter().GetResult();
                _message = result.IsSuccess
                    ? L("Migration Dry Run 通过：未执行 Restore、未写回 Save。", "Migration Dry Run passed: no Restore executed and nothing written back.")
                    : BuildResultDetails(result);
                if (result.Diagnostics != null) _tab = Tab.Diagnostics;
            }
            catch (Exception exception) { _message = exception.Message; }
        }

        private void ShowRawPreview(SaveSectionEntry entry)
        {
            _previewEntry = entry;
            _hexPreview = false;
            _hexOffset = 0;
        }

        private void ShowHexPreview(SaveSectionEntry entry, long offset)
        {
            _previewEntry = entry;
            _hexPreview = true;
            long length = entry == null || entry.Descriptor == null ? 0 : entry.Descriptor.PayloadLength;
            _hexOffset = Math.Max(0L, Math.Min(offset, Math.Max(0L, length - 1L)));
            _hexOffset = (_hexOffset / HexPageSize) * HexPageSize;
        }

        private void DrawPayloadPreview()
        {
            if (_previewEntry == null || _previewEntry.Descriptor == null) return;
            Section(_hexPreview ? L("十六进制预览", "Hex Preview") : L("原始预览", "Raw Preview"));
            long fullLength = _previewEntry.Descriptor.PayloadLength;
            if (!_hexPreview)
            {
                byte[] previewPayload = ReadPreviewBytes(_previewEntry, 0, PreviewLimit);
                int textCount = previewPayload.Length;
                string text = Encoding.UTF8.GetString(previewPayload, 0, textCount);
                if (fullLength > textCount) text += "\n\n" + L("[预览已截断于 {0} / 完整大小 {1}]", "[Preview truncated at {0} / full {1}]", FormatBytes(PreviewLimit), FormatBytes(fullLength));
                EditorGUILayout.TextArea(text, GUILayout.MinHeight(160));
                return;
            }

            using (new GUILayout.HorizontalScope())
            {
                if (GUILayout.Button(L("上一页", "Previous"), GUILayout.Width(72))) ShowHexPreview(_previewEntry, _hexOffset - HexPageSize);
                if (GUILayout.Button(L("下一页", "Next"), GUILayout.Width(72))) ShowHexPreview(_previewEntry, _hexOffset + HexPageSize);
                _hexJumpOffset = EditorGUILayout.TextField(L("跳转偏移", "Jump Offset"), _hexJumpOffset);
                if (GUILayout.Button(L("跳转", "Jump"), GUILayout.Width(54)) && long.TryParse(_hexJumpOffset, out long jump)) ShowHexPreview(_previewEntry, jump);
            }

            int hexCount = (int)Math.Min(HexPageSize, Math.Max(0L, fullLength - _hexOffset));
            byte[] hexPayload = ReadPreviewBytes(_previewEntry, _hexOffset, hexCount);
            StringBuilder builder = new StringBuilder(Math.Max(64, hexCount * 4));
            for (int row = 0; row < hexCount; row += 16)
            {
                int rowCount = Math.Min(16, hexCount - row);
                builder.Append((_hexOffset + row).ToString("X8")).Append("  ");
                for (int i = 0; i < 16; i++)
                {
                    builder.Append(i < rowCount ? hexPayload[row + i].ToString("X2") : "  ").Append(' ');
                }
                builder.Append(" |");
                for (int i = 0; i < rowCount; i++)
                {
                    byte value = hexPayload[row + i];
                    builder.Append(value >= 32 && value <= 126 ? (char)value : '.');
                }
                builder.Append('|').AppendLine();
            }
            EditorGUILayout.TextArea(builder.ToString(), GUILayout.MinHeight(160));
            EditorGUILayout.LabelField(L("偏移 {0} - {1} / {2} 字节", "Offset {0} - {1} / {2} bytes", _hexOffset, _hexOffset + hexCount, fullLength));
        }

        private byte[] ReadPreviewBytes(SaveSectionEntry entry, long offset, int count)
        {
            if (count <= 0 || entry == null || entry.Descriptor == null || offset < 0 || offset >= entry.Descriptor.PayloadLength)
                return Array.Empty<byte>();
            int expected = (int)Math.Min((long)count, entry.Descriptor.PayloadLength - offset);
            if (!string.IsNullOrEmpty(_previewSourcePath) && File.Exists(_previewSourcePath))
            {
                using (var stream = new FileStream(_previewSourcePath, FileMode.Open, FileAccess.Read, FileShare.Read,
                    4096, FileOptions.SequentialScan))
                {
                    stream.Seek(entry.Descriptor.PayloadOffset + offset, SeekOrigin.Begin);
                    byte[] buffer = new byte[expected];
                    int read = 0;
                    while (read < buffer.Length)
                    {
                        int next = stream.Read(buffer, read, buffer.Length - read);
                        if (next <= 0) break;
                        read += next;
                    }
                    if (read == buffer.Length) return buffer;
                    Array.Resize(ref buffer, read);
                    return buffer;
                }
            }

            byte[] payload = entry.Payload ?? Array.Empty<byte>();
            if (offset >= payload.LongLength) return Array.Empty<byte>();
            int fallbackLength = Math.Min(expected, payload.Length - (int)offset);
            var fallback = new byte[fallbackLength];
            Buffer.BlockCopy(payload, (int)offset, fallback, 0, fallbackLength);
            return fallback;
        }

        private static string GetStoredTypeLabel(SaveSectionEntry entry, ISaveSection section)
        {
            if (entry.Descriptor.SchemaVersion == section.SchemaVersion) return section.DataType.FullName;
            return L("由 Migration Chain 决定", "Determined by Migration Chain");
        }

        private static string BuildResultDetails(SaveResult result)
        {
            if (result == null) return L("SaveKit 未返回结果。", "SaveKit returned no result.");
            return $"ErrorCode: {result.ErrorCode}\nSlot: {result.SlotId}\nMessage: {result.ErrorMessage}";
        }

        private static string BuildErrorDetails(SaveOperationDiagnostics diagnostics)
        {
            var builder = new StringBuilder();
            builder.AppendLine($"ErrorCode: {diagnostics.LastError}");
            builder.AppendLine($"Slot: {diagnostics.SlotId}");
            builder.AppendLine($"Message: {diagnostics.LastErrorMessage}");
            if (!string.IsNullOrEmpty(diagnostics.LastExceptionType)) builder.AppendLine($"Exception: {diagnostics.LastExceptionType}");
            foreach (SaveSectionDiagnostics section in diagnostics.Sections)
            {
                builder.AppendLine($"Section: {section.SectionId}");
                builder.AppendLine($"StoredVersion: {section.StoredSchemaVersion}");
                builder.AppendLine($"CurrentVersion: {section.CurrentSchemaVersion}");
                builder.AppendLine($"SerializerId: {section.SerializerId}");
            }
            return builder.ToString().TrimEnd();
        }

        private void ImportCopy()
        {
            if (string.IsNullOrEmpty(_externalPath) || !File.Exists(_externalPath)) { _message = L("请先选择外部存档。", "Please select an external save file first."); return; }
            if (!SaveSlotId.TryCreate(_importSlot, out SaveSlotId slot, out string error)) { _message = error; return; }
            try
            {
                var storage = SaveKit.Storage as FileSystemSaveStorage;
                if (storage == null)
                {
                    _message = L("Import Copy 目前只支持 FileSystemSaveStorage。", "Import Copy currently supports FileSystemSaveStorage only.");
                    return;
                }
                if (storage.ExistsAsync(slot, SaveStorageFileKind.Current, CancellationToken.None).GetAwaiter().GetResult())
                {
                    _message = L("目标 Slot 已存在，未覆盖。", "Target slot already exists; not overwritten.");
                    return;
                }

                using (var source = new FileStream(_externalPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    if (!SaveContainerReader.TryRead(source, SaveKit.Options, out SaveSnapshot ignored, out SaveErrorCode code, out string message))
                    {
                        _message = $"{code}: {message}";
                        return;
                    }
                }

                Directory.CreateDirectory(Path.GetDirectoryName(storage.GetFilePath(slot, SaveStorageFileKind.Current)));
                File.Copy(_externalPath, storage.GetFilePath(slot, SaveStorageFileKind.Current), false);
                _message = L("已导入为测试副本。", "Imported as test copy.");
                RefreshSlots();
            }
            catch (Exception exception) { _message = exception.Message; }
        }

        private static string FormatBytes(long value)
        {
            if (value < 1024) return value + " B";
            if (value < 1024 * 1024) return (value / 1024d).ToString("0.0") + " KB";
            return (value / (1024d * 1024d)).ToString("0.0") + " MB";
        }

        private static string FormatMs(double value) => value.ToString("0.###") + " ms";
    }
}
#endif

## Summary / 变更说明

<!-- Briefly describe what this PR changes and why. / 简要说明本次改动的内容与原因。 -->

> **Note / 注意**：`StarrDream/StellarFramework` 是由 [StellarFramework.Dev](https://github.com/StarrDream/StellarFramework.Dev) 自动生成的发布仓库。代码改动请优先向 `StellarFramework.Dev` 提交 PR。

## Related Issue / 关联 Issue

- Fixes #

## Checklist / 检查清单

- [ ] Keeps MSV read-only boundaries intact (`View` only reads `IReadOnlyModel`, `Service` owns mutations)
- [ ] Preserves `.asmdef` boundaries and optional package `defineConstraints` (zero compile errors on blank UPM projects)
- [ ] Includes matching Unity `.meta` files for any added/renamed assets
- [ ] Verified in Unity Editor (compile + relevant EditMode / PlayMode tests)

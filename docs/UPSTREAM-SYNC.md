# 上游同步与二次开发隔离指南（SafeCode → Everlong）

本文档记录 **Everlong** 作为开源项目 `Muchuaner/safe-code`（SafeCode）二次开发版本的远程隔离配置、分支策略、上游更新评估与同步流程，以及同步历史记录。

## 1. 仓库与远程配置

| Remote | 地址 | 用途 | 推送权限 |
| --- | --- | --- | --- |
| `origin` | `https://github.com/allwaysonline114/Everlong.git` | 自有二开主仓库（Everlong） | 允许推送 |
| `upstream` | `https://github.com/Muchuaner/safe-code.git` | 开源上游参考仓库（SafeCode） | 只读（`pushurl = DISABLED`，防止误推） |

## 2. 分支与同步锚点

- `main`：自有稳定发布分支（未经确认不直接合入开发改动或发布版本）。
- `develop`：自有日常二次开发集成分支。
- `feature/<主题>` / `fix/<主题>`：从 `develop` 切出，完成验证后合回 `develop`。
- **锚点标签**：
  - `upstream-base`：标记初始分叉点（`5e97d51`，SafeCode `0.4.28` 基线）。
  - `upstream-sync/YYYY-MM-DD`：后续每次完成上游更新评估或合入后新增，作为下一次比对的起点。

## 3. 上游更新同步与商议流程

发现 `Muchuaner/safe-code` 有新提交或新版本时，按以下步骤执行：

1. **拉取上游更新（不自动合并）**
   ```bash
   git fetch upstream --tags
   ```
2. **查看自上次锚点以来的上游变更**
   ```bash
   git log <上次锚点>..upstream/main --oneline
   ```
3. **分类评估与商议**
   - 将上游提交按类别整理：核心部署 / 网关 / 隧道 / 平台修复、新功能、可能与 Everlong 定制界面或去第三方化策略冲突的改动。
   - 双方商议确认本次需要合入的提交或功能范围。
4. **移植选定改动并做回归验证**
   - 在 `develop`（或临时分支 `sync/upstream-YYYY-MM-DD`）上使用 `git cherry-pick <commit>` 或手工适配移植已确认的改动。
   - 注意排查是否重新引入了已移除的第三方外连、反馈上报或无关品牌链接。
   - 移植完成后运行项目构建与测试脚本验证。
5. **更新锚点标签与记录**
   ```bash
   git tag -a upstream-sync/YYYY-MM-DD <upstream-commit> -m "Sync upstream updates up to <upstream-commit>"
   ```
   并在下方「同步记录」表中追加一行记录。

## 4. 二开防冲突建议

- 将品牌名称（Everlong）、主题样式、自定义 3D/科技感前端组件与底层后端/系统部署脚本尽量解耦，降低后续同步上游功能修复时的冲突成本。
- 所有外连第三方接口（如自动更新、反馈、推荐链接等）必须经过显式审查后才允许接入。

## 5. 同步记录

| 日期 | 上游基线 / 锚点 | 说明 | 状态 |
| --- | --- | --- | --- |
| 2026-11-30 | `5e97d51` (`upstream-base`) | 基于 `Muchuaner/safe-code` `main`（`Prepare SafeCode 0.4.28`）建立 Everlong 二开隔离基线 | 初始化完成 |

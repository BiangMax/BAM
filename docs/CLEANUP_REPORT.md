# 项目文件夹清理报告

**2026-12-03。所有者授权执行。** 项目文件夹从 7,817 MB（7.63 GB）降至 172 MB，释放约 7.65 GB（98%）。本次只删除 Git 忽略的本地产物与缓存，未改动任何受版本控制的文件。所有操作可追溯；小文件另有项目外备份。本文供后续接手查询「删了什么、为什么能删、怎么恢复」。

## 背景与决策依据

所有者反馈「简易小工具不应占用 7.63 GB」，要求先分析、后决定。分析分两轮，第二轮独立复核。

| 检查项 | 结果 |
|---|---|
| 体积构成 | `.local` 4,384 MB、`.cache` 243 MB、`artifacts` 3,131 MB，三者合计占 99.5%；源码 `src` 30 MB、`tests` 28 MB、`.git` 1.4 MB、文档与脚本不足 1 MB |
| Git 追踪状态 | 133 个追踪文件，**无一**落在 `.local` / `artifacts` / `.cache` / `bin` / `obj`；`git check-ignore -v` 逐条确认这些目录被 [`.gitignore`](../.gitignore) 忽略 |
| Git 历史 | 35 次提交，历史中最大文件对象仅 68 KB（源码 `ProgramMonitorTests.cs`），从未提交过构建产物或发布包 |
| 版本标签 | `v0.1.0-alpha.1`、`v0.1.0-alpha.2`、`v0.1.0`、`phase-1-complete`、`phase-2-complete`、`phase-3-complete` 六个标签完整可达，旧版本源码可检出重建 |
| 配置位置 | 代码确认 BAM 运行时配置在 `%LocalAppData%\BAM`，不在项目内；`docs/PHASE0_REPORT.md` 明确真实环境清单只存被忽略的 `.local/installations.json` |
| 文档依赖 | `docs/PHASE1_REPORT.md`、`docs/PHASE2_REPORT.md`、`docs/PHASE3_REPORT.md`、`docs/plans/MVP.md` 多处引用 `artifacts/publish/`、`artifacts/screenshots/`、`artifacts/test-results/` 作为验收证据，这些目录予以保留 |

结论：大体积项均为可再生的本地产物；少数不可再生的小文件单独备份后保留。所有者确认「可以删的最终清单」后执行。

## 删除清单

按批次执行，共 115 个目标，零失败，合计释放约 7,743 MB（含批次间计数差异，实际净减 7,645 MB）。

### 批次 1：`.local` 与 `artifacts` 及 `.cache`（107 项，释放 7,373 MB）

| 类别 | 代表路径 | 体积 | 性质与恢复方式 |
|---|---|---|---|
| 构建与解包快照（8 项） | `.local/alpha2-preflight-*`、`.local/prepush-package-*`、`.local/single-file-native-probe`、`single-file-probe`、`alpha-release-build`、`alpha2-extract-*`（2 份）、`alpha2-native-test-*` | 合计约 3,224 MB | 编译、单文件探针与解包验证输出。可从源码重新构建，命令见 `docs/plans/MVP.md` |
| 依赖与下载缓存（3 项） | `.local/packages`、`http-cache`、`dotnet-cli` | 771 MB | 项目内的旧 NuGet 包与 CLI 缓存，联网后可还原。**全局缓存 `%USERPROFILE%\.nuget\packages` 不属于此列，任何时候都不要删**，见[交接注意事项](#交接注意事项)第 6 条 |
| 其他构建与验证目录 | `.local/verify`、`verify-public-alpha-*`、`monitor-freshness-build`、`alpha2-verified-build-*`、`alpha2-validation`、`emulator-monitor-build`、`dashboard-build`、`layout-build`、`ci-*`、`upgrade-alpha-source-*`、`vstest`、`emulator-ui-profile-*`、`release-upgrade-*`、`applied-monitoring-resume-*`、`phase0-empty-sandbox-git` | 约 300 MB | 一次性验证与编译输出 |
| 夹具目录（约 90 项） | `.local/phase3-desktop-*`、`paired-fixture-*`、`fixture-*`、`three-emulator-fixture-*`、`monitoring-tray-*` | 约 5 MB | 自有进程夹具的输出与日志 |
| 旧发布包（6 项） | `artifacts/BAM-alpha.1-package`、`alpha-packaging-check-*`、`release-0.1.0-*`、`BAM-alpha.2-package`、`BAM-alpha.2-native-package`、`stable-binary-*` | 合计约 2,906 MB | 含各版本 zip、构建与 publish 目录。对应源码标签完整，可按需重建 |
| 旧发布输出 | `artifacts/publish`、`artifacts/phase2-final-*` | 57 MB | 历史验收产物；最新可执行文件改由源码构建产出 |
| 缓存目录 | `.cache/`（`dotnet`、`wpfui`、`local-nuget`） | 243 MB | 完全可重建 |

### 批次 2：编译输出（8 项，释放 56 MB）

`src/**/bin`、`src/**/obj`、`tests/**/bin`、`tests/**/obj`，共 8 个目录。删除后需要重新执行 `dotnet restore` 与 `dotnet build` 才能生成可执行文件。

## 保留清单

| 路径 | 清理后体积 | 保留原因 |
|---|---|---|
| `.local/` 顶层文件（27 项） | 1.03 MB | `installations.json`、`live-emulator-*.json`、`BAM-installations-before-monitoring-*.json`、`BBchannel-UIsettings-before-tray-*.json`、`Verify-*.ps1`、`Test-*.ps1`、`reviews/`、`dashboard-*.png`、`release-actions.html`、`post-alpha2-tray-smoke.log` 等。真实环境与验收一手记录，Git 未追踪，属唯一副本 |
| `artifacts/screenshots/`、`test-results/` | 约 3 MB | [Phase 2 报告](PHASE2_REPORT.md)与 [Phase 3 报告](PHASE3_REPORT.md)引用的截图与测试结果 |
| `artifacts/phase-3/` | 23 KB | Phase 3 的验收记录，文档直接引用 |
| `src/`、`tests/`（除 bin/obj） | 0.67 MB | 全部源码与 `packages.lock.json` |
| `.git/` | 1.38 MB | 35 次提交与 6 个标签，历史不可再生 |
| `docs/`、`scripts/`、`poc/`、`README.md`、`AGENTS.md`、`BAM.slnx`、`global.json`、`Directory.Build.props`、`Directory.Packages.props`、`.editorconfig`、`.gitignore`、`LICENSE`、`.workbuddy/` | 不足 1 MB | 项目定义、文档、脚本与工作记忆 |

## 备份与恢复

删除前把 `.local` 下 769 个可能唯一的 `<1 MB` 小文件（12.28 MB）复制到项目文件夹外：

```
C:\Codex_Workspace\Windows-Application-Dev\.bam-cleanup-backup\unique-files\
```

备份保持 `.local` 内的相对路径，包含 `post-alpha2-ui/*.png` 等已被清理目录内的截图。需要恢复时把对应文件复制回 `BAM/.local/` 同名路径即可。

**该备份已于 2026-12-03 14:47 经所有者确认删除**（769 个文件、14 MB）。删除前抽查内容为第三方许可文本、旧 dashboard 截图与测试输出。此后 `.local` 的现有文件是唯一副本，不要再当缓存清理。

大体积产物无备份，按以下方式重建：

```powershell
dotnet restore BAM.slnx --locked-mode
dotnet build BAM.slnx -c Release --no-restore
dotnet test BAM.slnx -c Release --no-build --no-restore
```

历史版本用对应标签检出，例如 `git checkout v0.1.0-alpha.2`；发布命令见 `docs/PHASE1_REPORT.md`、`docs/PHASE2_REPORT.md`、`docs/PHASE3_REPORT.md`。

## 清理后复核

| 项目 | 结果 |
|---|---|
| 总体积 | 171.88 MB（清理前 7,817.23 MB） |
| `git status --short` | 空，工作区干净 |
| 追踪文件 | 133 个，数量与清理前一致 |
| 核心文件 | `BAM.slnx`、`global.json`、`Directory.Build.props`、`Directory.Packages.props`、`README.md`、`AGENTS.md`、`.gitignore`、`.editorconfig`、`LICENSE`、桌面项目文件、测试源码、Phase 3 报告、`scripts/Test-Desktop.ps1`、`.workbuddy/memory/MEMORY.md` 逐一确认存在 |
| 版本标签 | 6 个标签全部可达 |
| 删除操作 | 115 个目标，0 失败，3 项在复核时确认已随其他目录一并删除 |

## 交接注意事项

1. **首次还原需要联网。** `.local/packages` 与 `.cache` 已清除，`dotnet restore --locked-mode` 需重新从 NuGet 拉取依赖；`packages.lock.json` 未改动，版本仍锁定。
2. **可执行文件需重建。** 当前 `src/BAM.Desktop/bin/Release/net10.0-windows/win-x64/BAM.exe` 不存在。构建前确认所有者没有正在运行的 BAM 实例占用输出目录；若有实例，可用 `--artifacts-path .local/verify` 避开。
3. **文档中的历史路径。** `docs/` 报告仍按当时情况引用 `artifacts/publish/win-x64/` 等路径。截图与测试结果仍在，但 `publish` 目录已被清理；这些引用是历史验收记录，不代表当前磁盘状态。
4. **不要删除 `.local` 剩余文件。** 其中 `installations.json` 和现场 JSON 是真实环境清单，删后无法从 Git 恢复。
5. **备份目录在项目外。** 交接时不要把 `.bam-cleanup-backup` 当成项目产物，也不要误认为它已纳入版本控制。
6. **不要删 NuGet 全局包缓存。** 路径是 `%USERPROFILE%\.nuget\packages`（本机约 489 MB），**不在项目文件夹内**，Git 也不管理它。里面是已下载的 .NET 运行时包和依赖（`microsoft.netcore.app.runtime.win-x64`、`microsoft.windowsdesktop.app.runtime.win-x64`、`microsoft.aspnetcore.app.runtime.win-x64` 等）。删掉它，下次 `dotnet restore` 和便携打包就要重新下载数百 MB 运行时：打包从约 25 秒变成数分钟，网络差时还会直接失败。清理范围只限项目内的 `.local`、`artifacts`、`bin`、`obj`、`.cache`。
7. **项目内的打包脚手架可以随时删。** `Publish-Portable.ps1` 要求输出目录必须不存在（脚本第 16 行），所以上次留下的 `.local/release-*` 既不能复用、也不会让下次更快，只会白占几百 MB。真正的耗时在还原、编译和压缩，其中还原依赖上一条的全局缓存。日常验证用 `dotnet build` 即可，不必打包。

## 2026-12-03 后续删除

同日 14:51，所有者确认后删除 `artifacts/public-0.1.0-*` 与 `artifacts/alpha2-public-*`（两个已发布 ZIP，共 166 MB）和两个空目录残留。评估依据：

- 两个 ZIP 都是 GitHub Release 的公开资产（[v0.1.0-alpha.2](https://github.com/BiangMax/BAM/releases/tag/v0.1.0-alpha.2)、[v0.1.0](https://github.com/BiangMax/BAM/releases/tag/v0.1.0)），随时可重新下载；
- 对应源码标签 `516dff2`、`4f89478` 完整可达，可从源码重建；
- SHA-256 已写入[实施与验证记录](plans/MVP.md#010-发布准备)（`caf9f837…`、`51432c1a…`），删包不影响校验依据；本机副本的唯一作用是离线核对。

保留 `artifacts/screenshots/`、`test-results/`、`phase-3/`，它们是报告引用的唯一验收证据。项目体积由 232 MB 降至 67 MB，`artifacts` 现为 3.2 MB。

同日 14:57 第二轮清理，删除以下五项（均为可再生成的临时产物，无文档依赖）：

| 删除项 | 体积 | 说明 |
|---|---|---|
| `src/BAM.Desktop/bin/verification/` | 7.5 MB | 0.1.0 → 0.1.1 升级验证用的隔离版构建随附产物，需要时用 `-p:EnableBamVerification=true` 重建 |
| `.local/release-step-c2b4661b…/` | 34 字节 | 旧发布步骤留下的占位文件（ZIP 只有 34 字节） |
| `.local/dotnet/` | 157 KB | dotnet CLI 的 sentinel 缓存，首次运行自动重建 |
| `.local/commit-*.txt` | 6 KB | 提交信息临时文件 |
| `.local/startup-batch-nuget.config` | 1 KB | 一次性 NuGet 配置，无引用 |

保留 `.local/` 其余内容（`installations.json`、`live-emulator-*.json`、`Verify-*.ps1`、`reviews/`、`dashboard-*.png` 等），它们是唯一副本的真实环境与验收记录。

### 临时文件的新约定

从 14:56 起，临时文件、验证产物、打包输出和一次性夹具一律放在**仓库外**的同级目录 `../BAM-Test-Temp/<用途>-<时间戳>/`（本机即 `C:\Codex_Workspace\Windows-Application-Dev\BAM-Test-Temp`），用完可整目录删除。理由：

- 它在任何 Git 仓库之外，不会被误提交，也不会让 `git status` 出现噪声；
- 与 `.local/` 分离，避免把一次性产物混进需要保留的真实环境清单与验收记录；
- 删除时不需要判断哪些文件还有引用，整个目录都是可丢弃的。

`BAM-Test-Temp/README.md` 写了同样的约定，`AGENTS.md` 也已列为硬约定。

相关：[架构](ARCHITECTURE.md) · [实施与验证记录](plans/MVP.md) · [统一待办](BACKLOG.md)

# AGENTS.md — Parry

本文件是本项目所有 Agent 的共同工作协议。项目级规则自包含，不得假设你会先访问 Obsidian。
方向是单向的：本文件负责告诉 Agent Vault 在哪里；NOTES.md 不负责告诉 Agent 代码在哪里。

## Vault 定位

1. 优先读环境变量 `OBSIDIAN_VAULT`。
2. 未设置时按当前系统取值：
   - macOS（MacBook Pro，家目录 `/Users/A.Z`）：`/Users/A.Z/Documents/Obsidian/AZ`
   - macOS（MacBook Air，家目录 `/Users/az`）：`/Users/az/Obsidian/AZ`
   - Windows：`C:\Users\andyc\Documents\AZ`
3. 皆不可用时停下来向使用者索取，不要猜测。

本项目上下文位于：`$VAULT/Projects/Parry/NOTES.md`
跨项目通用偏好位于：`$VAULT/USER.md`

## 三个口令

### 继续 Parry —— 同步 + 读断点 + 开工

1. 检查安全状态：确认仓库、分支与 `git status`。**工作区干净才自动 `git pull --ff-only`。**
2. 加载最新协议：pull 后重新读取本文件，再读 USER.md 与项目 NOTES.md。
3. 核对并继续：核对环境、最近提交、断点与下一步；报告后继续当前任务。

有未提交改动时**不得** pull、stash 或覆盖。出现分叉、冲突、认证失败、网络失败时**必须停止并报告**。

### 项目进度 —— 只读核对 + 状态报告

1. **严格只读**：不编辑文件、不安装依赖、不 pull、不 commit、不 push、不更新 Vault。
2. 交叉核对：读取本文件、USER.md、NOTES.md，并查询本地分支、commit、工作区与远端 main。
3. 报告证据：当前目标、已完成、代码状态、未提交改动、下一步、阻塞与核对时间。不可访问的来源标为「未验证」。

可用的只读命令：`git status --short`、`git branch --show-current`、`git rev-parse HEAD`、`git remote -v`、`git ls-remote origin refs/heads/main`、`ssh -T git@github.com`。

### 交接项目 —— 验证 + 推送 + 写断点

1. 审查范围：查看 `git status` 与 diff，只处理本次项目改动；扫描 `.env`、key、token、密码、个人数据与缓存。
2. 运行验证：按改动风险执行 `dotnet build`、（无测试项目则跳过测试）、`dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o dist/Parry-0.1.2`。**失败必须如实报告。**
3. 提交与推送：只暂存相关文件；中文 commit；普通 `git push`；核对远端 commit。**不得 force push。**
4. 写入断点：push 成功后更新 NOTES.md 断点五行，追加关键决策与 commit 短哈希。
5. 等待同步：只能确认「本机 Vault 已写入」，**不得宣称跨设备完成**。提示使用者等待 Obsidian Sync。

没有代码改动时不创建空提交。工作未完成但必须换设备时，可用 `WIP: <一句话>` 提交。push 失败时断点照写，并在「风险或阻塞」中记录本地 commit 与阻塞原因。

## 断点五行

| 字段 | 应回答的问题 |
|---|---|
| 当前目标 | 这一阶段要达成什么具体结果？ |
| 已完成 | 最后完成了哪个功能、文件或里程碑？ |
| 当前状态 | 分支、commit 短哈希、环境和验证状态是什么？ |
| 下一步 | 下一台电脑可以立即执行的单一动作是什么？ |
| 风险或阻塞 | 未解决问题与环境前置是什么？ |

断点五行整块覆盖，永远只保留最新一份；决策日志只追加，不修改历史条目。
「下一步」必须是单一动作，不是任务清单。「当前状态」必须带 commit 短哈希，这是 Vault 与 Git 之间唯一的对账凭证。
任何一行写成「继续优化」这类无法执行的描述，都视为无效断点。

## 项目边界

Parry 是 Windows 上对标 macOS PopClip 的划词工具条：选中文字后在附近出现一条不抢焦点的胶囊条，点一下就完成复制、剪切、粘贴、Google 搜索、词典（已装欧路则用欧路，否则有道网页）、记事本或打开链接。

明确不做：AI 助手、插件市场、翻译弹窗、Electron、系统级无死角覆盖。默认动作保持极少，设置放在托盘。
设置窗口必须显示当前版本号（程序集 InformationalVersion）。发版时同步改 `Parry.csproj` 的 `Version` 与 `app.manifest`。

## 技术约束

1. 技术栈：.NET 8、WPF + Windows Forms、低级鼠标/键盘钩子 + UI Automation；浮层 `WS_EX_NOACTIVATE`。发布为 win-x64 自包含单文件。图标与托盘使用 `Assets/parry.ico`。
2. 扩大范围或重构既有架构前，须先提出并等待使用者确认。不同 Agent 轮换开发，未经确认的重构会造成返工。
3. 依赖新增须在 NOTES.md 决策日志中记录理由。

## 验证命令

- 类型检查：`dotnet build`
- 测试：无测试项目，跳过
- 构建：`dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=None -p:DebugSymbols=false -o dist/Parry-0.1.2`

## 安全边界

1. 未经确认不得执行 `git reset --hard`、强制 checkout、rebase 或 force push。
2. 不得用 `git add -A` 把无关改动、下载文件、密钥或缓存一起提交。
3. 不得把「Git 进程在运行」当成「远端已推送」，或把「Vault 文件已保存」当成「其他电脑已同步」。
4. 发现 `.env` / key / token：停止暂存和推送，将其移出 Git，必要时轮换凭据。不得只删最新文件掩盖历史泄漏。
5. 遇到异常先停，不要自动「修复」。

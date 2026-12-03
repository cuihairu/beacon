# 死代码门禁（P2-6）

防止每轮审计重复挖出 `V2Choice` 之类的未引用 private 成员：在 CI 静态检查里拦截**新增**死代码，
同时用 baseline 吸收**存量**，不会让 CI 因为历史包袱立刻变红。

## 组成

| 文件 | 作用 |
| --- | --- |
| `../../.editorconfig` | 把 `IDE0051`（未使用的 private 成员）与 `IDE0052`（赋值后从未读取的 private 字段）设为 `warning` |
| `../../Directory.Build.props` | `EnforceCodeStyleInBuild=true`，让上述 IDE 诊断随 `dotnet build` emit |
| `check_deadcode.py` | 强制全量重建 → 收集 IDE0051/IDE0052 → 按「文件\|符号」去重 → 与 baseline 比对 |
| `deadcode-baseline.txt` | 当前存量死代码清单（每行 `相对路径\|符号全名`） |

分析器基于 Roslyn 语义模型，能正确识别反射、partial 类、生成代码等场景，误报率低；
不采用「按标识符出现次数猜引用」的文本方案。

### 为何不用 `dotnet format style --verify-no-changes --include`

实测（`dotnet format style Beacon.sln --verify-no-changes --diagnostics IDE0051 IDE0052 --severity warn --no-restore`）：

- `dotnet format` 把 **XAML 事件处理器误报为死代码**，例如
  `CapsuleWindow.OnRightTapped`、`QuickPanelWindow.OnToggleNotifications` 等十余处
  （它们在 XAML 里由 `Tapped="OnRightTapped"` 等绑定）。原因是 format 的分析工作区
  未纳入 WinUI XAML 编译器生成的 `*.g.cs` 引用；`dotnet build` 路径则不会误报。
- `dotnet format style` 还会额外报 `error IMPORTS: 修复导入顺序`，与本门禁无关，
  直接让 CI 失败。
- `--include <改动文件>` 只看改动文件，会漏掉「PR 在 A 文件删掉了 B 文件中某个
  private 成员的唯一调用」这种跨文件新增死代码。

因此采用 `dotnet build` + baseline：既准确，又能覆盖全仓、只拦新增。

## 用法

在仓库根目录执行（脚本自带路径定位，从任意目录调用也可以）：

```bash
# CI 检查：有 baseline 之外的新增死代码则打印清单并返回非 0 退出码
python tools/quality/check_deadcode.py

# 刷新 baseline：用当前扫描结果覆盖存量清单（刷新前务必人工确认新增项确实应被接受）
python tools/quality/check_deadcode.py --update-baseline

# 调试：从已保存的 build 日志解析，不重新构建
python tools/quality/check_deadcode.py --from-log build.log

# 保存本次 build 原始日志
python tools/quality/check_deadcode.py --save-log build.log

# 指定构建配置（默认 Release，与 ci.yml 的 Build 步骤一致）
python tools/quality/check_deadcode.py -c Debug
```

依赖：Python 3（仅标准库）、.NET 10 SDK（仓库 `global.json` 已固定）。无需 pip 安装。

## CI 集成（由 team-lead 在 `.github/workflows/ci.yml` 添加）

在既有 `Build` 步骤之后加一步：

```yaml
      - name: Dead code gate
        run: python tools/quality/check_deadcode.py
```

> `windows-latest` runner 自带 Python。脚本内部会再次全量重建（`--no-incremental`），
> 因为增量构建在源码未变时完全不 emit 诊断，会让门禁失效。

## 退出码约定

| 退出码 | 含义 |
| --- | --- |
| `0` | 通过：无新增死代码（或刚完成 baseline 刷新） |
| `1` | 失败：发现 baseline 之外的新增死代码，清单已打印到 stderr |
| `2` | `dotnet build` 返回非零（构建失败），结果不可信 |

## 维护准则

- **新增死代码被拦下时**：优先删除该成员；若确实要保留（如反射入口），
  确认后运行 `--update-baseline` 把它洗进 baseline，并在 PR 中说明理由。
- **baseline 出现「已不再出现」提示**：说明存量死代码被清理了，可运行 `--update-baseline` 瘦身。
- **key 是 `文件|符号` 而非行号**：在文件中间插行不会误报；重命名文件/成员会视为新条目，
  需要相应刷新 baseline。
- 不要绕过门禁直接改 `.editorconfig` 的 severity 或 `EnforceCodeStyleInBuild`；
  这两处配置是本门禁生效的前提。

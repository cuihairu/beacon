#!/usr/bin/env python3
"""死代码门禁（P2-6）。

原理：.editorconfig 把 Roslyn IDE0051（未使用的 private 成员）与
IDE0052（赋值后从未读取的 private 字段）设为 warning，Directory.Build.props
设 EnforceCodeStyleInBuild=true 让它们随 build emit。本脚本强制全量重建，
收集这两类诊断，按「相对文件路径|符号全名」去重，与 baseline 比对：
baseline 之外的条目视为新增死代码，返回非 0 退出码。

只依赖 Python 标准库 + dotnet CLI，无第三方包。
"""

from __future__ import annotations

import argparse
import os
import re
import subprocess
import sys
from pathlib import Path

# tools/quality/check_deadcode.py -> parents[0]=quality, [1]=tools, [2]=仓库根
ROOT = Path(__file__).resolve().parents[2]
BASELINE = ROOT / "tools" / "quality" / "deadcode-baseline.txt"
SOLUTION = ROOT / "Beacon.sln"

# 匹配：C:\repo\src\Foo.cs(12,34): warning IDE0051: ... [C:\repo\src\Foo.csproj]
DIAG_RE = re.compile(
    r"^(?P<path>.+?)\((?P<line>\d+),(?P<col>\d+)\):\s*"
    r"warning\s+(?P<id>IDE0051|IDE0052):\s*(?P<msg>.*)$"
)
# 诊断消息里的符号名：中文引号「“Foo.Bar”」或英文引号「'Foo.Bar'」
QUOTE_RE = re.compile(r"\u201c([^\u201d]+)\u201d|'([^']+)'")
IDENT_RE = re.compile(r"[A-Za-z_][A-Za-z0-9_]*")
TRAILING_PROJECT_RE = re.compile(r"\s*\[[^\]]+\]\s*$")


def repo_relative(raw_path: str) -> str:
    """把诊断里的绝对路径转成仓库相对路径（统一正斜杠）。"""
    p = Path(raw_path)
    try:
        return p.relative_to(ROOT).as_posix()
    except ValueError:
        # 兜底：大小写/分隔符差异（Windows 路径大小写不敏感）
        norm = raw_path.replace("\\", "/")
        root_norm = str(ROOT).replace("\\", "/").rstrip("/")
        if norm.lower().startswith(root_norm.lower() + "/"):
            return norm[len(root_norm) + 1:]
        return norm


def parse_symbol(msg: str, source_file: Path, line: int, col: int) -> str:
    """优先从诊断消息取符号全名；取不到则从源码声明位置回退提取标识符。"""
    m = QUOTE_RE.search(msg)
    if m:
        return next(g for g in m.groups() if g is not None)
    try:
        lines = source_file.read_text(encoding="utf-8-sig").splitlines()
        tail = lines[line - 1][col - 1:]
        ident = IDENT_RE.match(tail)
        if ident:
            return ident.group(0)
    except (OSError, UnicodeDecodeError, IndexError):
        pass
    return f"<line:{line}>"


def collect_from_log(log: str) -> dict[str, dict]:
    """从 build 日志中收集 IDE0051/IDE0052，按 文件|符号 去重。"""
    findings: dict[str, dict] = {}
    for raw in log.splitlines():
        m = DIAG_RE.match(raw.strip())
        if not m:
            continue
        rel = repo_relative(m.group("path"))
        line = int(m.group("line"))
        col = int(m.group("col"))
        msg = m.group("msg")
        symbol = parse_symbol(msg, ROOT / rel, line, col)
        key = f"{rel}|{symbol}"
        findings.setdefault(
            key,
            {
                "id": m.group("id"),
                "file": rel,
                "line": line,
                "col": col,
                "symbol": symbol,
                "message": TRAILING_PROJECT_RE.sub("", msg).strip(),
            },
        )
    return findings


def run_build(config: str) -> tuple[int, str]:
    """全量重建以确保分析器对所有项目都 emit 诊断（增量构建可能完全不输出）。"""
    env = os.environ.copy()
    # 固定为英文文案，避免本地化导致解析/展示差异；parse_symbol 仍兼容中文引号。
    env["DOTNET_CLI_UI_LANGUAGE"] = "en"
    cmd = [
        "dotnet", "build", str(SOLUTION),
        "-c", config,
        "-v", "m",
        "--no-incremental",
    ]
    proc = subprocess.run(
        cmd,
        cwd=str(ROOT),
        env=env,
        capture_output=True,
        text=True,
        encoding="utf-8",
        errors="replace",
    )
    return proc.returncode, proc.stdout + "\n" + proc.stderr


def read_baseline() -> set[str]:
    if not BASELINE.exists():
        return set()
    return {
        stripped
        for line in BASELINE.read_text(encoding="utf-8").splitlines()
        if (stripped := line.strip()) and not stripped.startswith("#")
    }


def write_baseline(findings: dict[str, dict]) -> None:
    header = [
        "# 死代码门禁 baseline —— 由 python tools/quality/check_deadcode.py --update-baseline 生成",
        "# 每行格式：相对文件路径|符号全名（Roslyn IDE0051/IDE0052 的存量发现）。",
        "# CI 只拦截【不在本文件中】的新增死代码，因此存量死代码不会让 CI 立刻变红。",
        "# 刷新前请确认新增项确实是被接受的既有代码，不要把新死代码洗进 baseline。",
        f"# 当前条目数：{len(findings)}",
        "",
    ]
    BASELINE.write_text("\n".join(header + sorted(findings)) + "\n", encoding="utf-8")


def main() -> int:
    ap = argparse.ArgumentParser(
        description=(
            "死代码门禁：用 Roslyn IDE0051/IDE0052 检查新增的未引用 private 成员/字段。"
            "存量由 deadcode-baseline.txt 吸收。"
        ),
        formatter_class=argparse.RawDescriptionHelpFormatter,
        epilog=(
            "示例：\n"
            "  python tools/quality/check_deadcode.py --update-baseline\n"
            "      用当前扫描结果覆盖 baseline（接受存量；刷新前务必人工确认）\n"
            "  python tools/quality/check_deadcode.py\n"
            "      CI 检查：有 baseline 之外的新增死代码则打印清单并返回 1\n"
            "  python tools/quality/check_deadcode.py --from-log build.log\n"
            "      从已保存的 build 日志解析，不重新构建（调试用）\n"
        ),
    )
    ap.add_argument("--update-baseline", action="store_true", help="用当前扫描结果覆盖 baseline")
    ap.add_argument(
        "-c", "--configuration", default="Release",
        help="构建配置（默认 Release，与 ci.yml 的 Build 步骤一致）",
    )
    ap.add_argument(
        "--from-log", metavar="PATH",
        help="从已保存的 build 日志解析，不重新构建（调试用）",
    )
    ap.add_argument(
        "--save-log", metavar="PATH",
        help="把本次 build 的原始日志保存到指定文件（便于排查）",
    )
    args = ap.parse_args()

    if args.from_log:
        log = Path(args.from_log).read_text(encoding="utf-8", errors="replace")
        rc = 0
    else:
        rc, log = run_build(args.configuration)
    if args.save_log:
        Path(args.save_log).write_text(log, encoding="utf-8")

    findings = collect_from_log(log)
    print(f"[deadcode] Roslyn IDE0051/IDE0052 发现 {len(findings)} 项（按 文件|符号 去重）")

    if args.update_baseline:
        if rc != 0:
            print("[deadcode] 拒绝刷新 baseline：dotnet build 返回非零，结果不完整。", file=sys.stderr)
            return 2
        write_baseline(findings)
        print(f"[deadcode] baseline 已更新：{BASELINE.relative_to(ROOT).as_posix()}（{len(findings)} 条）")
        return 0

    if rc != 0:
        print("[deadcode] 注意：dotnet build 返回非零，构建可能失败（如并发构建锁文件）；仍按已 emit 的诊断继续检查。", file=sys.stderr)

    baseline = read_baseline()
    current = set(findings)
    new_keys = sorted(current - baseline)
    stale_keys = sorted(baseline - current)

    if new_keys:
        print(f"[deadcode] FAIL：发现 {len(new_keys)} 项新增死代码（baseline 之外）：", file=sys.stderr)
        for key in new_keys:
            f = findings[key]
            print(f"  - {f['file']}:{f['line']}:{f['col']} {f['id']} {f['symbol']}", file=sys.stderr)
            print(f"      {f['message']}", file=sys.stderr)
        print(
            "[deadcode] 若确认这些是既有代码且无需清理，运行："
            "python tools/quality/check_deadcode.py --update-baseline",
            file=sys.stderr,
        )
        return 1

    if stale_keys:
        print(f"[deadcode] 提示：baseline 中 {len(stale_keys)} 项已不再出现（死代码可能已被清理），可刷新 baseline：")
        for key in stale_keys:
            print(f"  - {key}")

    if rc != 0:
        print("[deadcode] 结果不可信：dotnet build 返回非零，请在无并发构建的环境下重跑。", file=sys.stderr)
        return 2

    print("[deadcode] PASS：无新增死代码。")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())

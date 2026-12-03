#!/usr/bin/env python3
"""从 UiStrings 的两个 partial 源文件提取双语词表与 accessor，写入 ui-strings.json。

可重复运行：迁移前后分别从 UiStrings.cs / UiStrings.Generated.cs 读取，
两者都应产出同一份 JSON；--check 模式用于 CI 漂移门禁。
"""
from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "src/Beacon.Core/Services/UiStrings.cs"
GEN = ROOT / "src/Beacon.Core/Services/UiStrings.Generated.cs"
OUT = ROOT / "tools/i18n/ui-strings.json"

DICT_RE = re.compile(r"Dictionary<string,\s*string>\s+(English|Chinese)\s*=\s*new\(\)")
ENTRY_RE = re.compile(r'^\s*\["((?:[^"\\]|\\.)*)"\]\s*=\s*("(?:[^"\\]|\\.)*")\s*,\s*$')
ACCESSOR_RE = re.compile(r"^\s*public static (string\??)\s+(\w+)(\([^)]*\))?\s*")
SKIP_NAMES = {"Language", "Get", "Keys", "SetLanguage"}
ESCAPES = {
    "n": "\n", "r": "\r", "t": "\t", "0": "\0",
    "a": "\a", "b": "\b", "f": "\f", "v": "\v",
    '"': '"', "\\": "\\",
}


def decode_cs_literal(literal: str) -> str:
    """解码 C# 普通字符串字面量（含首尾引号）。"""
    if len(literal) < 2 or literal[0] != '"' or literal[-1] != '"':
        raise ValueError(f"非法 C# 字符串字面量: {literal!r}")
    return decode_cs_body(literal[1:-1])


def decode_cs_body(body: str) -> str:
    """解码不含首尾引号的 C# 字符串内容。"""
    out: list[str] = []
    i = 0
    while i < len(body):
        ch = body[i]
        if ch != "\\":
            out.append(ch)
            i += 1
            continue
        i += 1
        if i >= len(body):
            raise ValueError(f"字符串以孤立反斜杠结尾: {body!r}")
        esc = body[i]
        i += 1
        if esc in ESCAPES:
            out.append(ESCAPES[esc])
        elif esc == "u":
            out.append(chr(int(body[i:i + 4], 16)))
            i += 4
        elif esc == "x":
            j = i
            while j < len(body) and j < i + 4 and body[j] in "0123456789abcdefABCDEF":
                j += 1
            out.append(chr(int(body[i:j], 16)))
            i = j
        else:
            raise ValueError(f"未知转义 \\{esc}: {body!r}")
    return "".join(out)


def split_top_level(text: str) -> list[str]:
    """按顶层逗号切分，忽略括号与字符串内部的逗号。"""
    text = text.strip()
    if not text:
        return []
    parts: list[str] = []
    buf: list[str] = []
    depth = 0
    in_string = False
    escaped = False
    for ch in text:
        if in_string:
            buf.append(ch)
            if escaped:
                escaped = False
            elif ch == "\\":
                escaped = True
            elif ch == '"':
                in_string = False
            continue
        if ch == '"':
            in_string = True
            buf.append(ch)
        elif ch == "(":
            depth += 1
            buf.append(ch)
        elif ch == ")":
            depth -= 1
            buf.append(ch)
        elif ch == "," and depth == 0:
            parts.append("".join(buf).strip())
            buf = []
        else:
            buf.append(ch)
    parts.append("".join(buf).strip())
    if any(not p for p in parts):
        raise ValueError(f"空参数: {text!r}")
    return parts


def parse_dictionaries(text: str, path: Path) -> dict[str, dict]:
    """返回 {'en': {'entries': {...}, 'comments': [{'after': key|None, 'text': ...}]}, ...}。"""
    lines = text.splitlines()
    found: dict[str, dict] = {}
    for idx, line in enumerate(lines):
        m = DICT_RE.search(line)
        if not m:
            continue
        lang = "en" if m.group(1) == "English" else "zh"
        end = next((j for j in range(idx + 1, len(lines)) if lines[j].strip() == "};"), None)
        if end is None:
            raise ValueError(f"{path}:{idx + 1}: 字典缺少 '}};' 结束行")
        entries: dict[str, str] = {}
        comments: list[dict] = []
        last_key: str | None = None
        for j in range(idx + 1, end):
            stripped = lines[j].strip()
            em = ENTRY_RE.match(lines[j])
            if em:
                key = decode_cs_body(em.group(1))
                value = decode_cs_literal(em.group(2))
                if key in entries:
                    raise ValueError(f"{path}:{j + 1}: 重复键 {key!r}")
                entries[key] = value
                last_key = key
                continue
            if stripped in ("{", ""):
                continue
            if stripped.startswith("//"):
                comments.append({"after": last_key, "text": stripped})
                continue
            raise ValueError(f"{path}:{j + 1}: 无法解析字典行: {lines[j]!r}")
        if lang in found:
            raise ValueError(f"{path}:{idx + 1}: 重复定义 {lang} 字典")
        found[lang] = {"entries": entries, "comments": comments}
    return found


def parse_accessors(text: str, path: Path) -> list[dict]:
    lines = text.splitlines()
    accessors: list[dict] = []
    i = 0
    while i < len(lines):
        m = ACCESSOR_RE.match(lines[i])
        if not m:
            i += 1
            continue
        name = m.group(2)
        stmt = lines[i].strip()
        j = i
        while ";" not in stmt and j + 1 < len(lines):
            j += 1
            stmt += " " + lines[j].strip()
        docs: list[str] = []
        k = i - 1
        while k >= 0 and lines[k].strip().startswith("///"):
            docs.insert(0, lines[k].strip())
            k -= 1
        if name not in SKIP_NAMES:
            params_text = m.group(3) or ""
            if params_text.startswith("(") and params_text.endswith(")"):
                params_text = params_text[1:-1]
            accessors.append({
                "name": name,
                "returnType": m.group(1),
                "paramsText": params_text,
                "stmt": stmt,
                "doc": docs,
                "startLine": i + 1,
                "line": j + 1,
                "path": str(path),
            })
        i = j + 1
    return accessors


def classify(accessor: dict) -> tuple[str, str | None, list[str]]:
    stmt = accessor["stmt"]
    if 'Get($"' in stmt:
        return "dynamic", None, []
    m = re.search(r'=>\s*Get\("((?:[^"\\]|\\.)*)"\);\s*$', stmt)
    if m:
        return "property", decode_cs_body(m.group(1)), []
    m = re.search(r'=>\s*Format\("((?:[^"\\]|\\.)*)"\s*,(.*)\);\s*$', stmt)
    if not m:
        m = re.search(
            r'=>\s*string\.Format\(CultureInfo\.CurrentCulture,\s*Get\("((?:[^"\\]|\\.)*)"\)\s*,(.*)\);\s*$',
            stmt,
        )
    if m:
        return "format", decode_cs_body(m.group(1)), split_top_level(m.group(2))
    raise ValueError(
        f"{accessor['path']}:{accessor['line']}: 无法识别的 accessor: {accessor['name']} -> {stmt}"
    )


def extract() -> dict:
    dicts: dict[str, dict] = {
        "en": {"entries": {}, "comments": []},
        "zh": {"entries": {}, "comments": []},
    }
    accessors: list[dict] = []
    for path, required in ((SRC, True), (GEN, False)):
        if not path.exists():
            if required:
                raise ValueError(f"缺少源文件: {path}")
            continue
        text = path.read_text(encoding="utf-8-sig")
        for lang, block in parse_dictionaries(text, path).items():
            overlap = set(block["entries"]) & set(dicts[lang]["entries"])
            if overlap:
                raise ValueError(f"{path}: {lang} 字典键与其他文件重复: {sorted(overlap)[:5]}")
            dicts[lang]["entries"].update(block["entries"])
            dicts[lang]["comments"].extend(block["comments"])
        accessors.extend(parse_accessors(text, path))

    en, zh = dicts["en"]["entries"], dicts["zh"]["entries"]
    if not en or not zh:
        raise ValueError(f"词表为空: en={len(en)}, zh={len(zh)}")
    if set(en) != set(zh):
        only_en = sorted(set(en) - set(zh))
        only_zh = sorted(set(zh) - set(en))
        raise ValueError(f"en/zh 键集合不一致: 仅 en={only_en[:10]}, 仅 zh={only_zh[:10]}")

    entries: dict[str, dict] = {}
    for key, value in en.items():
        entries[key] = {
            "en": value,
            "zh": zh[key],
            "accessor": None,
            "kind": None,
            "params": [],
            "args": [],
            "doc": [],
        }

    seen_accessors: set[str] = set()
    dynamic_count = 0
    for accessor in accessors:
        kind, key, args = classify(accessor)
        if kind == "dynamic":
            dynamic_count += 1
            continue
        name = accessor["name"]
        if name in seen_accessors:
            raise ValueError(f"重复 accessor: {name}")
        seen_accessors.add(name)
        if key not in entries:
            raise ValueError(f"accessor {name} 引用不存在的键: {key!r}")
        entry = entries[key]
        if entry["accessor"] is not None:
            raise ValueError(f"键 {key!r} 被多个 accessor 引用: {entry['accessor']}, {name}")
        entry["accessor"] = name
        entry["kind"] = kind
        entry["doc"] = accessor["doc"]
        if kind == "format":
            entry["params"] = [
                {"name": m.group(2).lstrip("@"), "type": m.group(1).strip()}
                for p in split_top_level(accessor["paramsText"])
                if (m := re.fullmatch(r"(.+?)\s+(@?\w+)\s*$", p))
            ]
            if len(entry["params"]) != len(split_top_level(accessor["paramsText"])):
                raise ValueError(f"accessor {name} 参数签名无法解析: {accessor['paramsText']!r}")
            entry["args"] = args

    generated_count = sum(1 for e in entries.values() if e["accessor"])
    return {
        "meta": {
            "version": 1,
            "source": "src/Beacon.Core/Services/UiStrings.cs",
            "generated": "src/Beacon.Core/Services/UiStrings.Generated.cs",
            "entryCount": len(entries),
            "accessorCount": generated_count,
            "dynamicAccessorCount": dynamic_count,
            "dictionaryComments": {
                "en": dicts["en"]["comments"],
                "zh": dicts["zh"]["comments"],
            },
        },
        "entries": entries,
    }


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="只校验 JSON 是否最新，不写文件")
    args = parser.parse_args()

    data = extract()
    rendered = json.dumps(data, ensure_ascii=False, indent=2) + "\n"
    if args.check:
        if not OUT.exists():
            print(f"缺少 {OUT.relative_to(ROOT)}，请先运行提取脚本")
            return 1
        if OUT.read_text(encoding="utf-8") != rendered:
            print(f"{OUT.relative_to(ROOT)} 与源文件不一致，请重新运行 extract-ui-strings.py")
            return 1
        print(f"OK: {OUT.relative_to(ROOT)} 与源文件一致（{data['meta']['entryCount']} 条）")
        return 0

    OUT.write_text(rendered, encoding="utf-8", newline="\n")
    print(
        f"已写出 {OUT.relative_to(ROOT)}：词条 {data['meta']['entryCount']}，"
        f"生成型 accessor {data['meta']['accessorCount']}，"
        f"动态 accessor {data['meta']['dynamicAccessorCount']}"
    )
    return 0


if __name__ == "__main__":
    try:
        sys.exit(main())
    except (ValueError, OSError) as exc:
        print(f"错误: {exc}", file=sys.stderr)
        sys.exit(1)

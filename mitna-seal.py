#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
mitna-seal.py — MITNA 1.0 防护流水线（纯 Python 标准库，不调用任何 AI）

功能（不改变软件功能）：
  1. 给项目里的文本源文件注入 MITNA 许可头 + 该文件唯一的金丝雀令牌
     （同一批次共用一个主金丝雀 MITNA-CANARY-<uuid>，每个文件追加 -<sha1(路径)前8位>）
  2. 生成 mitna-signals/ 信号文件包：
       robots.txt / ai.txt / .well-known/tdmrep.json / headers.txt
  3. 生成 MITNA-PROVENANCE.json（金丝雀清单 + 注入前后 SHA-256）
  4. 打成 zip（不修改原目录；加 --in-place 才原地写回）

用法：
  python mitna-seal.py seal <项目目录> [-o 输出.zip] [--holder 名称] [--year 2026]
                            [--site-url https://example.com] [--policy-url URL]
                            [--canary MITNA-CANARY-<uuid>] [--dry-run] [--in-place]
  python mitna-seal.py verify <zip文件或目录>

幂等：已经带 MITNA-CANARY- 的文件不会重复注入。
"""

from __future__ import annotations

import argparse
import hashlib
import json
import os
import re
import sys
import uuid
import zipfile
from datetime import datetime, timezone
from pathlib import Path

TOOL_VERSION = "1.0"
SPDX = "LicenseRef-MITNA-1.0"
UUID_RE = re.compile(r"^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$")
BASE_RE = re.compile(r"MITNA-CANARY-[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}")
FULL_RE = re.compile(r"MITNA-CANARY-[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}(?:-[0-9a-f]{8})?")

MAX_BYTES = 1_500_000
SKIP_DIRS = {
    ".git", ".hg", ".svn", "node_modules", "__pycache__", ".venv", "venv",
    ".idea", ".vs", ".gradle", ".mypy_cache", ".pytest_cache", ".ruff_cache",
}

HASH_EXT = {
    ".py", ".pyw", ".sh", ".bash", ".zsh", ".ps1", ".psm1", ".psd1", ".rb",
    ".pl", ".pm", ".r", ".yaml", ".yml", ".toml", ".cfg", ".conf", ".tf", ".hcl",
    ".dockerfile", ".mk", ".cmake", ".properties", ".env",
}
SLASH_EXT = {
    ".js", ".mjs", ".cjs", ".ts", ".tsx", ".jsx", ".java", ".c", ".cc", ".cpp",
    ".cxx", ".h", ".hh", ".hpp", ".cs", ".rs", ".go", ".kt", ".kts", ".swift",
    ".scala", ".dart", ".gradle", ".groovy", ".proto", ".zig", ".m", ".mm",
}
DASH_EXT = {".lua", ".sql", ".hs", ".elm", ".ada", ".vhd"}
BLOCK_EXT = {".css", ".scss", ".sass", ".less"}
XML_EXT = {
    ".html", ".htm", ".xhtml", ".xml", ".xaml", ".svg", ".css.html",
    ".csproj", ".vbproj", ".fsproj", ".props", ".targets", ".resx", ".plist",
    ".md", ".markdown", ".vue", ".svelte",
}
BAT_EXT = {".bat", ".cmd"}
VB_EXT = {".vb", ".vbs"}
HASH_NAMES = {"Dockerfile", "Makefile", "makefile", "GNUmakefile", "Vagrantfile"}

AI_BOTS = [
    "GPTBot", "OAI-SearchBot", "ChatGPT-User", "ClaudeBot", "Claude-SearchBot",
    "Claude-User", "Claude-Web", "anthropic-ai", "CCBot", "Google-Extended",
    "Applebot-Extended", "Bytespider", "PerplexityBot", "Perplexity-User",
    "YouBot", "Amazonbot", "meta-externalagent", "meta-externalfetcher",
    "FacebookBot", "cohere-ai", "cohere-training-data-crawler", "Diffbot",
    "ImagesiftBot", "Omgilibot", "Omgili", "Timpibot", "Webzio-Extended",
    "PanguBot", "Kangaroo Bot", "Scrapy", "Ai2Bot", "Ai2Bot-Dolma", "Falcon",
    "MistralAI-User", "DuckAssistBot", "DeepSeekBot", "PetalBot", "iaskspider",
    "AwarioBot", "QualifiedBot", "Riddler", "TutorBot",
]


# ───────────────────────────── 工具函数 ─────────────────────────────

def sha256_hex(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def style_for(path: Path):
    """返回该文件应使用的注释风格；None 表示不处理。"""
    name = path.name
    ext = path.suffix.lower()
    if name.startswith("."):
        return None  # .gitignore / .env 之类不动
    if ext in HASH_EXT:
        return "hash"
    if ext in SLASH_EXT:
        return "slash"
    if ext in DASH_EXT:
        return "dash"
    if ext in BLOCK_EXT:
        return "block"
    if ext in XML_EXT:
        return "xml"
    if ext in BAT_EXT:
        return "bat"
    if ext in VB_EXT:
        return "vb"
    if name in HASH_NAMES:
        return "hash"
    return None


def header_lines(holder: str, year: str, token: str):
    return [
        f"SPDX-License-Identifier: {SPDX}",
        f"Copyright (c) {year} {holder}",
        "Licensed under the MIT AND NO AI LICENSE (MITNA) 1.0 - see LICENSE.",
        "AI training, crawling, ingestion, distillation and AI research are prohibited (Section 3.1).",
        token,
    ]


def render_comment(style: str, lines, nl: str) -> str:
    if style == "hash":
        out = ["# " + ln for ln in lines]
    elif style == "slash":
        out = ["// " + ln for ln in lines]
    elif style == "dash":
        out = ["-- " + ln for ln in lines]
    elif style == "bat":
        out = ["REM " + ln for ln in lines]
    elif style == "vb":
        out = ["' " + ln for ln in lines]
    elif style == "block":
        out = ["/*"] + [(" * " + ln).rstrip() for ln in lines] + [" */"]
    elif style == "xml":
        out = ["<!--"] + [("  " + ln).rstrip() for ln in lines] + ["-->"]
    else:
        raise ValueError(f"unknown style: {style}")
    return nl.join(out) + nl


def insert_header(text: str, header: str, style: str, is_markdown: bool) -> str:
    bom = ""
    body = text
    if body.startswith("\ufeff"):
        bom, body = "\ufeff", body[1:]

    idx = 0
    if body.startswith("#!"):
        p = body.find("\n")
        idx = len(body) if p == -1 else p + 1
    elif style == "xml":
        if is_markdown and body.startswith("---"):
            m = re.match(r"^---\r?\n.*?\r?\n---\r?\n", body, flags=re.S)
            if m:
                idx = m.end()
        if idx == 0:
            m = re.match(r"^\s*(<\?xml[^>]*\?>\s*)?(<!DOCTYPE[^>]*>\s*)?", body, flags=re.I)
            idx = m.end()
    return bom + body[:idx] + header + body[idx:]


def build_robots(site_url: str) -> str:
    lines = [
        "# MITNA 1.0 - AI crawlers are not permitted on this site.",
        "# Machine-readable reservation of rights under Art. 4(3) of Directive (EU) 2019/790.",
        "Content-Signal: search=yes, ai-train=no, ai-input=no",
        "",
    ]
    for bot in AI_BOTS:
        lines.append(f"User-agent: {bot}")
    lines += ["Disallow: /", ""]
    if site_url:
        lines.append(f"# https://{site_url.replace('https://', '').replace('http://', '').rstrip('/')}")
    return "\n".join(lines)


def build_ai_txt() -> str:
    return "\n".join([
        "# ai.txt - AI access policy (Spawning ai.txt spec)",
        "# All content on this site is licensed under MITNA 1.0 and may not be used for AI.",
        "User-Agent: *",
        "Disallow: /",
        "",
    ])


def build_tdmrep(policy_url: str) -> str:
    obj = {"location": "/", "tdm-reservation": 1}
    if policy_url:
        obj["tdm-policy"] = policy_url
    return json.dumps([obj], ensure_ascii=False, indent=2) + "\n"


def build_headers() -> str:
    return "\n".join([
        "# Add these response headers on your web server / CDN for text resources:",
        "Content-Usage: train-ai=n",
        "Content-Signal: search=yes, ai-train=no, ai-input=no",
        "",
    ])


def generate_canary(raw: str | None) -> str:
    if not raw:
        return f"MITNA-CANARY-{uuid.uuid4()}"
    candidate = raw.strip()
    if not candidate.startswith("MITNA-CANARY-"):
        candidate = "MITNA-CANARY-" + candidate
    part = candidate[len("MITNA-CANARY-"):]
    if not UUID_RE.match(part):
        sys.exit(f"error: invalid canary '{raw}' (expected MITNA-CANARY-<uuid>)")
    return candidate


def walk_files(root: Path):
    for dirpath, dirnames, filenames in os.walk(root):
        dirnames[:] = sorted(d for d in dirnames if d not in SKIP_DIRS)
        for fn in sorted(filenames):
            yield Path(dirpath) / fn


# ───────────────────────────── seal ─────────────────────────────

def cmd_seal(args) -> int:
    root = Path(args.project).resolve()
    if not root.is_dir():
        print(f"error: not a directory: {root}", file=sys.stderr)
        return 2

    name = root.name
    canary = generate_canary(args.canary)
    uuid_part = canary[len("MITNA-CANARY-"):]
    year = str(args.year)
    holder = args.holder or "username-xusir"
    site_url = (args.site_url or "").rstrip("/")
    policy_url = args.policy_url or (f"{site_url}/LICENSE" if site_url else "")

    out_path = Path(args.out).expanduser().resolve() if args.out else (
        root.parent / f"{name}-mitna-{uuid_part[:8]}.zip"
    )

    provenance = {
        "tool": f"mitna-seal.py {TOOL_VERSION}",
        "license": "MITNA 1.0",
        "spdx": SPDX,
        "holder": holder,
        "year": year,
        "canary": canary,
        "generated_at": datetime.now(timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ"),
        "files": {},
        "counts": {"files_total": 0, "stamped": 0, "already_stamped": 0,
                   "untouched_binary": 0, "untouched_other": 0},
    }
    written = {}  # rel -> bytes

    for f in walk_files(root):
        rel = f.relative_to(root).as_posix()
        provenance["counts"]["files_total"] += 1
        try:
            data = f.read_bytes()
        except OSError:
            provenance["counts"]["untouched_other"] += 1
            continue

        style = style_for(f)
        if style is None:
            provenance["counts"]["untouched_other"] += 1
            written[rel] = data
            continue
        if len(data) > MAX_BYTES or b"\x00" in data[:8192]:
            provenance["counts"]["untouched_binary"] += 1
            written[rel] = data
            continue
        try:
            text = data.decode("utf-8")
        except UnicodeDecodeError:
            provenance["counts"]["untouched_binary"] += 1
            written[rel] = data
            continue

        if "MITNA-CANARY-" in text or SPDX in text:
            provenance["counts"]["already_stamped"] += 1
            written[rel] = data
            continue

        crlf = text.count("\r\n")
        lf = text.count("\n") - crlf
        nl = "\r\n" if crlf > lf else "\n"

        tag = hashlib.sha1(rel.encode("utf-8")).hexdigest()[:8]
        token = f"{canary}-{tag}"
        is_md = f.suffix.lower() in (".md", ".markdown")
        header = render_comment(style, header_lines(holder, year, token), nl)
        new_text = insert_header(text, header, style, is_md)

        new_data = new_text.encode("utf-8")
        written[rel] = new_data
        provenance["files"][rel] = {
            "token": token,
            "sha256_before": sha256_hex(data),
            "sha256_after": sha256_hex(new_data),
        }
        provenance["counts"]["stamped"] += 1
        if args.in_place:
            f.write_bytes(new_data)

    if args.dry_run:
        print(json.dumps(provenance["counts"], ensure_ascii=False))
        print(f"[dry-run] would write: {out_path}")
        return 0

    prov_bytes = (json.dumps(provenance, ensure_ascii=False, indent=2) + "\n").encode("utf-8")
    out_path.parent.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(out_path, "w", zipfile.ZIP_DEFLATED) as z:
        for rel, data in written.items():
            z.writestr(f"{name}/{rel}", data)
        if args.signals:
            z.writestr(f"{name}/mitna-signals/robots.txt", build_robots(site_url))
            z.writestr(f"{name}/mitna-signals/ai.txt", build_ai_txt())
            z.writestr(f"{name}/mitna-signals/.well-known/tdmrep.json", build_tdmrep(policy_url))
            z.writestr(f"{name}/mitna-signals/headers.txt", build_headers())
        z.writestr(f"{name}/MITNA-PROVENANCE.json", prov_bytes)

    c = provenance["counts"]
    print(f"canary : {canary}")
    print(f"output : {out_path}")
    print(f"files  : total={c['files_total']} stamped={c['stamped']} already={c['already_stamped']} "
          f"binary={c['untouched_binary']} other={c['untouched_other']}")
    print("next   : copy mitna-signals/* into your site root (robots.txt, ai.txt, .well-known/tdmrep.json)")
    return 0


# ───────────────────────────── verify ─────────────────────────────

def _scan_bytes(name: str, data: bytes, found: dict):
    if name.endswith("MITNA-PROVENANCE.json") or "/mitna-signals/" in name:
        return
    try:
        text = data.decode("utf-8", errors="ignore")
    except Exception:
        return
    for m in FULL_RE.finditer(text):
        tok = m.group(0)
        found[tok] = found.get(tok, 0) + 1


def cmd_verify(args) -> int:
    target = Path(args.target).resolve()
    found: dict = {}
    if target.is_dir():
        for f in walk_files(target):
            try:
                _scan_bytes(f.relative_to(target).as_posix(), f.read_bytes(), found)
            except OSError:
                pass
    elif zipfile.is_zipfile(target):
        with zipfile.ZipFile(target) as z:
            for info in z.infolist():
                if not info.is_dir():
                    _scan_bytes(info.filename, z.read(info), found)
    else:
        print(f"error: not a directory or zip: {target}", file=sys.stderr)
        return 2

    if not found:
        print("no canary found")
        return 1
    bases = sorted({m.group(0) for t in found for m in [BASE_RE.match(t)] if m})
    print(f"files with canary: {len(found)}")
    for b in bases:
        n = sum(c for t, c in found.items() if t.startswith(b))
        print(f"canary: {b}  (tokens={n})")
    return 0


# ───────────────────────────── main ─────────────────────────────

def main(argv=None) -> int:
    p = argparse.ArgumentParser(prog="mitna-seal", description="MITNA 1.0 watermark & signal pipeline (no AI)")
    sub = p.add_subparsers(dest="cmd", required=True)

    s = sub.add_parser("seal", help="inject headers/canary and build a zip")
    s.add_argument("project")
    s.add_argument("-o", "--out", help="output zip (default: <parent>/<name>-mitna-<id>.zip)")
    s.add_argument("--holder", default="username-xusir", help="copyright holder for headers")
    s.add_argument("--year", default="2026")
    s.add_argument("--site-url", default="", help="deployed site base URL (optional)")
    s.add_argument("--policy-url", default="", help="URL of the TDM policy (optional)")
    s.add_argument("--canary", default="", help="reuse an existing MITNA-CANARY-<uuid>")
    s.add_argument("--signals", dest="signals", action="store_true", default=True)
    s.add_argument("--no-signals", dest="signals", action="store_false")
    s.add_argument("--dry-run", action="store_true")
    s.add_argument("--in-place", action="store_true", help="also overwrite files in the project dir")
    s.set_defaults(func=cmd_seal)

    v = sub.add_parser("verify", help="list canary tokens in a zip or directory")
    v.add_argument("target")
    v.set_defaults(func=cmd_verify)

    args = p.parse_args(argv)
    return args.func(args)


if __name__ == "__main__":
    sys.exit(main())
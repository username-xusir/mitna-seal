# mitna-seal

<img src="assets/logo-256.png" width="96" alt="MITNA" align="right">

[MITNA 1.0](https://github.com/username-xusir/MITNA) 配套的**水印流水线**：给一个项目目录加上许可头、金丝雀令牌和 AI 爬虫信号文件，再打成一个带溯源清单的发布包。

纯本地运行 · 不调用任何 AI · 确定性执行 · 只加注释，不改变软件功能。两种形态：

- **图形版 `MITNA盖章机.exe`**（Windows，拖拽即用，见下）
- **命令行 `mitna-seal.py`**（跨平台，Python 3 标准库）

## 图形版：MITNA 盖章机.exe（Windows，拖拽即用）

![MITNA 盖章机](gui/screenshot.png)

把**源代码文件或文件夹直接拖进窗口**，松开鼠标就自动盖章：

- 默认模式：不碰原文件，在同级目录输出 `<项目名>-mitna-<id>.zip`（含 `mitna-signals/` 与 `MITNA-PROVENANCE.json`）
- 勾选「直接改写原文件」：原地把许可头盖进源文件
- 「版权署名」「网站地址」两栏可改；也可以点「选择文件… / 选择文件夹…」

免安装、单文件（约 280 KB，依赖 Windows 自带的 .NET Framework 4.x，字体/logo/图标已内嵌在 exe 里）。源码在 `gui/Program.cs`，`gui/build.ps1` 一条命令即可用系统自带的 `csc.exe` 重新编译（需要 `assets/LexendZetta.ttf`、`assets/logo-256.png` 与 `gui/app.ico`）。exe 见本仓库 Releases。

### 界面外观

- **配色取自 logo**：主色 `#00E2FF` 青色、`#002F36` 深描边（窗口底色 `#001B20`、面板 `#002E37`、正文 `#E6FBFF`）。
- **Logo**：`assets/logo.svg`（矢量原件）→ `logo-448.png` / `logo-256.png` / `gui/app.ico`，同时是 exe 图标与窗口左上角图徽。
- **字体**：英文、数字与品牌字用 **Lexend Zetta**（`assets/LexendZetta.ttf`，SIL OFL 1.1，许可证见 `assets/LexendZetta-OFL.txt`）。
- **多语言**：按系统界面语言自动在 简体中文 / English / Français / Русский / Español / العربية 之间切换，其余语言回退英文；也可用 `--lang zh|en|fr|ru|es|ar` 手动指定。
- **字体回退说明**：Google Fonts 官方发布的 Lexend Zetta 只包含拉丁字形，不含中文、西里尔、阿拉伯字形，所以非拉丁文字会自动用系统字体显示（中文 → Microsoft YaHei UI，其余 → Segoe UI），标题/按钮/输入框不会被拉伸或乱码。
- 阿拉伯语界面保持从左到右的控件布局（整窗镜像会把 logo 和 "MITNA" 字标翻反），阿拉伯文字由系统 bidi 引擎正确连写、从右向左显示。

## 命令行用法

```bash
# 打水印并生成发布包（默认不修改原目录）
python mitna-seal.py seal ./your-project --holder "你的名字" --site-url https://example.com

# 只统计、不写文件
python mitna-seal.py seal ./your-project --dry-run

# 直接原地改写项目里的文件
python mitna-seal.py seal ./your-project --in-place

# 校验一个 zip 或目录里有哪些金丝雀
python mitna-seal.py verify ./your-project-mitna-xxxxxxxx.zip
```

## 它会做什么

1. **注入许可头 + 金丝雀**：给文本源文件（`.py .js .ts .tsx .java .cs .c .cpp .go .rs .html .md .bat .ps1 .sh …`）头部加 5 行注释：
   - `SPDX-License-Identifier: LicenseRef-MITNA-1.0`
   - `Copyright (c) <year> <holder>`
   - 许可说明 + 禁止 AI 用途提示
   - 该文件唯一令牌 `MITNA-CANARY-<uuid>-<sha1(相对路径)前8位>`
   自动适配 `#`、`//`、`--`、`/* */`、`<!-- -->`、`REM`、`'` 等注释语法，避开 shebang、`<?xml>`、`<!DOCTYPE>`、Markdown front matter。
2. **生成信号文件包 `mitna-signals/`**：`robots.txt`（屏蔽 40+ AI 爬虫 + `Content-Signal: ai-train=no`）、`ai.txt`、`.well-known/tdmrep.json`、`headers.txt`。
3. **生成 `MITNA-PROVENANCE.json`**：主金丝雀、每个文件的令牌、注入前后的 SHA-256。
4. **输出 zip**：默认写到项目同级目录 `<项目名>-mitna-<uuid前8位>.zip`。

## 规则与限制

- **幂等**：已包含 `MITNA-CANARY-` 或 SPDX 行的文件会跳过，不重复注入。
- **不动的东西**：二进制文件（含 NUL 字节或超过 1.5 MB）、无法按 UTF-8 解码的文件、`.json`、`.lock`、点文件，以及 `.git`、`node_modules`、`__pycache__`、`.venv` 等目录。
- **它不是防护罩**：LICENSE、水印、robots.txt 都拦不住铁了心的训练方，只能表达立场、留下可核对的证据（例如模型逐字吐出了你的金丝雀）。

## 参数

| 参数 | 默认 | 说明 |
|---|---|---|
| `--holder` | 脚本内默认值 | 版权行里的名字 |
| `--year` | `2026` | 版权年份 |
| `--site-url` | 空 | 部署后的站点根地址，写进 robots.txt 注释 |
| `--policy-url` | `<site-url>/LICENSE` | 写进 tdmrep.json 的 `tdm-policy` |
| `--canary` | 随机 uuid4 | 复用已有的 `MITNA-CANARY-<uuid>` |
| `--out` / `-o` | `<项目名>-mitna-<id>.zip` | 输出路径 |
| `--in-place` | 关 | 同时原地改写项目文件 |
| `--dry-run` | 关 | 只打印统计，不写文件 |
| `--no-signals` | 关 | 不生成 `mitna-signals/` |
# QuickTranslate · 划词／剪贴板翻译工具

Windows 剪贴板热键翻译，支持灵动翻译 API Key 和四引擎切换。

**作者：Ningwei (@JuneoXIE) 与 OpenAI Codex 协作开发。** 用户提出需求和测试反馈，OpenAI Codex 协助设计、实现、排错与打包。本仓库由 [@JuneoXIE](https://github.com/JuneoXIE) 维护，不是 OpenAI 官方产品。

## 下载与运行

**[下载当前 Windows 版本](https://github.com/JuneoXIE/QuickTranslate/releases/latest)** · Windows 10/11 x64，需系统 .NET Framework 4.8。

1. 启动后点击右下角托盘图标进入设置，填写灵动翻译 API Key。
2. 选中英文，**手动 Ctrl+C 复制**，再按翻译快捷键。首次默认 **Ctrl+T**，可改为 **Alt+T** 等。
3. 浮窗显示中文译文，可拖动、缩放、滚动和关闭。

## 功能与范围

- **目前支持 [灵动翻译 https://gg.ldfy.cc/](https://gg.ldfy.cc/) 的 API Key。**
- 浮窗可选择 DeepL、谷歌、有道、百度，默认 DeepL；这些引擎均通过灵动统一接口调用。
- 设置中查询四个引擎各自的字符余额，密钥使用 Windows DPAPI 当前用户加密保存。
- 可配置快捷键和可选开机自启动；错误红字提示。
- **未来计划拓展其他翻译 API，目前尚未实现。**

## 从源码构建

需要 Windows .NET Framework 4.8：
```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File source/build.ps1
```
输出 `QuickTranslate.exe` 和同名 config 到仓库根目录。

## 使用说明与验证边界

当前版本已取消自动取词和模拟复制，以手动 Ctrl+C 后读剪贴板为准。不监听剪贴板，不保存翻译历史；按热键会把剪贴板文本发给灵动服务，可能消耗额度。密钥不要提交到仓库。官方文档：https://gg.ldfy.cc/APIDocument 。模拟接口及配置检查已通过，未用真实密钥进行计费翻译验收。

详细说明见 [使用说明](docs/使用说明.txt)。这是截至 **2026-12-11** 的现有版本公开归档，本次发布未改动应用功能或重新编译 exe。

## License

原项目自编代码采用 **MIT**，详见 [LICENSE](LICENSE)。第三方模型、引擎及运行库保留各自许可证，不能据此统一重新授权。

## 作者与协作

- **Ningwei / [JuneoXIE](https://github.com/JuneoXIE)**：需求、反馈、项目所有者与维护者。
- **OpenAI Codex**：协作开发助手。

欢迎通过 Issues 反馈可复现问题；请勿上传 API Key、个人文档或其他敏感信息。

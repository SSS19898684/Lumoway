# 伴途 lumoway 1.0.2

我给自己做的 Windows 游戏攻略播放器。把 B 站攻略放在游戏旁边，按 **Alt + C** 就能暂停或继续，没听清时按 **Alt + X** 退回 5 秒，不用切出游戏。

[下载标准版（Windows x64，约 134 MB）](https://github.com/SSS19898684/Lumoway/releases/download/v1.0.2/Lumoway-1.0.2-win-x64.zip) · [所有版本](https://github.com/SSS19898684/Lumoway/releases) · [简明说明书](Source/使用说明.txt) · [反馈问题](https://github.com/SSS19898684/Lumoway/issues)

![我的旅程与攻略链接输入框](docs/journey-link.png)

## 第一次使用

1. 在 Windows 10 / 11 x64 上解压整个文件夹，双击 **伴途.exe**。标准版使用系统 WebView2，缺少时可选[自带 WebView2 的完整版](https://github.com/SSS19898684/Lumoway/releases/download/v1.0.2/Lumoway-1.0.2-offline-win-x64.zip)。观看在线攻略需要联网。
2. 在左侧选择游戏并启用配置。找不到游戏就用 **百搭小窗**。
3. 在「我的旅程」粘贴 B 站链接或 BV 号，点「开始探索」。用 **Alt + F11** 切换网页和画中画。

| 想做什么 | 默认按键 |
| --- | --- |
| 播放或暂停 | Alt + C |
| 后退或前进 5 秒 | Alt + X / V |
| 下一 P / 标记待补位置 | Alt + B / F9 |
| 显示或隐藏视频小地图 | Alt + F10 |
| 开关鼠标穿透 | Alt + F12 |
| 临时开关智能暂停 | Alt + ·（数字 1 左边的键） |

## 边玩边看

- **方向提示**。本地识别攻略语音，按讲解提示方向。可以放大视频小地图，也可以自己框选位置。
- **智能暂停**。已适配的游戏可按设置在战斗或菜单中暂停、淡出，回到探索时恢复。画面识别偶尔会误判，可用快捷键接管。
- **探索记录**。按游戏保存分 P 进度、标记、收藏和探索时长。手动跳过的分 P 仍可回头补。
- **百搭小窗**。其他游戏也能用全局快捷键、画中画和自定义小地图。打开「选择游戏窗口」，点选正在运行的游戏，切出游戏时就会收起四向文字和放大的视频小地图。
- 左侧七款游戏已预填进程名，通常无需修改。绿梦暂不支持智能暂停。

| 游戏设置 | 百搭小窗 |
| --- | --- |
| ![画中画和方向设置](docs/wind-settings.png) | ![小橘的百搭小窗](docs/orange-empty.png) |

<details>
<summary>查看快捷键设置</summary>

![可更改全局快捷键和快退时长](docs/shortcuts.png)

</details>

启动时会检查更新，确认后才会安装。个人设置、探索记录和浏览器登录数据在本机的 `App\Data` 里。分享时请发送下载链接，避免发送使用过的文件夹。

## 从源码构建

Windows x64 安装 .NET 8 SDK 和 WebView2，在 Windows PowerShell 中运行 `.\Build.ps1`，然后运行 `.\Package.ps1` 生成标准版。首次构建需要联网还原 NuGet 依赖。调试版可在 `Test\bin` 中运行 `.\GuideRunner.exe --theme-test` 和 `.\GuideRunner.exe --update-test`。

构建完整版需将微软 WebView2 固定版 159.0.4402.78 x64 CAB 放在 `DevTools\Portable\fixed.cab`，再运行 `.\Package.ps1 -Offline`。脚本会核对文件哈希和签名。

## 许可

伴途自己的代码使用 [MIT 许可证](LICENSE)。第三方组件、语音模型、游戏角色与美术素材不在本项目的 MIT 授权范围内，详见[组件及来源说明](Source/Notices/components.txt)。本项目与哔哩哔哩和各游戏厂商无隶属关系，不附带攻略视频。

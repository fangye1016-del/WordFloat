# 浮词 · WordFloat

Windows 桌面英语单词卡片。Rainmeter 负责显示，C# 负责词库、选择题与间隔复习。卡片固定在桌面右上角，优先使用副屏。打开应用时卡片会被遮挡，按 Win + D 可查看桌面。

## 下载和运行

1. 从 [Releases](https://github.com/fangye1016-del/WordFloat/releases) 下载 WordFloat-v1.0.0-Windows.zip，解压到一个独立、可写的文件夹。建议使用 Windows 10/11 x64 和 .NET Framework 4.8。
2. 双击 WordFloat.exe。首次启动需联网确认安装 Rainmeter 4.5.28 便携版，程序会核对下载文件的 SHA-256。若已经运行其他 Rainmeter 实例，请先退出。此版本独占同目录的 Rainmeter 文件夹。
3. 点击卡片顶部的「设置」选择词库、每日新词数、例句及切换方式。托盘中的浮词图标可恢复隐藏的卡片或退出程序。

## 学习和测试

- **学习** — 点击「我学过了」后，两天后安排首次复习。到期测试答错后，次日再考。答对后的间隔取决于熟练度和近期错误率。
- **测试** — 优先处理到期词，然后随机测试其余已学词，再进入未学词。自测不改变正式复习记录。
- **词库** — 内置六级、四级、考研和雅思词表，分别保存进度。自定义导入采用 UTF-8 文本，每行包含英文、一个制表符和中文释义，无表头。
- **数据** — 进度和自定义词保存在程序旁的 WordFloat.xml。升级前退出并备份此文件。首次安装完成后可离线学习。朗读依赖 Windows 系统语音。

## 从源码构建

在 Windows PowerShell 中进入仓库目录，执行以下命令。

~~~powershell
.\build.ps1
~~~

输出目录为 dist。程序首次运行时生成 Rainmeter 皮肤。默认卡片宽 474 像素，主要在双屏、150% 缩放环境下开发。独立发布包尚未在全新电脑上验证。

## 依赖与许可

词库来自 [KyleBing/english-vocabulary](https://github.com/KyleBing/english-vocabulary)，遵循 [BSD 3-Clause](Dictionaries/LICENSE)。cet.tsv、deck0.tsv、deck1.tsv、deck2.tsv 分别对应六级、四级、考研和雅思。第三方词表覆盖范围以实际收录为准。

[Rainmeter](https://github.com/rainmeter/rainmeter/releases/tag/v4.5.28.3936) 由程序从上游发行页获取，遵循其上游许可。词库许可证仅适用于词库。

# 可爱多麻将 · Keaiduo Mahjong

C# / Avalonia 11.3.12 四人离线麻将，同时提供 Windows 桌面版和 Android 版。

## 直接运行

- Windows：双击 `启动游戏.cmd`，或运行 `artifacts/win-x64/Qinghe.Mahjong.exe`。
- Android ARM64：安装 `artifacts/apk/android-arm64/com.keaiduo.mahjong-Signed.apk`。
- 安卓最低系统为 Android 7.0（API 24），当前 APK 为可安装试玩的 Debug 签名包。
- 打开程序后先显示欢迎页，点击“开始游戏”后才洗牌、发牌。

Android 安装包内置运行环境、中文字体、牌面、头像和音频，安装后即可离线游玩。
已在 Android 模拟器验证开局、牌桌和菜单，并通过 APK 签名和小屏布局校验。

## 安卓体验

- 打开后直接横屏，支持左右横屏翻转，使用沉浸模式隐藏系统栏。
- 牌桌占满可用区域；没有常驻的顶部栏、侧栏和装饰性底栏。
- 右上角菜单采用三列卡片，包含设置、玩法、牌友动态、提示、托管和重新开局。
- 菜单、设置等使用页面内弹窗，只有点击后才出现；打开弹窗时暂停电脑行动。
- 轻触选牌，再点击出牌；也支持双击直接出牌。
- 手机横屏检查覆盖 568×320、720×360、844×390，平板检查覆盖 1280×800。
- 应用进入后台时暂停对局并停止声音，回到前台后继续。

## 音效与报牌

音效默认开启，初始音量 70%。旧版没有音效版本标记的配置会迁移为开启；
用户之后手动关闭或修改音量的选择会保存，不会在每次启动时强制覆盖。

开局播放约半秒的洗牌、落牌和两声提示。设置中可选择清甜女声、活泼女声、清朗男声或沉稳男声，并试听“一万”。
另外包含全部 34 种牌的中文报牌：打出一万就播报“一万”，
打出九筒就播报“九筒”，字牌也有对应报牌。真人和电脑出牌均会播报。

普通摸牌声不会截断动作语音；开启声音时，电脑会等当前报牌结束再推进，
避免快速模式将牌名吞掉。设置中可以关闭声音、调节 0–100 音量和试听。

Windows 使用 WinMM，Android 使用 AudioTrack。
音量只缩放本应用的 PCM 样本，不修改系统音量。
牌碰撞与短旋律由程序合成。四套普通话语音分别由 Microsoft Xiaoxiao、Xiaoyi、Yunxi 和 Yunjian 合成并随程序打包。每套覆盖 34 种牌名和碰、杠、胡、自摸、流局。
未复制多乐麻将的原始音频；正常播放不需要系统安装中文语音包。

## 玩法与计分

- 136 张牌：万、筒、条、东南西北中发白，每种四张，不带花牌、不吃牌。
- 支持碰、明杠、暗杠、补杠、抢杠胡和杠后从牌尾补牌。
- 支持四面子一对将、门清七对、碰碰胡、清一色、自摸、杠上开花。
- 胡 > 杠 > 碰，同级按出牌者之后的座次优先，一炮一响。
- 每位玩家初始 1000 分，本次运行中累计；庄家胡牌连庄，其余情况轮庄。
- 平胡 1 番，七对加 2 番，碰碰胡加 1 番，清一色加 2 番，
  自摸加 1 番，杠上开花或抢杠胡再加 1 番，最多 6 番。
- 基础分 = `10 × 2^番数`；自摸三家各付一份，点炮由放炮者付三份。
- 杠不单独计分，流局及主动重开不计分。

这是一套休闲规则；没有实现吃牌、花牌、十三幺、立直、振听、
扎鸟、天胡地胡、多家同时胡牌或联网对战。

电脑只使用自己的暗手与公开牌，并根据对子、搭子、面子及听牌数量选择弃牌。
头像有 8 款小动物，每局随机选 4 个不同头像，牌桌、菜单和结算显示一致。

## 桌面操作

单击选牌，双击出牌，或选中后按 Enter；数字 1–9 可选前九张排序后的手牌。
合法时显示碰、杠、胡按钮；点击“过”或按 Esc 过牌。
“提示”提供弃牌建议，“开启托管”交给电脑自动操作。

设置保存到应用本地数据目录。Windows 路径为
`%LOCALAPPDATA%/QingheMahjong/settings.json`，Android 位于应用私有数据目录。
损坏的配置会恢复默认值。

## 工程结构

```text
src/Mahjong.Core/           独立牌型、回合、AI、计分引擎（net10.0）
src/Mahjong.App/            共用的 MainView、牌桌、弹窗、音效及内嵌资源（net10.0）
src/Mahjong.Desktop/        桌面入口和窗口（net10.0）
src/Mahjong.Android/        横屏 Activity、原生音频、主题、图标（net11.0-android37.0）
tests/Mahjong.Checks/       规则与 300 局全自动模拟
tests/Mahjong.LayoutChecks/ 桌面/手机布局、菜单、输入及声音检查
tools/                     可选的音频/字体生成和 APK 检查工具
artifacts/win-x64/          Windows 发布程序
artifacts/apk/android-arm64/安卓 APK 与验证结果
```

## 构建和验证

Windows 和共享库需要支持 .NET 10 的 SDK；Android 使用 .NET 11 SDK、
Android 工作负载、API 37 SDK 和 JDK 21。

```powershell
# 桌面编译、规则/UI 检查和 Windows 发布
.\build.ps1

# 生成可安装的安卓 ARM64 Debug APK
.\build-android.ps1

# 校验 APK 签名、横屏配置、ZIP 及原生库对齐
.\verify-android.ps1
```

Android 工具链路径可通过 ANDROID_HOME / JAVA_HOME、
`android-build.local.json` 或命令参数指定：

```powershell
.\build-android.ps1 -AndroidSdkDirectory "D:\Android\sdk" -JavaSdkDirectory "D:\Java\jdk-21"
```

本机使用现有工具链，不更改全局环境变量。生成的
`android-build.local.props` 仅用于本机 IDE/MSBuild，不进入版本控制。
Debug 密钥位于 `artifacts/keys`，保留该密钥可继续安装后续同签名调试更新。
正式商店发布需使用自己的正式签名流程。

Android 显式使用 SkiaSharp 3.119.4 及其 HarfBuzz/Android 原生资源，
以支持 16 KB 页面。APK 的校验结果见输出目录 `verification.json`
及 `验证说明.md`。静态校验与共享界面测试不代替真机测试。

手动试听 Windows 原生音频：

```powershell
dotnet run --project tests/Mahjong.LayoutChecks -c Release -- --audio-smoke
```

音效与字体已打包；普通构建不运行生成工具。
重新生成时可使用 `tools/generate_female_voices.py` 和 `tools/generate_voice_styles.py`、
`tools/generate_audio.py`（Python + NumPy）和
`tools/subset_fonts.py`（Python + fontTools，需原始 Noto 字体）。

## 资源来源

玩法与分层组织参考 [xiyoufang/mahjong](https://github.com/xiyoufang/mahjong)，
规则引擎和界面以 C# 独立实现，没有复制该项目的源码及美术资源。

正面采用 [kobalab/Majiang](https://github.com/kobalab/Majiang) 的 MIT 牌图，
固定提交 `bc4fc6a14b340daa811a8c2079aaed4ae4cc5ce5`。
保留原始图片，绘制时去掉原图外框并等比放入现有立体牌身。
绿色“福”字牌背保持原样；红中、发财、白板已独立映射到正确牌图。

中文 UI 字体使用重命名为 Keaiduo Sans 的 Noto Sans CJK SC 子集，
遵循 SIL Open Font License 1.1。字体已随应用打包，避免安卓缺字。
来源、哈希及完整许可见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)。

代码采用四空格缩进、Allman 大括号和块级 namespace，
namespace 内再缩进一级，并保留关键规则的中文注释。

## 开源许可证

本项目的原创程序代码采用 [GNU 通用公共许可证第 3 版](LICENSE)，仅适用第 3 版，SPDX 标识为 `GPL-3.0-only`。

第三方牌面图像和字体继续适用各自的许可证，见 [第三方声明](THIRD_PARTY_NOTICES.md)。

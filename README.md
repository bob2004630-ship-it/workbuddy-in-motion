# WorkBuddy In Motion · 默契伙伴启动器

给你的 WorkBuddy 桌面客户端加一段 **8 秒原生 WPF 开场动画**：点原来的图标 → 播一小段片子 →
你已经在后台准备好的工作台自己递上来。

不是网页动画，不是 Electron 壳，不改客户端一个字节。就一个 100 KB～4 MB 的单文件 EXE。

![初见](screenshots/01-hello.png)

| | |
|---|---|
| ![并肩](screenshots/02-greeting.png) | ![行动](screenshots/03-actions.png) |
| ![就绪](screenshots/04-logo.png) | 四幕：初见 → 并肩 → 行动 → 就绪 |

---

## 它是什么

四幕、约 8 秒（可按节奏表调整）：

1. **初见**　单线从下巴起笔，勾出猫耳与头形 → 双眼淡入 → 轻眨一次 → `Hey <你的英文名>` + `你的工作搭子来啦`
2. **并肩**　按系统时间自动问候（夜深了 / 早上好 / 中午好 / 下午好 / 晚上好 + 你的名字）＋ 随机陪伴短句 ＋ 一条青绿呼吸曲线
3. **行动**　一根连续笔迹依次勾出 **文档 → 折线图表 → 对勾**，笔尖带星尘，下方 `从想法  到成果` / `THINK PLAN DELIVER`
4. **就绪**　三个符号化作 **55 颗粒子**，沿贝塞尔弧线落到真实 Logo 轮廓上 → 官方青绿方块浮现 → 结语 → 呼吸/眨眼等待 → 画面溶解

**技术底线**

* 原生 WPF + **C# 5.0**，只用 Windows 自带的 .NET Framework 4.x 编译器（`csc.exe`），无 SDK、无 NuGet、无 WebView2、无 Node
* 手写路径全部是**冻结的 `StreamGeometry`**，运行期只用 `StrokeDashOffset` 一个 double 驱动显影，零几何重建
* 粒子是固定对象池，只动 `TranslateTransform / ScaleTransform / Opacity`，不触发布局
* 全程**没有 `BlurEffect` / `DropShadowEffect`**
* 零开机自启、零常驻、零托盘、零注册表、零注入、零修改官方文件
* 动画播完就退出，不留进程；`Esc` / 空格 / 单击任意位置立刻跳过

---

## 快速开始（3 步）

要求：Windows 10/11（自带 .NET Framework 4.6+），PowerShell。

```powershell
# 1) 编译（产物 dist\WorkBuddyLauncher.exe）
powershell -ExecutionPolicy Bypass -File build.ps1

# 2) 先看效果：只播动画，不启动客户端、不动任何快捷方式
dist\WorkBuddyLauncher.exe --preview

# 3) 把「你实际在点的那个 WorkBuddy 快捷方式」指过来
powershell -ExecutionPolicy Bypass -File install.ps1 -DryRun   # 先看计划
powershell -ExecutionPolicy Bypass -File install.ps1 -ShortcutPath "C:\你的路径\WorkBuddy.lnk"
```

> `-ShortcutPath` 就是你要点的那一个 LNK（桌面、开始菜单、DeskBox / 腾讯桌面整理 / 各种收纳工具的
> 分组目录都行）。**不指定**时脚本只在桌面找，找不到才新建一个；指定了就是「就地改写这一个」，
> 名称、图标、所在文件夹、收纳工具里的位置全都不变。

恢复原样：

```powershell
powershell -ExecutionPolicy Bypass -File restore.ps1
```

改动前的原始属性备份在 `backup\`（`*.lnk` + `map.txt` 记录原始绝对路径），`restore.ps1` 按记录
精确还原，可重复执行。

---

## 只想改内容？只改一个文件

**`src/Customize.cs`** —— 名字、全部中英文文案、品牌配色、关键节奏都在里面，按注释改完重新
`build.ps1` 即可。

```csharp
public const string OwnerName      = "康";        // 中文名 → 早上好  康
public const string OwnerNameLatin = "Kang";      // 英文名 → Hey Kang
```

* 改配色：`Palette` 段（纸白画布 / 墨绿正文 / 品牌青绿 / Logo 底色）
* 改文案：`Texts` 段（问候、陪伴句、第三幕标题、第四幕结语）
* 改节奏：`Rhythm` 段（几秒开始拉起客户端、最后一幕至少停留多久、最长等多久）
* 更细的分镜在 `src/WorkBuddyLauncher.cs` 的 `Scene.Update()`，每一幕都有 `==== ACT x ====` 分隔注释

写作约定（决定画面气质，别忽略）：

1. 文案里**不要**逗号 句号 感叹号 —— 靠空格和留白呼吸
2. 中文词组之间用**两个半角空格**，如 `今天的工作  我们一起完成`
3. 英文副句用全大写短句，字母间距由程序自动加

---

## 运行参数

| 参数 | 作用 |
|---|---|
| *(无)* | 播放动画 → 第 5.40s 错峰拉起 WorkBuddy |
| `--preview` | 只播放，**绝不**启动目标、不动快捷方式 |
| `--preview --loop` | 循环播放，设计调试用 |
| `--skip` | 不播动画，直接启动 WorkBuddy |
| `--reduced-motion` | 减粒子 / 减缩放悬浮，改用柔和淡入淡出 |
| `--debug` | 把帧耗时、启动过程、异常写进 `logs\`（不弹控制台） |
| `--target "D:\path\WorkBuddy.exe"` | 手动覆盖自动探测的启动目标 |
| `--capture [--capture-dir DIR]` | 离屏渲染 18 张 PNG（1360×960），用于校对每一幕 |

---

## 启动与就绪检测（这是最容易被误解的部分）

* **错峰启动**：动画播到 5.40s 才 `Process.Start` 真实客户端，避开 Chromium 冷启动抢占
  手写/粒子那几幕的 CPU；`Process.Start` 不阻塞 UI 线程，保留官方工作目录与更新机制。
* **就绪检测**：用 `EnumWindows` 找窗口，要求 可见 + 尺寸 ≥ 700×460 + 标题含 `WorkBuddy` +
  进程名含 `WorkBuddy`（排除自己）+ 能响应 `WM_NULL`（250ms），**连续两次命中**才认为就绪。
* **已就绪则提前收尾**：客户端本来就在跑时，最后一幕停在 6.60s 就走，不让你干等 8 秒。
* **最长等 25 秒**：超时也正常淡出退出，不会白屏困住你。
* **路径失效自动重探**：`target.txt` → 常见安装位置 → `D:\<厂商>\versions\*` 最新版本目录，
  并排除自己与卸载程序，避免递归启动。官方更新换目录后仍能找到。
* **单实例**：短生命周期 Mutex 防止连点两下出现两个动画。

---

## 实测性能

本机（100/120Hz 屏，`--preview --debug`，全屏）：

```
frames=880  avg=10.38ms  fps≈96  median=9.97ms
p95=12.63ms  p99=20.63ms  max≈90ms（首帧窗口/D3D 初始化）
>16.67ms 的帧占比 = 1.9%   working set 253MB   退出后无残留进程
```

经桌面快捷方式真实启动（客户端已在运行）：

```
client ready 4.21s → launched target 5.48s → dissolve 6.61s
avg 10.16ms  p95 12.34ms  p99 16.40ms  >16.67ms 0.9%
post_launch_avg 10.44ms（拉起客户端当帧没有尖峰）
```

> 这些是**一台机器上的实测值**，不是承诺。掉帧主要发生在窗口创建首帧；
> Chromium 真正冷启动的瞬间没有测到，所以**不宣称零卡顿**。

---

## 已知限制（照实说）

1. 只检测「主窗口已出现且稳定响应」，**Electron 内部的业务首屏加载无法可靠探测**。
   若客户端仍在校验/加载，可能短暂露出它自己的加载画面 —— 不能承诺 100% 无缝。
2. 窗口是**不透明**全屏（为了保住硬件加速），所以收尾是「画面溶解为纸白再关窗」，
   不是真的透出后面窗口的透明转场。
3. 只在**主显示器**全屏，不遮挡副屏。
4. 全屏期间会抢焦点；`Esc`/space/单击立即跳过，Alt+Tab 里不显示它（`ShowInTaskbar=False`）。
5. 首帧有一次约 70–120ms 的窗口创建抖动。
6. 若系统禁用了硬件加速，动画仍能播，但会更慢（WPF 软件渲染回退）。
7. 字体：仓库不带字体文件。没放字体时中文用系统雅黑；放了就嵌进 EXE 并在运行时释放到
   `%LOCALAPPDATA%\KangLaunchers\WorkBuddy\cache\`（换字体后删掉该文件即可重新释放）。

---

## 常见问题

**Q：点图标没反应 / 还是原来的界面？**
A：你点的可能不是被改写的那一个。用 `install.ps1 -ShortcutPath "<那个 LNK 的完整路径>"` 指准它；
    或先 `dist\WorkBuddyLauncher.exe --preview` 确认 EXE 本身能跑起来。

**Q：图标变成白纸 / 通用图标？**
A：图标取自启动器 EXE 内嵌的官方图标组。若资源管理器缓存旧图，重启 explorer 即可。

**Q：能不能每次开机自动播？**
A：本项目的立场是**不**做开机自启、不做常驻。它只在「你点图标」时出现。

**Q：官方客户端更新后失效？**
A：不会。启动器每次运行都会重新探测官方入口；快捷方式指向的是启动器本身，不随版本目录变化。

**Q：想彻底删掉？**
A：`restore.ps1` 还原入口，然后删掉整个启动器目录即可。它不在官方安装目录里。

---

## 目录结构

```
workbuddy-in-motion/
  build.ps1              一键编译（只用系统自带 csc.exe）
  install.ps1            入口配置（-ShortcutPath / -IncludeStartMenu / -DryRun / -Force）
  restore.ps1            一键还原（按 backup\map.txt 精确回滚）
  src/
    Customize.cs         ★ 改这个：名字 / 文案 / 配色 / 节奏
    WorkBuddyLauncher.cs 实现：四幕时间轴、几何、粒子、启动与就绪检测
  assets/
    app.manifest         asInvoker + system DPI 感知
    workbuddy.ico        官方图标组（16–256 共 11 个尺寸）
    workbuddy-logo.svg   官方 App 标志矢量（猫咪 + 青绿圆角方块）
    workbuddy-app-icon.svg / workbuddy-cat-icon.svg
    fonts/               放你自己的中文字体（可选，见目录内 README）
  screenshots/           四幕截图
  dist/                  编译产物（未提交）
  backup/                快捷方式备份（未提交）
```

---

## 许可与品牌声明

* **代码**：MIT，见 `LICENSE`。你可以自由改名、改文案、改配色、二次发布。
* **WorkBuddy 名称、猫咪图形、官方配色与图标**：版权与商标归**腾讯**所有。本仓库只把它们
  用于「个人电脑上的启动器外观」，不含任何官方代码，也不代表官方立场，**不得用于商业用途**。
  要商用请换成你自己的品牌素材（改 `src/WorkBuddyLauncher.cs` 里的 `CatPathData` /
  `EyePathData` 与 `assets\workbuddy.ico`、`assets\*.svg`）。
* **字体**：不随仓库分发，请自行准备并遵守其授权（详见 `assets/fonts/README.md`）。

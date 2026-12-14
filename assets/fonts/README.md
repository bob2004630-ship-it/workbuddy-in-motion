# assets/fonts

这个目录放**你自己准备的中文字体**（可选）。

* 放进去：`build.ps1` 会把 `*.ttf` 里指定的那一个嵌进 EXE，运行时释放到启动器自己的
  `cache\` 目录再用 `FontFamily` 免安装加载。
* 不放：编译照样成功，中文回退到系统 `Microsoft YaHei UI`，其它效果完全不变。

## 默认期望的文件名

```
assets/fonts/canger-shuyuan-w05.ttf
```

（仓耳舒圆体 W05。它只是作者自用的选择，你完全可以换别的圆体/黑体。）

## 换成别的字体

1. 把 TTF 放进本目录，改 `build.ps1` 里的 `$Font` 路径；
2. 改 `src/WorkBuddyLauncher.cs` 的 `Fonts` 类里 `cand` 数组，第一项写字体**内部族名**
   （不是文件名）。用下面这段命令看真实族名：

```powershell
$b = [IO.File]::ReadAllBytes("你的字体.ttf")
# 或更省事：双击安装后用
[System.Drawing.Text.PrivateFontCollection]::new()  # 不方便就装个 FontForge 看 name 表
```

程序会自校验：只有 `Typeface.TryGetGlyphTypeface().FontUri` 确实指向释放出来的那个文件时才采用，
否则依次回退 `TsangerShuYuanT W05` → `仓耳舒圆体` → 系统雅黑，并在 `--debug` 日志里写明用了哪个。

## 为什么仓库里不带字体

字体版权各有各的规矩，仓库不自带、不转发，避免给你添麻烦；请自行准备并只在本地构建。

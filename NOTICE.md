# NOTICE · 品牌素材与第三方说明

## 1. 品牌素材

本项目的**源代码**以 MIT 许可发布，但下列内容**不属于** MIT 授权范围：

| 内容 | 位置 | 权利归属 |
|---|---|---|
| “WorkBuddy” 名称与标识 | 全部 | 腾讯 |
| 猫咪图形（轮廓、双耳、面罩镂空、双胶囊眼） | `src/WorkBuddyLauncher.cs` 的 `CatPathData` / `EyePathData`、`assets/workbuddy-logo.svg` | 腾讯 |
| 官方青绿渐变配色 | `src/Customize.cs` 的 `Palette.LogoTop/Mid/Bottom` | 腾讯 |
| 应用图标组 | `assets/workbuddy.ico`（16/20/24/28/32/40/48/64/96/128/256） | 腾讯 |

来源说明：这些矢量与图标是在**作者本机已安装的官方客户端**中只读提取的
（`resources/app.asar` 内的 `renderer/assets/logo-workbuddy-*.svg`，以及 `WorkBuddy.exe` 的
`RT_GROUP_ICON` 资源组），仅用于在**本机**复现启动器外观。

**这意味着：**

* 你可以把本项目用于自己电脑上的个人定制；
* 请不要把品牌素材用于商业产品、不要暗示官方授权或官方背书；
* 若要公开发布衍生作品，建议替换成自己的标志与配色（替换点见 README「许可与品牌声明」）。

本项目不包含、不调用任何腾讯官方代码，也未修改客户端任何文件。

## 2. 字体

仓库**不包含**任何字体文件。`assets/fonts/` 仅有一个说明文件。
作者本机使用的是「仓耳舒圆体 W05」，是否可嵌入、可分发请自行核对其授权。
未放置字体时程序自动使用系统 `Microsoft YaHei UI`，功能完全正常。

## 3. 第三方组件

无。仅依赖 Windows 自带的 .NET Framework 4.x（`WindowsBase` / `PresentationCore` /
`PresentationFramework` / `System.Xaml` / `UIAutomation*`）。

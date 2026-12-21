# 糯糯 · Windows 桌宠

糯糯是一只住在 Windows 桌面上的毛绒小伙伴。她会抱着饭盆搬家、偷偷刷手机，也会坐在你选的窗口旁边陪你玩游戏。

**[下载 Windows x64 便携版](https://github.com/Rab19C/Nuonuo/releases/download/v1.3.3/Nuonuo-v1.3.3-win-x64.zip)** · [使用说明](https://github.com/Rab19C/Nuonuo/blob/v1.3.3/dist/v1.3.3/使用说明.txt) · [反馈问题或许愿新玩法](https://github.com/Rab19C/Nuonuo/issues/new)

适用于 Windows 10 / 11 x64，需要 .NET Framework 4.8。解压后双击 Nuonuo.exe，无需安装。升级前请退出旧版。

> [!WARNING]
> **第一次玩，建议右键饭盆选「一键投喂 10 份」。** 拖入饭盆会移动原件。糯糯吃掉的文件和整个文件夹会进入 Windows 回收站。再次启动时会补算离线进食，可能一次移走多份文件。请勿投喂重要资料。

![糯糯的日常](dist/nuonuo-preview.gif)

## 和糯糯一起玩

- **搬家**　按住糯糯拖到另一块屏幕，松手后她会回去搬饭盆。滚轮可以调整大小。
- **陪伴模式**　右键糯糯，选择一个已打开的窗口。她和饭盆经过画面时，你仍能操作窗口。窗口最小化后她会先自己玩，还原后再回来。
- **自由活动**　糯糯会玩游戏、吃饭、睡觉。想让小电视播放自己的录屏，可以按使用说明打开游戏视频文件夹。

![糯糯搬饭盆](dist/nuonuo-carry.gif)
![糯糯的小电视](dist/nuonuo-videos.gif)

## 从源码构建

在 Windows x64 上用 PowerShell 进入仓库根目录，运行以下命令。程序会生成在 dist/Nuonuo.exe。

~~~powershell
.\build.ps1 -Test
~~~

[提交反馈](https://github.com/Rab19C/Nuonuo/issues/new) 时，可以附上系统版本、糯糯版本、复现步骤和预期效果。截图前记得遮住私人信息。

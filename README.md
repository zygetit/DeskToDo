# DeskToDo

DeskToDo 是一个轻量的 Windows 桌面待办工具。把需要跟进的文件、文件夹或快捷方式拖进列表，之后双击条目即可打开目标。

当前开发版为 **0.0.2**，新增主列表文件名搜索。

## 快速开始

打开 [DeskToDo.exe](V0.0.2/dist/DeskToDo.exe) 的文件页面，点击 **Download raw file** 下载，然后双击运行。需要 Windows 上的 .NET Framework 4.8 或 4.8.1。程序无需安装或管理员权限，列表数据保存在 `%LOCALAPPDATA%\DeskToDo`。

## 主要功能

- 拖入文件、文件夹和快捷方式，支持调整顺序和修改显示名称。
- 按 Ctrl+F 查找文件名或显示别名，输入即筛选，按 Esc 恢复完整列表。
- 主列表最多 100 条。通过列表打开文件时，会记录当天的更新时间。
- 最近删除保留最新 30 条，支持打开、还原和确认后永久移除记录。源文件会保留。

## 源码与构建

- [C# WinForms 源码和构建脚本](V0.0.2/src)
- [使用说明书](V0.0.2/docs/DeskToDo-使用说明书-2026-12-12.pdf) · [已有架构图](V0.0.1/docs/DeskToDo-架构图-2026-11-23.svg)

在 Windows 的 PowerShell 中，从仓库根目录运行：

```powershell
.\V0.0.2\src\build.ps1
```

编译结果位于 `V0.0.2\dist\DeskToDo.exe`。

## 使用许可

DeskToDo 仅授权个人非商业自用，可以修改和编译后自行使用。发布或分发原版、修改版及其可执行文件，或将其用于商业目的，均须事先获得版权方书面许可。详见 [个人非商业使用许可](LICENSE)。

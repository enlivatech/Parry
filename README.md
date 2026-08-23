# Parry

Windows 上的 PopClip 风格划词工具条：选中文字后弹出不抢焦点的动作条。

## 下载

Windows 10/11 64 位，解压即用，无需安装 .NET：

- [最新版](https://github.com/enlivatech/Parry/releases/latest)
- [Parry 0.1.0](https://github.com/enlivatech/Parry/releases/download/v0.1.0/Parry-0.1.0-win-x64.zip)

解压后运行 `Parry.exe`。托盘图标可打开设置、测试窗口，也可勾选开机启动。

## 开发

```powershell
dotnet run
```

发布自包含单文件：

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=None -p:DebugSymbols=false -o dist\Parry-0.1.0
```

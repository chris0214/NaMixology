# 接入自己的地图

先备份目标工程，确保 Unity 和 VRChat Worlds 版本一致。保留你原有的场景和世界绑定。

1. 复制完整的 `Assets/NocturneVR`、`Assets/SerializedUdonPrograms` 以及对应的 .meta 文件。目标已有同名文件时，先比对版本和 GUID。无需替换自己工程的 ProjectSettings 和 Packages。
2. 如需重新生成器皿，将 `GarnishStudio/Build` 放在目标工程根目录下的相同位置。这里存有备料盒使用的 Stock.bin 和 Index.tsv。
3. 拖入 `Assets/NocturneVR/Lustre Bar.prefab`，让根节点对准桌面，保持缩放为 1。桌面和地面应有碰撞体，LocalBar 的 Surface Layers 应包含它们所在的层，排除手持物和玩家。默认使用 Default 和 Environment。
4. 在同一场景放多座吧台时，运行 **Nocturne → 检查吧台独立贴图**。向其中一杯倒酒，确认另一座吧台未变化。每座吧台的六张 128³ 体积贴图约占 96 MiB。
5. 保存场景，用 ClientSim 测试拿取、量酒、倒酒和单杯清洗。再在自己的私有测试实例里分别检查桌面和头显操作。

## 在仓库副本中自检

在恢复依赖后关闭该副本的 Unity 窗口，在根目录用 PowerShell 运行以下命令，路径按实际安装位置修改。

```powershell
$editor = Join-Path $env:ProgramFiles 'Unity\Hub\Editor\2022.3.22f1\Editor\Unity.exe'
.\Check.ps1 -Unity $editor
```

脚本使用 DX11 先导入，再验证内置配方与原料、四种杯型、冰和酒饰、撤销重做、资产读写及草稿恢复。运行中会创建和清理临时配方。日志在 `Builds/Checks`，预览截图在 `Builds`。测试针对默认器皿和内置配方，不上传地图。

[返回首页](../README.md)

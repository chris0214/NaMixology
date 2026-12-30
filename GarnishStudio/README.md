# 修改酒饰模型

拿现成的吧台做地图，或只是[换杯型](../docs/studio.md)，都可以直接用仓库里的模型。这里的脚本用于修改果片缺口、果皮卷曲、酒签形状等细节。

## 需要准备什么

- 脚本使用 Houdini 22.0.368 和 Blender 4.3.2 制作。下面假设命令行能找到 `hython` 和 `blender`。工作目录为 `GarnishStudio`。
- [下载清单](CC0/manifest.json)每条依次列出文件名、来源页和 SHA-256。重建 Blender 场景需要五个 GLB，重做贴图还需要四份 1K 压缩包。按清单命名放到 `CC0` 下，先用 `Get-FileHash .\CC0\*` 核对原件。[酒饰素材记录](../Assets/NocturneVR/Botanicals/SOURCES.md)列出了各自的用途。
- 仓库保留脚本、导出数据和 Unity 资源。原始下载件以及含本机路径的制作文件不随包分发。

## 从脚本生成制作文件

**先另存手工修改。** `--rebuild` 会覆盖对应的制作文件和导出数据。只改 Blender 网格时，保留已有的 18 份柑橘几何数据即可，跳过第一行。

```powershell
hython .\citrus.py --rebuild
blender --background --factory-startup --python-exit-code 1 --python .\arrange.py -- --rebuild
```

打开生成的 `Citrus.hip` 调整 12 款果片和 6 款果皮，运行 `hython .\citrus.py --read` 导出，再重建 Blender 场景。若直接编辑 `Garnishes.blend`，保留物体名、原点、UV 和面角颜色属性 `Garnish`。保存文件后运行下面的命令。

```powershell
blender --background --factory-startup --python-exit-code 1 --python .\arrange.py -- --read
blender --background --factory-startup --python-exit-code 1 --python .\arrange.py -- --read --verify
```

回到 Unity，退出播放模式，在 **Nocturne → 吧台器皿 · 杯型与瓶型** 点 **生成并更新 Lustre Bar**。检查杯沿插入深度和摆盘高度。

[编号表](catalog.py)里有 60 款酒饰。四种杯边各有半圈和整圈，所以最终有 64 个网格。运行时按编号识别酒饰，改顺序也要改对应的脚本和测试。

只有重做材质和双语铭牌时才需要 `hython .\prepare.py`。它用到 Pillow、华文中宋和 Palatino Linotype，会重写贴图及下载清单，运行前请备份。单独重绘备料盒文字可运行 hython .\prepare.py --lettering-only。

[返回吧台](../README.md)

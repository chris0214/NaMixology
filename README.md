# NaMixology

在 Unity 里试一杯酒，再把原料带进自己的 VRChat 世界。项目包含 **Nocturne 调酒台** 和 **调酒实验室**。保留 Nocturne 菜单和资源路径，方便已有工程继续使用。

![调酒实验室中按顺序倒出的龙舌兰日出](docs/images/sunrise.png)

**Windows 桌面 / PCVR · 本地交互**。同一房间的玩家各自使用独立的吧台，其他人看不到你的操作。当前没有多人同步或 Quest 一体机版本。仓库不含测试地图、世界绑定和 SDK 安装文件。

## 第一次打开

1. 下载仓库 ZIP 并解压，或克隆仓库。在 [VRChat Creator Companion](https://vcc.docs.vrchat.com/vpm/) 中用 **Add Existing Project** 添加包含 `Assets`、`Packages`、`ProjectSettings` 的目录。
2. 在 **Manage Project** 恢复依赖。测试使用 Unity **2022.3.22f1**、VRChat Worlds / Base **3.10.6**、Windows DX11。版本见 [VPM 清单](Packages/vpm-manifest.json)。
3. 打开工程，等待导入和编译完成。选择 **Nocturne → 调酒实验室**，无需打开场景或进入播放模式。下次也可以双击根目录的 `Open-Studio.cmd`。若 Unity 装在自定义路径，先从 Hub 打开工程再双击。

## 试一杯龙舌兰日出

打开配方，选「龙舌兰日出」，点 **依次倒入**。观察橙汁下方形成的红色渐变。点 **记录 A**，把石榴糖浆从 15 mL 改到 8 mL，再点 **查看 A** 对比。点 **保存** 时给副本取个名字，原版会保留。

要在自己的场景里使用，拖入 [Lustre Bar.prefab](Assets/NocturneVR/Lustre%20Bar.prefab)，选中它后点 **应用到调酒台**。这一步配置瓶位。进地图仍要手动量酒、加冰和装饰。接入前请先看[迁移说明](docs/development.md)。

![吧台上的四杯酒](docs/images/drinks.png)

| 想试什么 | 操作说明 |
| --- | --- |
| 调整配方、保存草稿、换杯型 | [调酒实验室](docs/studio.md) |
| 量酒、摇和、滤冰 | [量酒器和摇壶](docs/barware.md) |
| 夹冰、冲洗、单件归位 | [冰站与清洗](docs/ice.md) |
| 挂果片、串酒签、做杯边 | [酒饰备料盒](docs/garnishes.md) |
| 修改酒饰模型 | [建模与导出](GarnishStudio/README.md) |
| 安装到已有世界、运行检查 | [接入和自检](docs/development.md) |

反馈问题时，请写清使用的版本、杯型、配方、操作顺序和预期结果。附上实际画面或第一条控制台报错会更容易复现。请隐去账号、私有世界地址和本机路径。

## 作者与许可

**克里斯提亚娜/椰果柠檬冰茶** · 原创代码使用 [MIT](LICENSE)，原创美术使用 [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)。第三方素材请看[来源和署名](NOTICE.md)。

# Beyond the Walls · 墙外的星露谷

《星露谷物语》单人中文剧情扩展。v0.1 是北山营地的技术试玩版，包含一张地图、一位原创测试访客和一份补给委托。正式角色、远征、战斗与多人模式留在后续版本。

## 安装与试玩

本版在 Windows、《星露谷物语》1.6.15、SMAPI 4.2.1 上测试。基础内容包由 SMAPI 核心直接读取，无需 Content Patcher。

1. 退出游戏，备份准备试玩的农场。将 `dist/BeyondTheWalls-0.1.0.zip` 中的 **BeyondTheWalls** 和 **BeyondTheWalls.Base** 两个文件夹并排放入游戏的 `Mods` 目录。两个文件夹内应各有一份 `manifest.json`。
2. 用 SMAPI 启动，进入单人农场。查看信箱里的《山里的红旗》，或按 **F8** 查看方向和当前委托。
3. 到山里木匠家的正门，向右六格、向下三格。靠近车库前的红旗木牌，按互动键进入营地。
4. 和阿榆交谈。可以听完初遇后再交谈，也可以选择“直接谈补给”。接下委托，带来 **3 份防风草**。不限品质，没有期限，确认后优先使用低品质作物。
5. 沿营地南侧小路走出，或在出口右边的木牌旁互动。回农场睡一晚，次日查看《山路上的热汤》，再去找阿榆听听修路队的消息。

晴天上午阿榆在营地中间，中午到东侧，傍晚或下雨时到西边帐篷前。SMAPI 控制台命令 `btw_status` 查看进度，`btw_return` 可从营地返回山路。试玩版使用 F8 进度提示，委托不出现在原版任务日志中。

## 构建

安装有 .NET 9 SDK 的开发机可在项目根目录运行以下 PowerShell 命令。核心目标框架为 net6.0，直接引用本机游戏和 SMAPI 程序集。首次还原可能需要联网。安装位置不同可传入 `-GamePath`。

```powershell
.\build.ps1 -Test
.\build.ps1 -Test -GamePath 'D:\Steam\steamapps\common\Stardew Valley' -ModsPath '.local\PreviewMods'
```

第一条命令编译、检查并打包。第二条还会部署至项目内的独立模组目录。**独立模组目录不隔离存档**，试玩时请另建测试农场。构建不会自动安装到游戏目录。发布包是本地构建产物，未纳入 Git。

## 增加一份补给委托

在 [requests.json](content/Base/requests.json) 末尾添加唯一且固定的 `Id`、物品的 `ItemId` 和正整数 `Quantity`。在 [中文文本](content/Base/i18n/default.json) 中添加同一编号的 `offer`、`need`、`confirm`、`letter`、`thanks` 五项。可参考 [土豆测试委托](tests/fixtures/second.json)。按配置顺序推进，上一封回信送达后开放下一份。已有编号用于存档和信件，发布后请保持不变。

地图和像素资源已包含在仓库中。只有重新生成美术资源时才需要 Python、Pillow 和 `python tools/art.py`。重新生成会覆盖 `content/Base/assets` 中的对应文件。

## 进度与兼容范围

- [实现路线与执行记录](Design/实现路线.md)
- [v0.1 环境与验收记录](Design/v0.1验收.md)
- [可扩展设计](Design/可扩展设计.md)

本版没有验证多人或改造山区地图的大型扩展。若其他模组移动了木匠家或占用了入口，可能需要调整位置。保留卸载前的存档备份，离开营地、读完来信再退出游戏。完全移除本版内容可退回安装前的备份。

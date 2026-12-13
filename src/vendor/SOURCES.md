# 文件来源

- 本版使用 Stracker’s Loader 加载原生 DLL。前置从作者页面单独下载 https://www.nexusmods.com/monsterhunterworld/mods/1982?tab=files
- 参考数据结构 https://github.com/Fexty12573/SharpPluginLoader/tree/3.1.0/SharpPluginLoader.Core/SaveData 。本版未打包 SharpPluginLoader。
- Steam 15539686 布局参考 https://github.com/OneAutumnMango/AutoLoadoutMHWorld/blob/8d4dd1547c63c8226e0077879acb30076f97158d/docs/NOTES.md
- 当前穿戴字段参考 https://github.com/Miraboreasyu/mhw-arena-ui/blob/c0d1cbd2cac8d6e6243e668ead21b3e176ca7962/docs/arena-equip-reverse-engineering.md
- 任务与区域字段参考 https://github.com/Miraboreasyu/mhw-tas/blob/539f97452907a534bc17da0ca66bb454c15028d7/src/addr/tas_addr_engine.h
- 角色记录、每日奖励时间、外观和染色布局参考 https://github.com/EnderHDMC/MHWISaveEditor/blob/31ed4505fe18d92dd17a2c7c4152aa7093a8d8ac/types/mhw_save.h 。只核对结构，未打包该程序。
- 单角色恢复使用本地加密的原始角色区块，另在随附的 Blowfish 实现中增加存档校验头加密。
- 独立面板使用 .NET 8 Windows Desktop x64。完整版随包提供，精简版使用本机安装的桌面运行库。
- [MHWCrypto](https://github.com/TanukiSharp/MHWCrypto) 中的 Blowfish.cs 使用 MIT 许可。KitLink 对本地只读路径做了分块并行调整。IceborneCrypto.cs 来自 [MHBuilder 的只读版本](https://github.com/kaitorque/MHBuilder/tree/master/src/MHBuilder/SaveData)，原始版本来自 Cirilla 和 MHWCrypto。附带的 NOTICE.md 和许可证保留各方署名。
- 存档字段参考 [MHWISaveEditor 的格式说明](https://github.com/EnderHDMC/MHWISaveEditor/blob/master/types/mhw_save.h) 与 [MHWSaveUtils](https://github.com/TanukiSharp/MHWSaveUtils)。插件不会把外来配装的强化、客制、觉醒值写到接收方装备上。
- 装备编号、名称、基础孔位等对照来自 [MHWMasterDataUtils](https://github.com/TanukiSharp/MHWMasterDataUtils)、[MHBuilder](https://github.com/kaitorque/MHBuilder) 和 [MHWorldData](https://github.com/gatheringhallstudios/MHWorldData)。衣装编号及孔位另与 [HunterPie](https://github.com/HunterPie/HunterPie-legacy/blob/master/HunterPie/Languages/en-us.xml)、[衣装资料](https://www.bilibili.com/read/cv9271141/) 和本地样本核对。
- 游戏及其名称归 CAPCOM 所有。KitLink 为非官方插件，没有封装游戏图片、模型或他人的 MOD 文件。

## 装备补充资料

- 猎虫四种语言的名称以及联动装备、护石名称对照见 [MHW-Editor 的资料表](https://github.com/Synthlight/MHW-Editor/tree/3c7b46c310d16bc505ab7c6262860e20c2b9ce00/Assets)。装备身份与猎虫编号另查 [MHWISaveEditor 的装备索引](https://github.com/EnderHDMC/MHWISaveEditor/blob/31ed4505fe18d92dd17a2c7c4152aa7093a8d8ac/data/EquipmentDB.cpp#L411-L444) 和 [Kiranico 猎虫表](https://mhworld.kiranico.com/zh/kinsects)。没有附带编辑器、游戏资源包或存档。
- 电影联动参见 [Steam 活动公告](https://store.steampowered.com/news/posts/?appids=582010&enddate=1633014206&feed=steam_community_announcements)、[阿尔忒弥斯防具](https://mhworld.kiranico.com/en/armorseries/5bZq5/artemis-a)与[任务预设装备攻略](https://gamewith.jp/mhw/241550)。
- [Steam 更新公告](https://store.steampowered.com/oldnews/?appgroupname=MONSTER+HUNTER%3A+WORLD&appids=582010&enddate=1577865600&feed=steam_community_announcements)说明了守护者与防卫队的区别。原型系列和顺风护石参见 [PC 版特典清单](https://www.pcgamingwiki.com/wiki/Mhw)。
- 斗技大会奖励参考[收集指南](https://steamcommunity.com/sharedfiles/filedetails/?id=1500251823)、[大师任务奖励表](https://shammilan.com/mhw-event.html)和[佯动耳饰](https://monsterhunter.fandom.com/wiki/Showman_Earrings_%CE%B1%2B_%28MHWI%29)。四个任务护石参见[月辰小屋管家委托](https://www.9game.cn/news/3991523.html)。

## 截图识别与配装资料

- 识别模型为 [PaddleOCR](https://github.com/PaddlePaddle/PaddleOCR) 的 PP-OCRv5 mobile，使用 [RapidOCR 模型表](https://github.com/RapidAI/RapidOCR/blob/main/python/rapidocr/default_models.yaml)指向的 v3.10.0 ONNX 权重。模型各自的 SHA-256 固定在构建脚本和推理入口。推理使用 [ONNX Runtime](https://www.nuget.org/packages/Microsoft.ML.OnnxRuntime/1.22.1) CPU 版本。配套许可在 ocr 和许可目录内。
- [猎人工坊](https://mhdatalab.com/world/set-builder)仅作公开导出文本格式核对。KitLink 没有打包或运行该网站的代码。
- 活动任务线索见 CAPCOM [大师等级](https://game.capcom.com/world/cn/schedule-master.html)与[初阶、进阶](https://game.capcom.com/world/cn/schedule.html)页面。配方源自前述装备数据库。活动时间、任务条件、珠子掉落池与概率需要另外确认。
- 特殊装备相关解锁线索来自[社区收集指南](https://steamcommunity.com/sharedfiles/filedetails/?id=1500251823&l=schinese)、[游民星空整理](https://www.gamersky.com/handbook/201809/1098983_2.shtml)和[17173 衣装改装资料](https://news.17173.com/z/mhw/content/10112020/204756041.shtml)，界面明确标为社区攻略。

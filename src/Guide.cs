namespace KitLink;

// Distinguish event hints from the equipment catalog and community quest guides.
internal static class Guide
{
    public const string Master="https://game.capcom.com/world/cn/schedule-master.html";
    public const string Base="https://game.capcom.com/world/cn/schedule.html";
    public const string Manual="https://game.capcom.com/manual/MHW_PC/";
    static readonly (string Ticket,string Mission)[] Events=[
        ("冰呪龙票","大师★6 雪花沉睡"),("溟波龙票","大师★6 溟呼远响"),
        ("炎王龙票","★9 太阳熊熊燃烧之时"),("钢龙票","★9 在暴风雨中"),
        ("灭尽龙票","★9 毁灭来临，喇叭作响"),("炎妃龙票","★9 青出于爱而更胜其爱"),
        ("熔山龙票","★9 不灭之黎明破晓"),("冥灯龙票","★9 此乃古龙之王"),
        ("红魂石","★8 代码·红")];
    static readonly string[] Tools=[
        "主线古代树与沼泽阶段，找植生研究员","完成炎妃龙特别任务线","推进至熔山龙捕获作战",
        "★9 在深渊之底呼唤你","★7 苍红乱麻","主线深入瘴气之谷","★7 火与火的交会者们",
        "武器店特殊装备交货委托","武器店特殊装备后续交货委托","★5 苍白之蹄的旋律",
        "完成恐暴龙特别任务","★4 展翅的噩梦","探索陆珊瑚台地","★9 新大陆的空与花",
        "★9 历战土砂龙与骨锤龙","★8 钢龙相关自由任务","★8 热砂的阳炎",
        "完成研究基地的委托线，捕获暴动的角龙","★5 雌雄火龙自由任务","联动限定，先确认活动是否仍开放"];
    static readonly string[] Upgrades=[
        "M1 捕获冰鱼龙","MR150 历战麒麟与溟波龙","M2 雌火龙与樱火龙","M4 历战黑角龙",
        "M3 轰龙与骨锤龙","M1 历战猛牛龙","M3 碎龙与爆锤龙","M2 历战水妖鸟",
        "M4 风漂龙与霜翼风漂龙","M4 捕获雷颚龙","MR19 月辰武器店交货委托","M2 捕获痹毒龙",
        "M3 火龙与迅龙","M3 历战冰牙龙","MR125 金火龙与银火龙","M5 惶怒恐暴龙","M5 雾瘴尸套龙",
        "查看月辰武器店的改装委托","M3 历战惨爪龙","查看联动任务开放状态"];
    public static string Describe(Key k){
        if(k.Family==22)return k.Id is 190 or 191 or 192
            ? "龙魂虫系列来自最终幻想联动。请核对贝希摩斯任务进度，再到加工屋查看猎虫强化。"
            : "加工屋 → 猎虫管理。核对猎虫型号、强化分支与属性。";
        if(!Book.Rows.TryGetValue(k,out var e))return "该型号暂缺可靠资料，请在加工屋核对。";
        if(k.Family==20)return "CAPCOM 活动任务｜"+(e.Rarity>=9?
            "大师★6「雷霆鸣神，降临」收集刻印的宝珠，或「灭日」收集封印的宝珠。":
            "★9「穷贼啮猎人！」或「本尊的名字是熔岩龙」收集宝珠。")+"鉴定结果随机，未核实该珠的具体掉落池。";
        if(k.Family==21)return "社区攻略｜"+Tools[k.Id]+"。改装线索为 "+Upgrades[k.Id]+"。";
        var recipe=e.Route;
        if(recipe=="Preorder")return "预购特典。请先核对本体预购奖励，再到小屋向管家确认领取情况。";
        if(recipe=="Defender")return "防卫队系列可直接在据点的装备商店购买。";
        if(recipe=="Guardian")return "守护者系列。到自己的小屋，向管家领取新手支援装备。";
        if(recipe=="Arena"){
            string range=k.Id switch {37=>"01 至 07",181=>"08 和 09",374=>"大师 01 至 05",463=>"大师 06 和 07",_=>throw new InvalidDataException()};
            return "社区攻略｜集会区域 → 斗技大会。"+range+" 每场都要达到 B 级或以上。";
        }
        if(recipe=="Room"){
            string part=k.Id switch {367=>"石篇",368=>"铁明篇",369=>"铁暗篇",370=>"银篇",_=>throw new InvalidDataException()};
            return "社区攻略｜在月辰小屋向管家接取「理想房间喵！」系列委托。完成"+part+"后找管家领取。";
        }
        if(recipe=="Artemis")return "电影联动防具。原活动「新世界」奖励巧克力，每件需要 1 个。活动已结束，请核对已有素材。";
        if(k.QuestOnly)return "电影联动任务「新世界」的预设武器。仅供识别，不能作为普通武器登记。";
        if(recipe=="Safi")return "装备资料｜集会区域的冥赤龙紧急任务，鉴定觉醒武器。请核对开放时间。";
        if(recipe=="Kulve")return "装备资料｜绚辉龙鉴定武器，查看集会区域的特别调查。"+(e.Rarity>=9?"大师版另需到加工屋用大师素材强化。":"");
        if(recipe=="")return "装备资料｜未核实配方，请查加工屋的"+(k.Weapon?"武器派生图":k.Family==5?"护石生产与强化":"防具生产列表")+"及游戏内解锁条件。";
        string route="装备资料｜加工屋 → "+recipe;
        foreach(var (ticket,mission) in Events)
            if(recipe.Contains(ticket))route+="。CAPCOM 活动任务｜"+mission;
        return route;
    }
    public static IEnumerable<string> Lines(Plan plan)=>plan.Missing.Select(k=>k.Label+"    "+Describe(k));
}

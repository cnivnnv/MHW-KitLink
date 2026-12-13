#if PREVIEW_TEST
using KitLink;
using static KitLink.Book;

internal static class CompanionCardTests
{
    internal static void Run(){
        // Generated text boxes, no user image or export. The equipment row starts at socket one.
        static Line Row(int x,int y,string text,int w=156)=>new(new Rectangle(x,y-14,w,28),text,1);
        var lines=new List<Line>();
        for(int j=0;j<5;j++){
            lines.Add(Row(99,80+120*j, new Key(j,531).Label));
            lines.Add(Row(100,120+120*j, "防御 Lv. 3"));
        }
        lines.AddRange([
            Row(540,80,"攻击珠"),Row(540,120,"攻击珠"),Row(540,160,"攻击珠2"),
            Row(540,200,"转福珠"),Row(540,280,"短缩珠"),
            Row(540,320,"耐冲·体力珠"),Row(540,360,"Expert Jewel+"),
            Row(540,440,"攻擊珠"),Row(540,480,"超心珠【２】"),
            Row(540,560,"超心珠"),Row(540,560,"加护珠"),Row(540,600,"短縮珠"),
            Row(-50,160,"攻击珠"),Row(-70,200,"无效名字")
        ]);
        var draft=new Draft();
        draft.AddLines(lines);
        Require(draft.Gear.Count(x=>!x.None)==5,"card equipment rows");
        Require(draft.Gems.Skip(3).Take(15).SequenceEqual(new[]{10,10,155,98,-1,37,333,156,-1,10,35,-1,-1,37,-1}),"card socket order, short and duplicate names, ambiguity");
        var code=draft.Build().Encode();var count=draft.Suggestions.Count;
        for(int i=0;i<100;i++)draft.AddLines(lines);
        Require(draft.Build().Encode()==code && draft.Suggestions.Count==count,"repeating card");
        var cropped=new Draft();
        cropped.AddLines(lines.Select(x=>x with{Area=new Rectangle(x.Area.X*2+120,x.Area.Y*2+110,x.Area.Width*2,x.Area.Height*2)}).ToList());
        Require(cropped.Build().Encode()==code,"card scale and margins");
        var saved=new Draft();saved.Change(1,new Key(0,432));saved.Gems[3]=35;
        saved.AddLines(lines);
        Require(saved.Gear[1]==new Key(0,432)&&saved.Gems[3]==35,"manual selection preserved");
        var unrelated=new Draft();
        unrelated.AddLines([Row(500,80,"攻击珠"),Row(500,120,"攻击珠"),Row(500,160,"加护珠")]);
        Require(unrelated.Gems.All(j=>j<0),"inventory is not a loadout");
    }
}
#endif

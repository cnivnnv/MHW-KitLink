using System.Text.RegularExpressions;
using KitLink;
using static KitLink.Book;

// MHW Companion cards start the jewel column at the equipment name. The two
// following rows belong to the same piece, even if a socket is left blank.
internal sealed partial class Draft
{
    static class CardJewels
    {
        // Drop only the trailing *socket level* from catalogue aliases. Attack Jewel+
        // and 攻击珠2 retain their upgrade suffix, distinct from Attack Jewel / 攻击珠.
        static readonly Dictionary<string,Key[]> ByName=Rows.Where(e=>e.Key.Family==20)
            .SelectMany(e=>e.Value.Aliases.Prepend(e.Value.Name).Where(s=>s.Length>0)
                .SelectMany(s=>new[]{s,Regex.Replace(s,@"(?:【[1-4１-４]】|\s+[1-4])$","")})
                .Select(s=>(Name:Lookup.Normalize(s),e.Key)))
            .GroupBy(t=>t.Name).ToDictionary(g=>g.Key,g=>g.Select(t=>t.Key).Distinct().ToArray());
        public static Key[] Find(string text){
            var normalized=Lookup.Normalize(text).Replace("短缩珠","缩短珠");
            return ByName.TryGetValue(normalized,out var hits)?hits:[];
        }
    }
    readonly record struct CardGrid(double Left,double Top,double Pitch)
    {
        public static double Y(Line line)=>line.Area.Top+line.Area.Height/2d;
        public double Height(Line line)=>(Y(line)-Top)/Pitch;
        public double X(Line line)=>(line.Area.Left-Left)/Pitch;
        public bool OnRow(Line line,int slot)=>Math.Abs(X(line))<.55 && Math.Abs(Height(line)-slot)<.13;
        public bool InSocketColumn(Line l)=>Math.Abs(X(l)+l.Area.Width/(2*Pitch)-4.2)<.62;
        public int Socket(Line l){
            double y=3*Height(l);
            int index=(int)Math.Round(y);
            return index is >=0 and <27 && Math.Abs(index-y)<.34?index:-1;
        }
    }

    static CardGrid? DetectCard(List<Line> lines,(Line Row,int Slot)[] labels){
        // Estimate origin and pitch from identified rows, ignoring the outer phone
        // UI, QR, skill summary, padding and cropping. Require independent evidence
        // before enabling the short jewel dictionary on a screenshot.
        if(labels.Length<3)return null;
        CardGrid? best=null;
        int score=2;
        foreach(var a in labels)foreach(var b in labels){
            if(b.Slot-a.Slot<2)continue;
            double pitch=(CardGrid.Y(b.Row)-CardGrid.Y(a.Row))/(b.Slot-a.Slot);
            if(pitch<Math.Max(a.Row.Area.Height,b.Row.Area.Height)*2.05 ||
                pitch>Math.Max(a.Row.Area.Height,b.Row.Area.Height)*6 || Math.Abs(b.Row.Area.X-a.Row.Area.X)>.48*pitch)continue;
            var grid=new CardGrid((a.Row.Area.X+b.Row.Area.X)/2d,CardGrid.Y(a.Row)-pitch*a.Slot,pitch);
            int matches=labels.Where(t=>grid.OnRow(t.Row,t.Slot)).Select(t=>t.Slot).Distinct().Count();
            if(matches<=score)continue;
            int skills=lines.Count(l=>grid.X(l) is >-.17 and <.95 && grid.Height(l) is >.16 and <8 &&
                Regex.IsMatch(l.Text,@"(?i)Lv\.?\s*[0-9０-９]"));
            int jewels=lines.Count(l=>grid.InSocketColumn(l) && grid.Socket(l)>=0 && CardJewels.Find(l.Text).Length>0);
            if(skills<2 && jewels<3)continue;
            if(skills==0 && !lines.Any(l=>grid.InSocketColumn(l) && l.Text.EndsWith('珠')))continue;
            best=grid;score=matches;
        }
        return best;
    }

    bool TryCompanion(List<Line> lines,(Line Row,int Slot)[] labels){
        if(DetectCard(lines,labels) is not {} grid)return false;
        Messages.Add("已识别 MHW 伙伴配装卡。请核对右侧孔位，未指定的衣装沿用本地设置。");
        var cells=lines.Where(grid.InSocketColumn).ToLookup(grid.Socket);
        for(int slot=0;slot<9;slot++){
            var choices=lines.Where(l=>grid.OnRow(l,slot))
                .Select(l=>(Line:l,Match:Lookup.Find(l.Text,k=>k.Fits(slot))))
                .Where(c=>c.Match.Hits.Length>0).OrderByDescending(c=>c.Match.Exact)
                .ThenByDescending(c=>c.Line.Confidence).ToArray();
            if(choices.Length==0){
                if(slot<6)Messages.Add(Positions[slot]+"  ·  没有读到装备，请对照原图。");
                continue;
            }
            var first=choices[0];
            if(choices.Where(c=>c.Match.Exact==first.Match.Exact).SelectMany(c=>c.Match.Hits).Distinct().Count()!=1){
                var candidates=choices.Where(c=>c.Match.Exact==first.Match.Exact).SelectMany(c=>c.Match.Hits).Distinct().ToArray();
                Suggestions.Add((first.Line.Text,candidates));Review.Add(slot);
                Messages.Add(Positions[slot]+"  ·  名称不唯一，请点选对应格子核对稀有度和型号。");continue;
            }
            var selected=Parsed(first.Line.Text,first.Match,first.Line.Confidence);
            if(selected==null)continue;
            var (key,review)=selected.Value;
            if(!Gear[slot].None && Gear[slot]!=key){
                Review.Add(slot);Messages.Add(Positions[slot]+"  ·  另有不同装备，保留原选项。");continue;
            }
            Change(slot,key,slot>=7 && (Up[slot]||Lookup.Up(first.Line.Text)));
            if(review)Review.Add(slot);
            if(slot==6)continue;
            var sockets=Rows[key].Sockets;
            for(int j=0;j<3;j++){
                int index=slot*3+j;
                var words=cells[index].Where(l=>!string.IsNullOrWhiteSpace(l.Text)).ToArray();
                var hits=words.SelectMany(l=>CardJewels.Find(l.Text)).Distinct().ToArray();
                if(hits.Length==0 && words.Length==0 && sockets[j]==0)continue;
                if(hits.Length!=1 || (!key.Weapon && Rows[hits[0]].Sockets[0]>sockets[j])){
                    if(Gems[index]<0){
                        ReviewGems.Add(index);
                        Messages.Add($"{Positions[slot]}  第 {j+1} 孔  ·  未确认珠子，请核对。");
                    }
                    continue;
                }
                var gem=hits[0];
                if(Gems[index]>=0 && Gems[index]!=gem.Id){
                    ReviewGems.Add(index);Messages.Add($"{Positions[slot]}  第 {j+1} 孔  ·  另有不同珠子，保留原选项。");continue;
                }
                var word=words.Where(l=>CardJewels.Find(l.Text).Contains(gem)).MaxBy(l=>l.Confidence)!;
                Suggestions.Add((word.Text,hits));Gems[index]=gem.Id;
                if(slot>=7)Up[slot]=true;
                if(word.Confidence<.87f || Rows[gem].Sockets[0]>sockets[j])ReviewGems.Add(index);
                else ReviewGems.Remove(index);
            }
        }
        return true;
    }
}

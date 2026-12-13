using static KitLink.Book;
using static KitLink.Layout;

namespace KitLink;
internal sealed record Issue(int Position, string Detail,Key? Missing=null);
internal sealed record Plan(Build Target, Layout Selected, List<Issue> Issues, int Destination, int Available)
{
    public bool Complete => Issues.Count==0;
    public int Existing {get;init;}=-1;
    public string Name => $"KitLink-{Destination+1:D3}";
    public IEnumerable<Key> Missing => Issues.Where(i=>i.Missing!=null).Select(i=>i.Missing!.Value).Distinct();
    public const string ReferenceNote="截图／文本参考码。未指定部位沿用现用装备与珠子，指定部位按所列孔位重新配珠。客制、觉醒、弩枪零件和猎虫属性沿用本地。";
    public IEnumerable<string> Lines(Hunter h){
        if(Target.Reference)yield return "! "+ReferenceNote;
        for(int i=0;i<10;i++){
            var key=Target.Keys[i];
            if(i==9 && key.None && Selected.Indices[i]<0) continue;
            var mine=h.Find(i,Selected.Indices[i]);
            var title=key.Label;
            if(Target.Unspecified(i)) title="未指定";
            if(i==0 && !key.None)title=Weapons[key.Family-6]+" · "+title;
            if(i==9 && !key.None) title+=Target.Reference?"  属性沿用本地":"  "+Element(Target.InsectElement);
            if(i is 7 or 8 && ((Target.ToolUp>>(i-7))&1)!=0)title+="·改";
            string assigned=mine==null ? (key.None?"":"  →  留空") :
                mine.Key!=key ? $"  →  保留{mine.Key.Label}" :
                i is >=1 and <=5 ? $"  ·  本地 Lv.{mine.Level+1}" : "  ·  已有";
            string gems="";
            if(i<9 && Target.Jewels.Skip(i*3).Take(3).Any(j=>j>=0))
                gems="    "+string.Join(" / ",Enumerable.Range(0,3).Select(j=>Jewel(Target.Jewels[i*3+j])));
            yield return $"{Positions[i]}    {title}{assigned}{gems}";
            if(i==0 && key.Gun) yield return "    弩枪零件    "+string.Join(" / ",(Target.Reference?Selected.Parts:Target.Mods).Select(x=>x<0?"空":"#"+x));
            foreach(var issue in Issues.Where(x=>x.Position==i)) yield return "    ! "+issue.Detail;
        }
        foreach(var issue in Issues.Where(x=>x.Position<0)) yield return "! "+issue.Detail;
        if(h.UnrecognizedStock>0)yield return $"! 另有 {h.UnrecognizedStock} 条无法识别的库存记录，未计入可用数量。";
    }
    static string Element(int i)=>i switch{1=>"火",2=>"水",3=>"冰",4=>"雷",5=>"龙",_=>"无属性"};
}
internal static class Match
{
    static int Distance(Gear g,Build b){
        if(b.Reference)return 0;
        int score=Build.RankOf(g)==b.WeaponRank ? 0 : 100;
        for(int i=0;i<Gear.TuningSize;i++)
            if(g.Tuning[i]!=b.Tuning[i]) score += i>=31 ? 4:1;
        return score;
    }
    static bool ModFit(Hunter h,Gear weapon,int[] mods){
        if(mods.SequenceEqual(weapon.Parts))return true;
        // A local, previously used combination is stronger evidence than guessed limits for mod IDs.
        return h.Sets.Any(s=>s!=null && h.Find(0,s.Indices[0])?.Key==weapon.Key && s.Parts.SequenceEqual(mods));
    }
    // Match the local result, including its actual gems, augments and parts.
    // A second copy of an item may have another box index but export the same build.
    static bool Equivalent(Hunter h,Layout saved,Layout resolved,Build b,bool keep){
        if(!saved.Jewels.AsSpan().SequenceEqual(resolved.Jewels))return false;
        var main=h.Find(0,resolved.Indices[0]);
        if(main==null)return false;
        if(main.Key.Glaive){
            if(saved.Parts[0]!=saved.Indices[9] || !saved.Parts.AsSpan(1).SequenceEqual(resolved.Parts.AsSpan(1)))return false;
        }else if(!saved.Parts.AsSpan().SequenceEqual(resolved.Parts))return false;
        for(int i=0;i<10;i++){
            if(saved.Indices[i]==resolved.Indices[i])continue;
            if(b.Unspecified(i) || (keep && i is 0 or 9))return false;
            var a=h.Find(i,saved.Indices[i]);var other=h.Find(i,resolved.Indices[i]);
            if(a==null || other==null || a.Key!=other.Key)return false;
            if(i==0 && (Build.RankOf(a)!=Build.RankOf(other) || !a.Tuning.AsSpan().SequenceEqual(other.Tuning)))return false;
            if(i==9 && a.Parts[0]!=other.Parts[0])return false;
            if(i is 7 or 8 && a.Level!=other.Level)return false;
        }
        return true;
    }
    public static Plan Resolve(Hunter h,Build b) {
        b.Check();
        var issues=new List<Issue>();
        void Warn(int position,string detail,Key? missing=null)=> issues.Add(new(position,detail,missing));
        int[] indices=Blank(10),jewels=Blank(27),parts=Blank(5);
        var available=new Dictionary<int,int>(h.Stock);
        // One pass, one candidate per slot. Tie-break deterministically even with duplicate gear.
        Gear? weapon=null,insect=null;
        var best=new Gear?[9];
        (bool BadLink,int Distance,bool OtherParts,bool Unequipped,int Index) bestScore=default;
        bool implicitInsect=b.Reference && b.Keys[9].None;
        int copies=0;
        foreach(var g in h.GearBox.Values){
            if(g.Key==b.Keys[0] && !b.Keys[0].QuestOnly){
                copies++;
                var link=implicitInsect && g.Key.Glaive?h.Find(9,g.Parts[0]):null;
                var score=(implicitInsect && g.Key.Glaive && link?.Key.Family!=22,Distance(g,b),
                    !b.Reference && g.Key.Gun && !g.Parts.AsSpan().SequenceEqual(b.Mods),g.Index!=h.Current.Indices[0],g.Index);
                if(weapon==null || score.CompareTo(bestScore)<0){weapon=g;bestScore=score;}
            }else if(g.Key.Family is >=0 and <=5){
                int pos=g.Key.Family+1;
                if(g.Key!=b.Keys[pos])continue;
                var old=best[pos];
                if(old==null || (pos<=5?-g.Level:0,g.Index!=h.Current.Indices[pos],g.Index)
                    .CompareTo((pos<=5?-old.Level:0,old.Index!=h.Current.Indices[pos],old.Index))<0)best[pos]=g;
            }else if(g.Key.Family==22 && g.Key==b.Keys[9] && (b.Reference || g.Parts[0]==b.InsectElement) &&
                (insect==null || g.Index<insect.Index))insect=g;
        }
        if(b.Reference && weapon?.Key.Glaive==true && h.Find(9,weapon.Parts[0]) is {Key.Family:22} linked &&
            (implicitInsect || linked.Key==b.Keys[9]))insect=linked;
        for(int i=7;i<=8;i++)if(!b.Keys[i].None && h.Tools.TryGetValue(b.Keys[i].Id,out var tool) && tool.Key==b.Keys[i])best[i]=tool;
        bool keep=weapon==null || b.Keys[0].Glaive && insect==null;
        if(b.Keys[0].QuestOnly) Warn(0,"电影联动任务预设武器，保留现用武器和珠子。",b.Keys[0]);
        else if(weapon==null && !b.Unspecified(0)) Warn(0,"缺少目标武器。游戏要求配备武器，保留现用武器和它的珠子。",b.Keys[0]);
        if(b.Keys[0].Glaive && insect==null && (!implicitInsect || weapon!=null)){
            string detail=implicitInsect?"目标棍未关联有效猎虫":b.Reference?"缺少指定型号的猎虫":"缺少相同型号和属性的猎虫";
            Warn(9,detail+"，保留现用武器组合。",implicitInsect?null:b.Keys[9]);
        }
        if(keep){
            indices[0]=h.Current.Indices[0]; indices[9]=h.Current.Indices[9];
            parts=[..h.Current.Parts];
            for(int j=0;j<3;j++){
                int z=jewels[j]=h.Current.Jewels[j];
                if(z!=-1){ Require(available.GetValueOrDefault(z)>0,"现用武器的珠子数量异常。"); available[z]--; }
                if(b.Jewels[j]>=0) Warn(0,$"第 {j+1} 孔 {Jewel(b.Jewels[j])} 随目标武器跳过。");
            }
        } else {
            indices[0]=weapon!.Index;
            if(bestScore.Distance!=0){
                Warn(0,"同型号武器存在差异。以下为分享者 → 本地，沿用本地属性。");
                foreach(string diff in Tuning.Compare(weapon,b))Warn(0,diff);
            }
            if(b.Reference && copies>1)
                Warn(0,"同型号武器有多把，参考码不包含客制。优先匹配可用的现用武器，再按装备箱顺序选择。");
            if(insect!=null) parts[0]=indices[9]=insect.Index;
            if(weapon.Key.Gun){
                if(b.Reference)parts=[..weapon.Parts];
                else if(ModFit(h,weapon,b.Mods))parts=[..b.Mods];
                else {parts=[..weapon.Parts]; Warn(0,"无法确认目标弩枪零件组合适用，保留本地零件。");}
            }
        }
        for(int i=1;i<=8;i++){
            var k=b.Keys[i];
            if(b.Unspecified(i)){
                int ix=h.Current.Indices[i];
                if(i>=7 && ix>=0 && h.Find(i,ix)?.Key==b.Keys[15-i]){
                    Warn(i,"原衣装移至另一栏，本栏留空。");continue;
                }
                indices[i]=ix;
                for(int j=i*3;j<i*3+3;j++){
                    int z=jewels[j]=h.Current.Jewels[j];
                    if(z<0)continue;
                    Require(available.GetValueOrDefault(z)>0,"现用装备的珠子数量异常。");
                    available[z]--;
                }
                continue;
            }
            if(k.None)continue;
            var mine=best[i];
            if(mine==null)Warn(i,"缺少 "+k.Label+"，位置留空。",k);
            else if(i==8 && h.Rank<16 && h.Current.Indices[8]<0)Warn(i,"当前角色尚未确认开放第二个特殊装备栏，留空。");
            else {
                indices[i]=mine.Index;
                if(i>=7 && mine.Level==0 && (b.ToolUp&(1<<(i-7)))!=0)Warn(i,"只有普通版，无法使用改装孔。",k);
            }
        }
        for(int i=keep?1:0;i<9;i++){
            if(b.Jewels.AsSpan(i*3,3).IndexOfAnyExcept(-1)<0)continue;
            var g=h.Find(i,indices[i]);
            var slots=g?.Slots();
            for(int j=0;j<3;j++){
                int offset=i*3+j, z=b.Jewels[offset]; if(z==-1) continue;
                int needed=Rows[new Key(20,z)].Sockets[0];
                string problem=g==null ? "装备缺失" : slots![j]<needed ? "该孔等级不足或无法核实" :
                    available.GetValueOrDefault(z)<=0 ? "库存不足" : "";
                if(problem!=""){Warn(i,$"第 {j+1} 孔 {Jewel(z)}，{problem}，留空。",problem=="库存不足"?new Key(20,z):null); continue;}
                jewels[offset]=z; available[z]--;
            }
        }
        var resolved=new Layout(indices,jewels,parts);
        h.ValidateLayout(resolved);
        int count=Enumerable.Range(0,10).Count(i=>!b.Keys[i].None && indices[i]>=0 && !(keep && i is 0 or 9));
        int existing=Array.FindIndex(h.Sets,x=>x!=null && x.Same(resolved));
        if(existing<0 && count>0){
            for(int i=0;i<h.Sets.Length;i++){
                if(h.Sets[i] is not {} saved || !Equivalent(h,saved,resolved,b,keep))continue;
                existing=i;resolved=saved;break;
            }
        }
        return new(b,resolved,issues,Array.IndexOf(h.Empty,true),count){Existing=existing};
    }
}

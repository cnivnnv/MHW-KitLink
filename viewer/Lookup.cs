using KitLink;
using System.Text;
using System.Text.RegularExpressions;
using static KitLink.Book;

// Localized name matching. Do not trust a website's record number as an in-game equipment ID.
internal static class Lookup
{
    internal static readonly Dictionary<Key,string[]> Names=new();
    static readonly Dictionary<string,HashSet<Key>> Index=new(StringComparer.Ordinal);
    static readonly Dictionary<int,List<string>> ByLength=new();
    static Lookup(){
        foreach(var (key,record) in Rows){
            var list=new[]{record.Name}.Concat(record.Aliases).Where(a=>a.Length>0).Select(Normalize).Distinct().ToArray();
            Names.Add(key,list);
            foreach(string word in list){
                if(!Index.TryGetValue(word,out var hits)){
                    Index[word]=hits=[];
                    if(!ByLength.ContainsKey(word.Length))ByLength[word.Length]=[];
                    ByLength[word.Length].Add(word);
                }
                hits.Add(key);
            }
        }
    }
    static readonly Regex Extra=new(@"^(\[(头部|腕部|腰部|身体|腿部|护石|衣装[12]|武器)\])|(?:\s+Lv\.?\s*\d+)$",RegexOptions.IgnoreCase);
    public static string Normalize(string input){
        var s=Extra.Replace(input.Normalize(NormalizationForm.FormKC).Trim(),"").ToLowerInvariant()
            .Replace("阿尔法","α").Replace("贝塔","β").Replace("伽马","γ").Replace("裝","装")
            .Replace("阿爾法","α").Replace("貝塔","β").Replace("伽瑪","γ")
            .Replace("‧","").Replace("击","撃").Replace("擊","撃").Replace("療癒煙筒","體力煙筒").Replace("疗愈烟筒","体力烟筒")
            .Replace("盗掠衣装","掠夺衣装").Replace("珠iii","珠3").Replace("珠ii","珠2");
        if(s.Contains("护石")||s.Contains("護石")){
            foreach(var (number,n) in new[]{("v","5"),("iv","4"),("iii","3"),("ii","2"),("i","1")})
                if(s.EndsWith("石"+number,StringComparison.Ordinal)){s=s[..^number.Length]+n;break;}
        }
        return new string(s.Where(c=>char.IsLetterOrDigit(c)||c=='+').ToArray());
    }
    public static bool Up(string raw)=>Regex.IsMatch(raw.Trim(),@"(?:改|[+＋])$");
    static string ToolBase(string s)=>s.TrimEnd('+','改');
    static IEnumerable<Key> LookupExact(string n,Func<Key,bool> filter){
        if(Index.TryGetValue(n,out var exact))foreach(var k in exact)if(filter(k))yield return k;
        string t=ToolBase(n);
        if(t!=n && Index.TryGetValue(t,out var tools))foreach(var k in tools)if(k.Family==21 && filter(k))yield return k;
    }
    // Bounded suggestions only. A one-character edit never becomes an automatic substitution.
    static bool Near(string a,string b){
        if(a.Length>b.Length)(a,b)=(b,a);
        if(b.Length-a.Length>1)return false;
        int i=0;
        while(i<a.Length && a[i]==b[i])i++;
        if(i==a.Length)return true;
        return a.AsSpan(i+(a.Length==b.Length?1:0)).SequenceEqual(b.AsSpan(i+1));
    }
    public static (Key[] Hits,bool Exact) Find(string raw,Func<Key,bool>? filter=null){
        filter??=(_=>true);
        string n=Normalize(raw);
        if(n.Length<2 || n.Length>70)return ([],false);
        var hits=LookupExact(n,filter).Distinct().ToArray();
        if(hits.Length>0)return (hits,true);
        if(n.Length<4)return ([],false);
        if(n.EndsWith('y') || n.EndsWith("y+",StringComparison.Ordinal)){
            var gamma=LookupExact(n[..n.LastIndexOf('y')]+"γ"+(n.EndsWith('+')?"+":""),filter)
                .Where(k=>k.Family<5).Distinct().ToArray();
            if(gamma.Length>0)return (gamma,false);
        }
        var choice=new HashSet<Key>();
        for(int j=n.Length-1;j<=n.Length+1;j++)
            if(ByLength.TryGetValue(j,out var words))
                foreach(string w in words)if(Near(n,w))foreach(var k in Index[w])if(filter(k))choice.Add(k);
        return (choice.ToArray(),false);
    }
    public static IEnumerable<Key> Search(Func<Key,bool> filter,string query,Hunter? h){
        string n=Normalize(query.Trim());
        var (hits,_)=Find(query,filter);
        bool Owned(Key k)=>h!=null && (k.Family==20?h.Stock.GetValueOrDefault(k.Id)>0:
            (k.Family==21?h.Tools:h.GearBox).Values.Any(g=>g.Key==k));
        var matches=Names.Where(pair=>filter(pair.Key) && (n.Length==0 || pair.Value.Any(a=>a.Contains(n))
            || pair.Key.Id.ToString()==n)).Select(pair=>pair.Key);
        return hits.Concat(matches).Distinct().Take(400).OrderByDescending(k=>hits.Contains(k))
            .ThenByDescending(Owned).ThenByDescending(k=>Rows[k].Rarity).Take(100);
    }
}

internal sealed partial class Draft
{
    public readonly Key[] Gear=Enumerable.Repeat(Key.Empty,9).ToArray();
    public readonly int[] Gems=Layout.Blank(27);
    public readonly bool[] Up=new bool[9];
    public readonly List<string> Messages=[];
    string lastImage="",lastText="";
    void TrimLog(){
        if(Messages.Count>50)Messages.RemoveRange(0,Messages.Count-50);
        if(Suggestions.Count>256)Suggestions.RemoveRange(0,Suggestions.Count-256);
    }
    public readonly HashSet<int> Review=[];
    public readonly HashSet<int> ReviewGems=[];
    public string Notes(){
        var notes=new List<string>();
        for(int i=0;i<Gear.Length;i++){
            if(Review.Contains(i) && !Gear[i].None)notes.Add($"{Positions[i]}    {Gear[i].Label}    请核对");
            for(int j=0;j<3;j++){
                int index=i*3+j;
                if(ReviewGems.Contains(index) && Gems[index]>=0)
                    notes.Add($"{Positions[i]}  第 {j+1} 孔    {Jewel(Gems[index])}    请核对");
            }
        }
        notes.AddRange(Messages.Distinct().TakeLast(12));
        if(notes.Count==0)return Gear.Any(k=>!k.None)?"未发现需要特别核对的项目。\r\n请对照图片检查各部位和孔位。":"选择或粘贴攻略图片。\r\n这里只列出需要核对的装备和珠子。";
        return string.Join("\r\n\r\n",notes);
    }
    public readonly List<(string Source,Key[] Keys)> Suggestions=[];
    public Build Build()=>KitLink.Build.Picture([..Gear,Key.Empty],Gems,(Up[7]?1:0)|(Up[8]?2:0));
    public void Change(int slot,Key key,bool upgraded=false){
        if(Gear[slot]!=key){
            Array.Fill(Gems,-1,slot*3,3);
            ReviewGems.RemoveWhere(index=>index/3==slot);
        }
        Gear[slot]=key;
        Up[slot]=!key.None && upgraded;
        Review.Remove(slot);
    }
    (Key Key,bool Uncertain)? Parse(string raw,Func<Key,bool>? filter=null,float confidence=1){
        return Parsed(raw,Lookup.Find(raw,filter),confidence);
    }
    (Key Key,bool Uncertain)? Parsed(string raw,(Key[] Hits,bool Exact) match,float confidence){
        var (hits,exact)=match;
        if(hits.Length!=0)Suggestions.Add((raw,hits));
        if(hits.Length!=1){
            if(hits.Length>1)Messages.Add("多个名称相近，请在右侧核对「"+hits[0].Label+"」等候选。");
            return null;
        }
        return (hits[0],!exact || confidence<.87f);
    }
    static int Slot(Key k)=>k.Family switch{<=5=>k.Family+1,<=19=>0,21=>7,_=>-1};
    public void AddLines(List<Line> lines){
        string signature=string.Join("\n",lines.Select(r=>r.Area.ToString()+r.Text));
        if(signature==lastImage && signature.Length>0)return;
        TrimLog();
        var anchors=new List<(Line Row,int Index)>();
        var jewels=new List<(Line Row,Key Jewel,bool Uncertain)>();
        var parsed=lines.Select(r=>(r,match:Lookup.Find(r.Text))).ToArray();
        if(TryCompanion(lines,parsed.Where(t=>t.match.Hits.Length==1)
            .Select(t=>(t.r,Slot(t.match.Hits[0]))).Where(t=>t.Item2 is >=0 and <=6).ToArray())){
            lastImage=signature;lastText="";TrimLog();
            return;
        }
        var equipment=parsed.Select(t=>(t.r,k:t.match.Hits)).Where(t=>t.k.Length==1 &&
            (t.k[0].Weapon || t.k[0].Family<=4)).ToArray();
        // The details panel can repeat the selected item at another height. Find the equipment
        // column first, then ignore isolated equipment names in the side panels.
        var column=equipment.OrderBy(t=>t.r.Area.X).FirstOrDefault(t=>equipment.Where(u=>
            Math.Abs(t.r.Area.X-u.r.Area.X)<Math.Max(t.r.Area.Height,u.r.Area.Height)*1.4)
            .Select(u=>Slot(u.k[0])).Distinct().Count()>=3).r;
        foreach(var (r,match) in parsed){
            if(column!=null && Math.Abs(column.Area.X-r.Area.X)>column.Area.Height*3 &&
                match.Hits.Any(k=>k.Family!=20))continue;
            if(match.Hits is [var gem] && gem.Family==20){
                jewels.Add((r,gem,!match.Exact || r.Confidence<.87f));continue;
            }
            var found=Parsed(r.Text,match,r.Confidence);
            if(found==null)continue;
            var (k,uncertain)=found.Value;
            int slot=Slot(k);
            if(slot==7 && !Gear[7].None && Gear[7]!=k)slot=8;
            if(slot<0)continue;
            if(!Gear[slot].None && Gear[slot]!=k){
                Review.Add(slot);Messages.Add(Positions[slot]+"  ·  还发现「"+k.Label+"」，保留了原选项。");continue;
            }
            Change(slot,k,k.Family==21&&Lookup.Up(r.Text));
            anchors.Add((r,slot));
            if(uncertain)Review.Add(slot);
        }
        // In "Set Decorations" the equipment name sits in the middle of three vertical sockets.
        // Estimate the pitch from neighboring pieces, independent of resolution or capture offsets.
        static double Center(Line r)=>r.Area.Top+r.Area.Height*.5;
        var order=anchors.Where(a=>a.Index<=5).OrderBy(a=>a.Index).ToArray();
        var pitches=order.Zip(order.Skip(1),(a,b)=>(a,b)).Where(t=>t.b.Index>t.a.Index &&
            Math.Abs(t.a.Row.Area.X-t.b.Row.Area.X)<Math.Max(t.a.Row.Area.Height,t.b.Row.Area.Height))
            .Select(t=>(Center(t.b.Row)-Center(t.a.Row))/(t.b.Index-t.a.Index)).Order().ToArray();
        double pitch=pitches.Length>=2?pitches[pitches.Length/2]:0;
        bool stacked=pitch>0 && pitches.Count(x=>Math.Abs(1-x/pitch)<.14)>=2 &&
            pitch>=order.Average(t=>t.Row.Area.Height)*2.6;
        int jewelColumn=-1;
        if(stacked){
            var col=jewels.Where(j=>order.Any(a=>a.Row.Area.Right<j.Row.Area.X &&
                Math.Abs(Center(a.Row)-Center(j.Row))<pitch*.44)).OrderBy(j=>j.Row.Area.Left).ToList();
            foreach(var j in col){
                var same=col.Where(q=>Math.Abs(q.Row.Area.Left-j.Row.Area.Left)<pitch*.22).ToList();
                if(same.Count>=3 && same.Any(q=>same.Any(t=>Math.Abs(Math.Abs(Center(q.Row)-Center(t.Row))/pitch-1d/3)<.07))){
                    jewelColumn=j.Row.Area.Left;break;
                }
            }
            stacked=jewelColumn>=0;
        }
        var groups=new Dictionary<int,List<(Line Row,Key Jewel,bool Uncertain)>>();
        foreach(var j in jewels){
            var b=j.Row.Area;
            if(stacked && b.Left>jewelColumn+pitch*.45)continue; // the inventory is a separate column
            Suggestions.Add((j.Row.Text,[j.Jewel]));
            var fits=anchors.Where(a=>a.Index!=6 && a.Row.Area.Right<=b.Left+3 &&
                Math.Abs(Center(a.Row)-Center(j.Row))<=(stacked?pitch*.44:Math.Max(a.Row.Area.Height,b.Height)*.5)).ToArray();
            if(fits.Length!=1){Messages.Add(j.Jewel.Label+"  ·  请指定部位与孔位");continue;}
            int index=fits[0].Index;
            if(!groups.ContainsKey(index))groups[index]=[];
            groups[index].Add(j);
        }
        foreach(var (slot,group) in groups){
            var sockets=Rows[Gear[slot]].Sockets;
            var js=group.OrderBy(g=>stacked?g.Row.Area.Y:g.Row.Area.X).ToArray();
            bool misplaced=false;
            if(stacked && slot<=5){
                double center=Center(order.Where(a=>a.Index==slot).OrderBy(a=>a.Row.Area.X).First().Row);
                misplaced=js.Where((j,i)=>Math.Abs((Center(j.Row)-center)/pitch-(i-1)/3d)>.11).Any();
            }
            if(group.Count!=sockets.Count(s=>s>0) || Gems.Skip(slot*3).Take(3).Any(z=>z>=0) ||
                misplaced || js.Where((j,i)=>Rows[j.Jewel].Sockets[0]>sockets[i]).Any()){
                Messages.Add(Positions[slot]+"  ·  珠子孔位不完整，请手选");Review.Add(slot);continue;
            }
            for(int j=0;j<js.Length;j++){
                int index=slot*3+j;
                Gems[index]=js[j].Jewel.Id;
                if(js[j].Uncertain)ReviewGems.Add(index);
            }
            if(slot>=7 && js.Length!=0)Up[slot]=true;
        }
        lastImage=signature;lastText="";TrimLog();
        if(anchors.Count==0)Messages.Add("没有唯一匹配的装备，请框选装备名称或手动点选。");
    }
    public void AddText(string input){
        Require(input.Length<=20000,"文本过长，请只粘贴配装。");
        if(input.Length>0 && input==lastText)return;
        TrimLog();
        string[] labels=["武器","头部","身体","腕部","腰部","腿部","护石","衣装1","衣装2"];
        int count=0;
        foreach(var raw in input.Replace("\r","").Split('\n')){
            var row=raw.Trim();
            if(!row.StartsWith('[') || row.IndexOf(']') is not >0)continue;
            string label=row[1..row.IndexOf(']')];
            int slot=Array.IndexOf(labels,label);
            if(slot<0)continue;
            count++;
            string[] halves=row[(row.IndexOf(']')+1)..].Split('—',2);
            string name=halves[0].Split('<',2)[0].Trim();
            var hit=Parse(name,k=>k.Fits(slot));
            if(hit==null){Messages.Add(label+"  ·  未唯一匹配 "+name);continue;}
            if(!Gear[slot].None && Gear[slot]!=hit.Value.Key){Review.Add(slot);Messages.Add(label+"  ·  部位冲突，请手选");continue;}
            Change(slot,hit.Value.Key,slot>=7 && Lookup.Up(name));
            if(hit.Value.Uncertain)Review.Add(slot);
            Array.Fill(Gems,-1,slot*3,3);
            ReviewGems.RemoveWhere(index=>index/3==slot);
            if(halves.Length<2)continue;
            string[] chunks=halves[1].Split([',','，']);
            Require(chunks.Length<=3 && slot!=6,"装饰品数量或位置错误。");
            for(int i=0;i<chunks.Length;i++){
                string z=chunks[i].Trim();if(z is "空" or "")continue;
                var jewel=Parse(z,k=>k.Family==20);
                if(jewel==null){Review.Add(slot);Messages.Add(label+"  ·  未匹配 "+z);continue;}
                Gems[slot*3+i]=jewel.Value.Key.Id;
                if(jewel.Value.Uncertain)ReviewGems.Add(slot*3+i);
                if(slot>=7)Up[slot]=true;
            }
        }
        Require(count>0,"请复制猎人工坊导出的配装文本，包含 [头部] 等部位标签。");
        lastText=input;lastImage="";TrimLog();
        Messages.Add("仅解析部位、名称和孔位。外部编号、客制、觉醒与弩枪零件未导入。");
    }
}

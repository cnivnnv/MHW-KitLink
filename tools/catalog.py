"""Build the name, slot and numeric identifier lookup. Does not load any user save."""
from pathlib import Path
import json, re
root = Path(__file__).resolve().parents[1]
data = root/'dev/MHWMasterDataUtils-master/MHWMasterDataUtils.Exporter/data'
def read(p): return json.loads(p.read_text('utf-8-sig'))
jewel_sizes = {row['equipmentId']: row['slot'] for row in read(root/'dev/MHBuilder-master/data/decorations.json')}
out = {}
extra = {}
builder = root/'dev/MHBuilder-master/data'
crafts = read(builder/'materials.json')
tree = read(builder/'weapons.json')
items = {x['id']:x['name']['chs'] for x in read(data/'items.json')}
by_weapon = {(x['type'],x['gameId']):x for x in tree}
# Additional IDs refer to the saved set group or weapon sort ID, not text or model indexes.
# Verified against the equipment tables and four localized name tables cited in SOURCES.md.
aliases = {
    (0, 725): ["精英·阿尔忒弥斯头饰阿尔法", "精英·阿提蜜絲頭飾α", "Artemis Head α+", "EXアルテミスヘッドα"],
    (1, 725): ["精英·阿尔忒弥斯鎧甲阿尔法", "精英·阿提蜜絲鎧甲α", "Artemis Mail α+", "EXアルテミスメイルα"],
    (2, 725): ["精英·阿尔忒弥斯护手阿尔法", "精英·阿提蜜絲護手α", "Artemis Guards α+", "EXアルテミスガードα"],
    (3, 725): ["精英·阿尔忒弥斯腰甲阿尔法", "精英·阿提蜜絲腰甲α", "Artemis Coil α+", "EXアルテミスコイルα"],
    (4, 725): ["精英·阿尔忒弥斯护腿阿尔法", "精英·阿提蜜絲護腿α", "Artemis Greaves α+", "EXアルテミスグリーヴα"],
    (5, 199): ["耐瘴护石3", "耐瘴護石Ⅲ", "Miasma Charm III", "耐瘴の護石Ⅲ"],
    (5, 201): ["威吓护石2", "威嚇護石Ⅱ", "Intimidator Charm II", "威嚇の護石Ⅱ"],
    (6, 301): ["大龙颚", "大龍顎", "Giant Jawblade", "オオアギト"],
    (7, 301): ["猎人匕首", "獵人小刀", "Hunter's Knife", "ハンターナイフ"],
    (8, 304): ["阿尔忒弥斯的双剑", "阿提蜜絲的雙劍", "Artemis's Dual Blades", "アルテミスの双剣"],
    (9, 301): ["骨镰", "骨鐮", "Bone Reaper", "ボーンリーパー"],
    (10, 301): ["铁锤", "鐵鎚", "Iron Hammer", "アイアンハンマー"],
    (11, 301): ["骨制号角", "骨製號角", "Bone Horn", "ボーンホルン"],
    (12, 301): ["铁枪", "鐵槍", "Iron Lance", "アイアンランス"],
    (13, 301): ["骨铳枪", "骨銃槍", "Bone Gunlance", "骨銃槍"],
    (14, 301): ["骨制剑斧", "骨製劍斧", "Bone Axe", "ボーンアックス"],
    (15, 301): ["骨制兵装", "骨製兵裝", "Bone Strongarm", "ボーンアームズ"],
    (16, 301): ["铁制长刀", "鐵製長刀", "Iron Blade", "アイアンブレード"],
    (17, 301): ["猎弓", "獵弓", "Hunter's Bow", "ハンターボウ"],
    (18, 272): ["骨制发射器", "骨製發射器", "Bone Shooter", "ボーンシューター"],
    (19, 301): ["迅击炼弩", "迅擊鍊弩", "Chain Blitz", "チェーンブリッツ"],
}
artemis_slots = [[1,1],[1,1],[2],[3],[4]]
# Language indexes 60, 61 and 104 are Dragon Soul variants. Save IDs are sparse.
insect_rarity = (
    1,2,2,3,4,4,5,6,7,5,6,7,3,4,4,
    5,6,7,5,6,7,3,4,4,5,6,7,5,6,7,
    1,2,2,3,4,4,5,6,7,5,6,7,3,4,4,
    5,6,7,5,6,7,3,4,4,5,6,7,5,6,7,
    6,7,9,10,11,9,10,11,9,10,11,9,10,11,9,
    10,11,9,10,11,10,11,12,9,10,11,9,10,11,9,
    10,11,9,10,11,9,10,11,9,10,11,10,11,12,12,
)
def weapon_type(name):
    return name if name=='dual-blades' else name.removesuffix('s')
weap_names = {}
def record(fam, num, x, filename):
    name=x['name']
    names=[name.get(tag) or '' for tag in ('chs','cht','eng','jpn')]
    detail=''
    if fam<20:
        mats=x.get('craft')
        if fam>=6:
            entry=by_weapon.get((weapon_type(filename),x['id']))
            row=crafts['weapons'].get(str(entry['id']),{}) if entry and entry['name']==name['eng'] else {}
            if row.get('source'):
                detail=row['source']
            else:
                if row.get('forgeItems'):
                    detail='生产'
                    parts=row['forgeItems']
                elif row.get('items'):
                    parent=weap_names.get(row.get('parent'),'')
                    detail='强化'+('（前置为'+parent+'）' if parent else '')
                    parts=row['items']
                else:
                    detail='生产' if (mats or {}).get('isCraftable') else '强化'
                    parts=[(p['id'],p['quantity']) for p in (mats or {}).get('items',[])]
        else:
            parts=[(p['id'],p['quantity']) for p in (mats or [])]
            if fam==5 and not parts: parts=crafts['charms'].get(name['eng'],{}).get('items',[])
            detail='强化护石' if fam==5 and re.search(r'[2-5]$',name['chs']) else '生产'
        if detail not in ('Kulve','Safi'):
            detail=detail+'｜'+'、'.join(f'{items.get(i) or "素材 #"+str(i)} ×{n}' for i,n in parts) if parts else ''
    # Some rewards have unrelated forging materials in the extracted crafting table.
    # Classify them by saved equipment ID instead of sending players to the smithy.
    if fam<5:
        if num==(176,164,167,164,164)[fam]: detail='Preorder'
        if num==(259,248,248,250,248)[fam]: detail='Defender'
        if num==520: detail='Guardian'
        if fam==0 and num in (37,181,374,463):
            detail='Arena'
    if fam==5:
        if num==203: detail='Preorder'
        if num in (367,368,369,370): detail='Room'
    extra[fam,num]=[*names,detail]
def add(fam, num, name, slots=(), rarity=0, stock=-1, safi=False):
    key=(fam,num)
    assert key not in out
    assert len(slots)<=3 and all(1<=s<=4 for s in slots)
    assert not re.search(r'[\t\r\n]', name)
    out[key]=[fam,num,name, ''.join(map(str,slots)).ljust(3,'0'),rarity,stock,int(safi)]
armors = 'heads chests arms waists legs charms'.split()
weapons = ('great-swords sword-and-shields dual-blades long-swords hammers hunting-horns lances '
           'gunlances switch-axes charge-blades insect-glaives bows heavy-bowguns light-bowguns').split()
for family, filename in enumerate(armors+weapons+['jewels']):
    rows=read(data/(filename+'.json'))
    if 6<=family<20:
        for row in rows:
            hit=by_weapon.get((weapon_type(filename),row['id']))
            if hit and hit['name']==row['name']['eng']:weap_names[hit['id']]=row['name']['chs']
    for row in rows:
        if family==5 and (5,row['setGroup']) in aliases:
            row=dict(row,name=dict(zip(('chs','cht','eng','jpn'),aliases[5,row['setGroup']],strict=True)))
        name=row['name']['chs'] or row['name']['eng']
        for long, short in [('贝塔','β'),('阿尔法','α'),('伽马','γ')]:
            if name.endswith(long):name=name[:-len(long)]+short
        if family==20:
            num=row['equipmentId']
            add(family,num,name,[jewel_sizes[num]],row['rarity'],row['id'])
        else:
            num=row['setGroup'] if family<6 else row['sortOrder']
            add(family,num,name,row.get('slots',[]),row['rarity'],safi=row['name']['eng'].startswith("Safi's ") and family>=6)
        record(family,num,row,filename)
# Specialized tool IDs are independent of equipment box order. Values represent unlocked upgraded slots.
for idx,(name,sizes) in enumerate(zip(
    '隐身衣装 转身衣装 体力烟筒 不动衣装 挑衅衣装 体力衣装 耐热衣装 耐水衣装 耐寒衣装 耐雷衣装 耐龙衣装 解除烟筒 滑空衣装 回避衣装 强打衣装 化合衣装 免疫衣装 达人烟筒 掠夺衣装 刺客衣装'.split(),
    ['33','11','','11','33','42','22','22','22','22','21','','44','22','32','32','32','','31','32'],strict=True)):
    add(21,idx,name,list(map(int,sizes)))
    en='Ghillie Mantle|Temporal Mantle|Health Booster|Rocksteady Mantle|Challenger Mantle|Vitality Mantle|Fireproof Mantle|Waterproof Mantle|Iceproof Mantle|Thunderproof Mantle|Dragonproof Mantle|Cleanser Booster|Glider Mantle|Evasion Mantle|Impact Mantle|Apothecary Mantle|Immunity Mantle|Affinity Booster|Bandit Mantle|Assassin’s Hood'.split('|')[idx]
    ja='隠れ身の装衣 転身の装衣 体力の装筒 不動の装衣 挑発の装衣 体力の装衣 耐熱の装衣 耐水の装衣 耐寒の装衣 耐雷の装衣 耐龍の装衣 解除の装筒 滑空の装衣 回避の装衣 強打の装衣 化合の装衣 免疫の装衣 達人の装筒 追い剥ぎの装衣 アサシンの装衣'.split()[idx]
    zh='隱身衣裝 轉身衣裝 體力煙筒 不動衣裝 挑釁衣裝 體力衣裝 耐熱衣裝 耐水衣裝 耐寒衣裝 耐雷衣裝 耐龍衣裝 解除煙筒 滑空衣裝 迴避衣裝 強打衣裝 化合衣裝 免疫衣裝 達人煙筒 掠奪衣裝 刺客衣裝'.split()[idx]
    extra[21,idx]=[name,zh,en,ja,'']
for (fam,num),localized in aliases.items():
    if fam==5: continue
    name=localized[0].replace('阿尔法','α').replace('鎧甲','铠甲')
    add(fam,num,name,artemis_slots[fam] if fam<5 else [],11)
    extra[fam,num]=[*localized,'Artemis' if fam<5 else 'QuestOnly']
insects=root/'dev/MHW-Editor-master/Assets/InsectData'
languages=[read(insects/(tag+'_insectData.json')) for tag in ('chS','chT','eng','jpn')]
assert all(set(table)==set(map(str,range(105))) for table in languages)
for i,rarity in enumerate(insect_rarity):
    num=i if i<60 else {60:190,61:191,104:192}.get(i,i-2)
    localized=[table[str(i)].strip() for table in languages]
    add(22,num,localized[0],rarity=rarity)
    extra[22,num]=[*localized,'']
assert len(out)==6186 and len(out)==len(extra)
assert all(all(s and s!='Unavailable' for s in e[:4]) for e in extra.values())
assert all(e[-1] for (fam,_),e in extra.items() if fam<20)
f=root/'src/Catalog.tsv'
assert all(not re.search(r'[\t\r\n]',s) for e in extra.values() for s in e)
f.write_text(''.join('\t'.join(str(c) for c in row+extra[key])+'\n' for key,row in sorted(out.items())),encoding='utf-8',newline='\r\n')
print('entries with acquisition data',sum(bool(x[-1]) for x in extra.values()))
print(len(out), 'rows,',len(jewel_sizes),'jewel ids')

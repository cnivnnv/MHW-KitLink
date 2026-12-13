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
weap_names = {}
def record(fam, num, x, filename):
    name=x['name']
    names=[name.get(tag) or '' for tag in ('chs','cht','eng','jpn')]
    detail=''
    if fam<20:
        mats=x.get('craft')
        if fam>=6:
            entry=by_weapon.get((filename.removesuffix('s'),x['id']))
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
            hit=by_weapon.get((filename.removesuffix('s'),row['id']))
            if hit and hit['name']==row['name']['eng']:weap_names[hit['id']]=row['name']['chs']
    for row in rows:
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
f=root/'src/Catalog.tsv'
assert all(not re.search(r'[\t\r\n]',s) for e in extra.values() for s in e)
f.write_text(''.join('\t'.join(str(c) for c in row+extra[key])+'\n' for key,row in sorted(out.items())),encoding='utf-8',newline='\r\n')
print('entries with acquisition data',sum(bool(x[-1]) for x in extra.values()))
print(len(out), 'rows,',len(jewel_sizes),'jewel ids')

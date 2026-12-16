"""Rebuild the offline Mage slice from a local directory of theforeverera.com/data/items files."""
import hashlib
import json
import re
import sys
from pathlib import Path

SLOTS = {1:"head",2:"neck",3:"shoulder",5:"chest",6:"waist",7:"legs",8:"feet",
         9:"wrist",10:"hands",11:"finger1 finger2",12:"trinket1 trinket2",13:"main-hand",
         16:"back",17:"main-hand",20:"chest",21:"main-hand",23:"off-hand",26:"ranged"}
WEAPONS = {7:"sword",10:"staff",15:"dagger",19:"wand"}
SETS = {517:"sorcerers-regalia",1671:"sorcerers-regalia-forever",181:"magisters-regalia",
        201:"arcanist-regalia",210:"netherwind-regalia",526:"frostfire-regalia",421:"bloodvine-garb"}
RAIDS = {"Blackwing Lair","Molten Core","Zul'Gurub","Naxxramas","Ahn'Qiraj Temple",
         "Ruins of Ahn'Qiraj","Onyxia's Lair","Nightmare Grove"}
DUNGEONS = {"Scholomance","Sunken Temple","Maraudon","Blackrock Spire","Stratholme","Dire Maul",
            "Blackrock Depths","Scarlet Monastery","Uldaman","Gnomeregan","Zul'Farrak","Deadmines",
            "Shadowfang Keep","Blackfathom Deeps","Razorfen Kraul","Razorfen Downs","Wailing Caverns",
            "Stormwind Stockade","Ragefire Chasm"}
STATS = {"sp":"spell-power","mp5":"mana-per-5","hit":"spell-hit-chance-percent",
         "spellhit":"spell-hit-chance-percent","crit":"spell-critical-chance-percent",
         "spellcrit":"spell-critical-chance-percent","haste":"haste-percent",
         "spundead":"spell-power-vs-undead","spdemon":"spell-power-vs-demon",
         "fire":"fire-spell-power","arcane":"arcane-spell-power","frost":"frost-spell-power"}

def convert(r, meta):
    s, c, sc = r["s"],r["c"],r["sc"]
    if s not in SLOTS or r["rl"]>60 or not (r.get("cl",128)&128) or r["id"]==23040:
        return # CP175 quarantined Glyph of Deflection
    if c==2 and sc in WEAPONS and s in (13,17,21,26):
        subclass=WEAPONS[sc]
    elif c==4 and sc in (0,1) and s not in (13,17,21,26):
        subclass=["miscellaneous","cloth"][sc]
    else:
        return
    name=r["n"].get("en")
    if not name:
        return
    sources=r.get("src",[])
    zones={t.get("zone",{}).get("en") for t in sources}-{None}
    acquisition=("dungeon" if zones&DUNGEONS else "raid" if zones&RAIDS else
                 "other" if any(t["k"] in ("craft","vendor") for t in sources) else "unknown")
    notes=sorted(zones)
    if any(t.get("era") for t in sources):
        notes.append("Acquisition includes Era references. Verify current availability.")
    if "cl" not in r:
        notes.append("Mage compatibility assumed from item type. Published class mask absent.")
    row=dict(id=r["id"],name=name,requiredLevel=r["rl"],allowedSlots=SLOTS[s].split(),
             quality=meta["qualities"][r["q"]]["en"].lower(),itemClass="weapon" if c==2 else "armor",
             itemSubclass=subclass,stats={},acquisition=acquisition,notes=notes,
             verificationStatus={1:"era-fallback",3:"observed"}.get(r.get("fb"),"client"))
    if r.get("unique"):
        row["uniqueEquipped"]=True
    if r.get("set"):
        key=r["set"]["id"]
        row["setKey"]=SETS.get(key,f"forever-set-{key}")
        notes.append(r["set"]["n"].get("en","Set")+" #"+str(key))
    if r.get("armor"):
        row["stats"]["armor"]=r["armor"]
    for k,v in r.get("stats",{}).items():
        key=STATS.get(k,meta["stats"][k]["en"].lower().replace(" ","-"))
        if key=="unidentified-stat":
            notes.append(f"Unidentified stat {k}: {v}")
            row["verificationStatus"]="pending"
        else:
            row["stats"][key]=row["stats"].get(key,0)+v
    if c==2:
        w=r.get("dmg",{})
        if w.get("speed",0)>0:
            row["weapon"]=dict(type=subclass,hand={17:"two-hand",26:"ranged"}.get(s,"one-hand"),
                               minimumDamage=w["min"],maximumDamage=w["max"],speedSeconds=w["speed"])
        else:
            row["verificationStatus"]="pending"
    if r["id"]==12930 and [e["t"].get("en") for e in r.get("effects",[])]==["Unable to be tracked."]:
        notes.append("Unable to be tracked. Utility effect not simulated.")
    elif r.get("effects"):
        row["effects"]=[dict(kind="unsupported",notes=e["t"].get("en",e["k"])) for e in r["effects"]]
    if r.get("rc") or r.get("ne") or r.get("fxe") or r.get("cl",128)<0:
        row["verificationStatus"]="pending"
    if (r["q"]>=6 or r["id"]==17142 or
            re.search(r"^\d+ (Epic|Green) |\b(QATest|Testing|DNT|Placeholder|Monster Weapon)\b",name,re.I)):
        notes.append("Possible developer or test item. Excluded from simulation.")
        row["verificationStatus"]="pending"
    if name.startswith(("Field Marshal's","Marshal's","Lieutenant Commander's","Knight-","Grand Marshal's")):
        row["allowedFactions"]=["alliance"]
    elif name.startswith(("Warlord's","General's","Champion's","Blood Guard's","Legionnaire's","High Warlord's")):
        row["allowedFactions"]=["horde"]
    return row

def apply_hotfix(directory, rows, hashes):
    # Community transcription of the December 14 Wowhead raid update. Use
    # replacement values by ID + name, never add a second copy of the delta.
    hotfix=(directory/"item-patch-2026-12-14.json").read_bytes()
    drops=(directory/"item-db.js").read_bytes()
    hashes["hotfix"]=hashlib.sha256(hotfix).hexdigest()
    hashes["drops"]=hashlib.sha256(drops).hexdigest()
    changes=json.loads(hotfix)["items"]
    raids={int(i):json.loads(record) for i,record in
           re.findall(r'^  (\d+): ({.*?}),?$',drops.decode(),re.M) if '"raid"' in record}
    assert b'"collected":"2026-12-15"' in drops
    keys={"Stamina":"stamina","Intellect":"intellect","Spirit":"spirit","Armor":"armor",
          "Strength":"strength","Agility":"agility","Spellpower":"spell-power",
          "Damagespell":"spell-power","Healingspell":"healing","Frostspell":"frost-spell-power",
          "Spellpenetration":"spell-penetration","Manaregeneration":"mana-per-5",
          "Criticalstrikerating":"spell-critical-chance-percent","Hitrating":"spell-hit-chance-percent",
          "Frostresistance":"frost-resistance","Natureresistance":"nature-resistance",
          "Shadowresistance":"shadow-resistance","Arcaneresistance":"arcane-resistance"}
    for row in rows:
        item=row["id"]
        drop=raids.get(item,{})
        if drop.get("raid") in ("Barrow Deeps","Hyjal Summit","Onyxia's Lair") and drop["name"]==row["name"]:
            row["acquisition"]="raid"
            row["notes"].append(drop["raid"]+" · "+drop.get("from","Raid drop"))
        if item in range(280450,280460) and row.get("setKey")=="forever-set-2098":
            row["acquisition"]="raid"
        patch=changes.get(str(item))
        if not patch or patch["n"]!=row["name"]:
            continue
        for key,(_,value) in patch["c"].items():
            if key=="Damages" and "weapon" in row:
                low,high=map(int,value.split(" - "))
                row["weapon"].update(minimumDamage=low,maximumDamage=high)
            if key not in keys:
                continue
            if key=="Hitrating":
                value=value/10
            if key=="Criticalstrikerating":
                value=value/14
            row["stats"][keys[key]]=value
        row["notes"].append("Dec 14 raid hotfix · https://www.wowhead.com/forever/news/384226")
        if item==278221:
            row["stats"]["spell-power-vs-undead"]=26
            row["notes"].append("https://foreverchanges.pro/item/278221/eventide-blade")

def build(directory):
    meta=json.loads((directory/"meta.json").read_bytes())
    assert meta["build"]=="1.60.1.71346" and meta["chunkSize"]==2000
    rows=[]
    count=0
    hashes={}
    for index in meta["chunks"]:
        raw=(directory/f"chunk-{index}.json").read_bytes()
        hashes[index]=hashlib.sha256(raw).hexdigest()
        for key,r in json.loads(raw).items():
            assert int(key)==r["id"] and r["id"]//2000==index
            count+=1
            row=convert(r,meta)
            if row:
                rows.append(row)
    assert count==meta["counts"]["total"]
    apply_hotfix(directory, rows, hashes)
    return dict(build=meta["build"],generatedAt=meta["generatedAt"],sourceSha256=hashes,items=rows)

if __name__=="__main__":
    result=build(Path(sys.argv[1]))
    print(json.dumps(result,ensure_ascii=False,separators=(",",":")).replace('},{"id":','},\n{"id":'))

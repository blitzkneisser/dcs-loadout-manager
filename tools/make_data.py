"""Makes data\\aircraft.tsv, the station and weapon table built into the exe (only needed when DCS or pydcs has new aircraft or weapons).

  <python with pydcs> tools\\make_data.py --dcs <DCS World folder>

Rows (tab separated), the same format that data\\export_hook.lua writes from inside DCS:
  W  CLSID  name  weight kg  picture
  A  type id  name  P(lane) or H(elicopter)  flyable 0/1  span m  picture  missions "id:name,id:name"
  P  type id  station  label  order  z m (right wing positive)  y m  weapons "row,row,..." (row of W, from 0; "-" behind it = obsolete)
  R  type id  station  weapon row  R(equired) or F(orbidden)  other station  CLSIDs separated by "|" (empty text = station empty, "*" = any)

Station lists, weapon names and weights come from pydcs. Picture file names, display names and station positions are read
from the text files of the DCS installation where there are any. Rules (R) are only known inside DCS.
Where the stations are on the pictures is in data\\marks.tsv, which is kept by hand.
"""
import argparse, glob, os, re

import dcs, dcs.planes, dcs.helicopters
from dcs.weapons_data import weapon_ids

ap = argparse.ArgumentParser(); ap.add_argument("--dcs", required=True); arg = ap.parse_args()
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "data", "aircraft.tsv")
clean = lambda s: re.sub(r"\s+", " ", str(s)).strip()
types = {**dcs.planes.plane_map, **dcs.helicopters.helicopter_map}

# Names and pictures of the aircraft whose definition is not a text file in DCS
NAMES = {"L-39C": "L-39C Albatros", "L-39ZA": "L-39ZA Albatros", "A6E": "A-6E Intruder", "F-15ESE": "F-15E Strike Eagle", "Mi-8MT": "Mi-8MTV2", "UH-1H": "UH-1H Huey", "A-10C": "A-10C Warthog", "A-10C_2": "A-10C II Tank Killer",
         "FA-18C_hornet": "F/A-18C Lot 20 Hornet", "F-16C_50": "F-16CM bl.50 Viper", "AH-64D_BLK_II": "AH-64D Apache", "OH58D": "OH-58D Kiowa Warrior",
         "Ka-50": "Ka-50 Black Shark", "Ka-50_3": "Ka-50 Black Shark III", "F-15E": "F-15E (AI)",
         "F-14A-135-GR": "F-14A Tomcat", "F-14B": "F-14B Tomcat", "AV8BNA": "AV-8B N/A Harrier", "AJS37": "AJS-37 Viggen",
         "F-4E-45MC": "F-4E Phantom II", "F-4E": "F-4E (AI)", "CH-47Fbl1": "CH-47F Chinook", "OH-58D": "OH-58D (AI)", "AH-64D": "AH-64D (AI)",
         "MosquitoFBMkVI": "Mosquito FB Mk.VI", "SpitfireLFMkIX": "Spitfire LF Mk.IX", "SpitfireLFMkIXCW": "Spitfire LF Mk.IX CW", "Su-25T": "Su-25T Frogfoot",
         "M-2000C": "Mirage 2000C", "MiG-29 Fulcrum": "MiG-29A Fulcrum", "MiG-21Bis": "MiG-21bis", "C-130J-30": "C-130J-30 Hercules"}
PICS = {"CH-47Fbl1": "CH-47D.png", "C-130J-30": "C-130.png", "Ju-88A4": "JU-88A4.png", "B-17G": "B-17G.png", "UH-1H": "AB-212ASW.png", "F-4E-45MC": "F-4E.png", "QF-4E": "F-4E.png", "MiG-29A": "MIG-29.png", "MiG-29S": "MIG-29.png", "MiG-29G": "MIG-29.png",
        "Mirage 2000-5": "Mirage_2000-5.png", "Tornado GR4": "Tornado_GR3.png", "Tornado IDS": "Tornado_IDS.png", "E-2C": "E-2D.png", "OH-58D": "OH-58.png",
        "RQ-1A Predator": "RQ-1A_Predator.png", "MQ-9 Reaper": "MQ-9_Reaper.png", "S-3B Tanker": "S-3B-2.png", "F-16A MLU": "F-16A-2.png", "F-16C bl.50": "F-16C.png",
        "F-16C bl.52d": "F-16C.png", "F/A-18A": "FA-18A.png", "F/A-18C": "FA-18A.png", "FA-18C_hornet": "FA-18A.png", "AH-64D_BLK_II": "AH-64D.png", "Mi-28N": "Mi-28N.png",
        "TF-51D": "TF-51D.png", "P-51D-30-NA": "P-51D.png", "KC135MPRS": "KC135.png", "A-10C": "A-10A.png", "F-5E-3": "F-5E.png", "F-5E-3_FC": "F-5E.png", "F-86F_FC": "F-86F Sabre.png", "MiG-15bis_FC": "MiG-15bis.png", "F-15ESE": "F-15E.png",
        "A6E": "A-6E.png", "I-16": "I-16-24.png", "WingLoong-I": "WD1K.png", "P-47D-30bl1": "P-47D-30.png", "A-10C_2": "A-10A.png", "Su-24MR": "Su-24MR.png"}

# Things pydcs leaves out, read in the text files of DCS: stations where the pylon itself can be taken off, and missiles
CLEAN = {"F-16C_50": range(2, 9), "FA-18C_hornet": (2, 3, 5, 7, 8), "Ka-50_3": (5, 6), "MiG-29 Fulcrum": (1, 2, 3, 5, 6, 7), "MB-339A": (2, 3, 4, 7, 8, 9), "MB-339APAN": (2, 3, 4, 7, 8, 9), "F-15ESE": (2, 8, 14), "FW-190A8": (1,),
         "C-130J-30": (1, 2), "F-14B": range(2, 8), "F-14BU": range(2, 8), "F-14A-135-GR": range(2, 8), "F-14A-135-GR-Early": range(2, 8), "F-14A-95-GR": range(2, 8)}
EXTRA = {"SA342Mistral": {1: ("{MBDA_MistralD}", "Mistral IR AAM (right)"), 2: ("{MBDA_MistralG}", "Mistral IR AAM (left)"), 3: ("{MBDA_MistralD}", "Mistral IR AAM (right)"), 4: ("{MBDA_MistralG}", "Mistral IR AAM (left)")}}
PULLED = {"clsid": "<CLEAN>", "name": "No pylon (clean)", "weight": 0}
F14 = {1: "1A", 2: "1B", 3: "2", 4: "3", 5: "4", 6: "5", 7: "6", 8: "7", 9: "8B", 10: "8A"}

# ---- what the installation says as text
name_of, pic_of, pos_of, label_of, have = {}, {}, {}, {}, set()
for f in glob.glob(os.path.join(arg.dcs, "MissionEditor", "data", "images", "Loadout", "Units", "*.png")) + \
         glob.glob(os.path.join(arg.dcs, "CoreMods", "**", "*.png"), recursive=True) + glob.glob(os.path.join(arg.dcs, "Mods", "tech", "**", "*.png"), recursive=True):
    if "\\units\\" not in f.lower() and "\\imagesgui\\" not in f.lower(): continue
    with open(f, "rb") as h: head = h.read(24)
    w, hgt = int.from_bytes(head[16:20], "big"), int.from_bytes(head[20:24], "big")
    if w >= 512 and w == 2 * hgt: have.add(os.path.basename(f).lower())          # front views are 2:1, weapon symbols are square
for f in glob.glob(os.path.join(arg.dcs, "CoreMods", "**", "*.lua"), recursive=True):
    if re.search(r"\\(Liveries|UnitPayloads|Cockpit)\\", f, re.I): continue
    text = open(f, encoding="utf-8", errors="replace").read(); text = re.sub(r"--\[\[.*?\]\]", "", text, flags=re.S); text = re.sub(r"--[^\n]*", "", text)
    ids = [t for t in re.findall(r"\bName\s*=\s*['\"]([^'\"]+)['\"]", text) if t in types]
    if not ids: continue
    m = next((x for x in re.finditer(r"\bPicture\s*=\s*[^\n]*?([^/'\"]+\.png)['\"]", text) if x[1].lower() in have), None)
    at = re.search(r"\bName\s*=\s*['\"]" + re.escape(ids[0]) + "['\"]", text).end(); d = re.compile(r"\bDisplayName\s*=\s*_\(\s*['\"]([^'\"]+)['\"]").search(text, at)
    st = {int(a): (float(z), float(y)) for a, y, z in re.findall(r"\bpylon\(\s*(\d+)\s*,[^,]+,[^,]+,\s*(-?[\d.]+)\s*,\s*(-?[\d.]+)\s*,", text)}
    label = {}
    for x in re.split(r"\bpylon\(", text)[1:]:
        k = re.match(r"\s*(\d+)\s*,", x); q = re.search(r"\bDisplayName\s*=\s*(?:_\(\s*)?['\"]([^'\"]*)['\"]", x[:700].split("CLSID")[0])
        if k and q: label[int(k[1])] = q[1].lstrip("@")
    for t in ids:
        if len(ids) == 1 and label: label_of.setdefault(t, label)
        if m: pic_of.setdefault(t, m[1])
        if d and len(ids) == 1: name_of.setdefault(t, d[1])
        if len(ids) == 1 and st: pos_of.setdefault(t, st)

# ---- tables
rows, index = [], {}
def weapon(d):
    k = d["clsid"]
    if k not in index: index[k] = len(index); rows.append(("W", k, clean(d["name"]), round(d.get("weight") or 0, 1), ""))
    return index[k]

planes, nopic = [], []
for t, c in sorted(types.items(), key=lambda kv: kv[0].lower()):
    st = []
    for n in sorted(c.pylons):
        p = getattr(c, "Pylon%d" % n, None)
        l = [weapon(v[1]) for v in vars(p).values() if isinstance(v, tuple) and len(v) > 1 and isinstance(v[1], dict)] if p else []
        if n in EXTRA.get(t, {}): l.append(weapon({"clsid": EXTRA[t][n][0], "name": EXTRA[t][n][1], "weight": 18.7}))
        if n in CLEAN.get(t, ()) or (t.startswith(("Mirage-F1", "F-104")) and n < 8): l.append(weapon(PULLED))
        st.append((n, list(dict.fromkeys(l))))
    if not any(l for _, l in st): continue
    pic = PICS.get(t) or next((x for x in (t + ".png", t.replace(" ", "_") + ".png") if x.lower() in have), "") or pic_of.get(t, "")
    if not pic and t.startswith("Mirage-F1"): pic = "Mirage-F1B.png" if t.startswith("Mirage-F1B") or t in ("Mirage-F1DDA",) else "Mirage-F1.png"
    if not pic and t.startswith("F-14"): pic = "F-14B.png"
    if pic.lower() not in have: nopic.append((t, pic)); pic = ""
    pos = pos_of.get(t, {}); known = all(n in pos for n, _ in st) and len({pos[n][0] for n, _ in st}) > 1
    planes.append(("A", t, clean(NAMES.get(t) or name_of.get(t) or t), "H" if c.helicopter else "P", int(bool(c.flyable)), round(c.width or 0, 2), pic,
                   ",".join("%d:%s" % (k.id, k.name) for k in c.tasks)))
    for n, l in st: planes.append(("P", t, n, F14.get(n, "") if t.startswith("F-14") else label_of.get(t, {}).get(n, ""), "", pos[n][0] if known else "", pos[n][1] if known else "", ",".join(map(str, l))))
# weapons that are on no station of a known aircraft: names for presets of others
for k, v in sorted(weapon_ids.items()): weapon(v)
with open(OUT, "w", encoding="utf-8", newline="\n") as f:
    for r in rows + planes: f.write("\t".join(map(str, r)) + "\n")
print(len(rows), "weapons,", sum(r[0] == "A" for r in planes), "aircraft,", sum(r[0] == "P" for r in planes), "stations;", os.path.getsize(OUT), "bytes")
print("no picture:", nopic); print("positions:", len({r[1] for r in planes if r[0] == "P" and r[5] != ""}))

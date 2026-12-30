"""Gives the sculpts their low poly finish: brings every part down to its number of triangles in B, with flat facets.
Rewrites the "# Low poly" block at the end of the .sculta files and leaves GLBs and previews in the output folder.
Usage: python3 tools/art/sculta/facet.py <output folder> [model...]     (then bake_models.py paints the GLBs)
"""
import re,subprocess,sys
from pathlib import Path
from multiprocessing.pool import ThreadPool
SC=str(Path.home()/"src/sculta/target/release/sculta")
# Triangles per part; 0 keeps the mesh and only makes it flat. Add new models here.
B=dict(
 bacterium=dict(body=300,flagellum=70), staph=dict(cluster=330), streptococcus=dict(body=300), tuberculosis=dict(body=300),
 salmonella=dict(body=420,tail_l=48,tail_r=48), klebsiella=dict(capsule=320),
 influenza=dict(body=110,spikes=620), aspergillus=dict(body=110,spores=620,tail=50), entamoeba=dict(body=420), candida=dict(body=170,buds=260,tail=110), trypanosoma=dict(body=170,fin=70,tail=44),
 macrophage_gun=dict(receiver=440,muscle=300,grip=100,nozzle=170,chamber=80),
 neutrophil_smg=dict(receiver=440,muscle=260,grip=100,chamber=100),
 bcell_sniper=dict(receiver=520,muscle=220,grip=100,scope_lens=24,chamber=60),
 nkt_shotgun=dict(receiver=420,bone=420,grip=100,chamber=90),
 macrophage_mortar=dict(receiver=440,muscle=320,grip=100,nozzle=200,chamber=110),
 neutrophil_spray=dict(receiver=400,muscle=260,grip=100,chamber=130),
 bcell_repeater=dict(receiver=560,muscle=240,grip=100,chamber=60),
 nkt_double=dict(receiver=440,bone=440,grip=100,chamber=70),
 organ=dict(core=420,ring_band=190,pedestal=110),
 tumor=dict(body=420), objective=dict(node_body=360,node_cord=230,wound_lips=300,wound_blood=70,artery_wall=0,artery_blood=0,red_cell=0,
  strand_spine=420,strand_rungs=0,base=0,nerve_body=420,nerve_core=0,plaque=0,pacer_can=0,pacer_flesh=300),
 fx_props=dict(nucleoid=220,chunk=28,shred=0,claw=140),
 lobby_people=dict(doctor_coat=260,doctor_skin=300,doctor_dark=110,doctor_hair=90,doctor_kit=260,mac_body=340,mac_core=60,neutro_body=340,neutro_core=80,b_body=130,b_arms=420,b_core=50,nkt_body=260,nkt_claws=260,nkt_core=50),
 lobby_ward=dict(bed_frame=420,bed_sheet=80,bed_blanket=170,bed_patient=260,monitor_case=420,monitor_leads=110,iv_stand=260,iv_bag=70,iv_line=90,vent_case=320,vent_bellows=90,vent_hose=160),
 lobby_lab=dict(bench_body=0,bench_glass=420,bench_vials=0,scope_body=260,centrifuge_body=240,centrifuge_rotor=110,cabinet_body=0,cabinet_jars=420,lamp_arm=220,lamp_bulbs=140,door_body=520,tube_base=260,tube_cap=260,growth_flesh=520),
)
out=Path(sys.argv[1]); here=Path(__file__).parent; out.mkdir(parents=True, exist_ok=True)
def run(name,src,*extra):
    f=out/f"{name}.sculta"; f.write_text(src)
    r=subprocess.run([SC,"eval","--strict","--scene","--out",str(out/f"{name}.glb"),"--render",str(out/f"{name}.png"),"--view","iso","--size","560",str(f)],capture_output=True,text=True,timeout=200)
    t=r.stdout+r.stderr
    if "ERR" in t or r.returncode: print(name,t[-600:])
    return {m[1]:int(m[2]) for m in re.finditer(r"^- (\w+): V=\d+ F=(\d+)",t,re.M)}
def one(name):
    src=(here/f"{name}.sculta").read_text()
    src=src[:src.index("# Low poly:")] if "# Low poly:" in src else src
    raw=re.sub(r"\s*\| smooth\(60\) \| unwrap\(angle=(?:a|\d+), margin=[\d.]+\)","",src).rstrip()+"\n"
    n=run(name,raw)
    if not n: return name,"FAILED"
    want=B[name]; keep={k:min(1,w/n[k]) if w else 1 for k,w in want.items()}
    for _ in range(3): # voxel meshes count in quads at first, so measure and correct
        tail="# Low poly: how much of each part's mesh stays, flat facets like the arena's.\ndef facet(m, keep) = m | decimate(keep) | flat() | unwrap(angle=40, margin=0.01)\n"
        for part in want:
            tail+=f"{part} = facet({part}, {keep[part]:.4f})\n" if keep[part]<1 else f"{part} = {part} | flat() | unwrap(angle=40, margin=0.01)\n"
        m=run(name,raw+tail)
        if not m: return name,"FAILED"
        off=[k for k,w in want.items() if w and m[k]>1.25*w]
        if not off: break
        for k in off: keep[k]*=want[k]/m[k]
    if m: (here/f"{name}.sculta").write_text(raw+tail)
    return name,m
names=sys.argv[2:] or list(B)
for r in ThreadPool(12).imap_unordered(one,names): print(*r)

import sys; import os; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from lib import *
OUT=os.path.join(os.path.dirname(os.path.abspath(__file__)),"sortie","final")+os.sep; os.makedirs(OUT,exist_ok=True)
L,P=170.0,105.0; HF,HB=32.0,50.0; R=7.0; W=2.4; TP=2.5
ang=np.degrees(np.arctan((HB-HF)/P))
def hullbox(inset,hf,hb,r,z0=0):
    cs=[cyl(2*r,HB+20-z0).translate([x,y,z0]) for x in [inset+r,L-inset-r] for y in [inset+r,P-inset-r]]
    prism=m3.Manifold.batch_hull(cs)
    t=(HB-HF)/P; k=np.sqrt(1+t*t)
    return prism.trim_by_plane([0,t/k,-1/k],-hf/k)
def ztop(y): return HF+(HB-HF)*y/P
def on_slope(part,x,y): return part.rotate([ang,0,0]).translate([x,y,ztop(y)])
# ---------- positions (vue de dessus, y vers l'arriere)
pots=[(28+i*19,22) for i in range(4)]
swA=[(30+i*32,80) for i in range(3)]
bx,by=134,19
swB=[(bx,by-3),(bx+16,by+19),(bx,by+48),(bx+16,by+67)]   # +3 mm sur le switch du bout
bosses=[(8.5,8.5),(L-8.5,8.5),(8.5,P-8.5),(L-8.5,P-8.5)]
# ---------- COQUE
outer=hullbox(0,HF,HB,R)
inner=hullbox(W,HF-TP*np.sqrt(1+((HB-HF)/P)**2),0,R-W,z0=-1)
shell=outer-inner
for x,y in bosses:
    b=cyl(9,ztop(y)+3).translate([x,y,0]) ^ outer
    shell=shell+(b-cyl(2.8,15).translate([x,y,-1]))
for x,y in pots: shell=shell-on_slope(cyl(7.5,30).translate([0,0,-15]),x,y)
for x,y in swA+swB: shell=shell-on_slope(cyl(12,30).translate([0,0,-15]),x,y)
# passage cable USB (mur arriere)
cx=85
usb=(box(7.5,10,6).translate([cx-3.75,P-6,-1])+cyl(7.5,10).rotate([-90,0,0]).translate([cx,P-6,5]))
shell=shell-usb
# ---------- SOCLE
M=8; SL,SP=L+2*M,P+2*M; ST=6
socle=m3.Manifold.batch_hull([cyl(24,ST).translate([x,y,0]) for x in [12,SL-12] for y in [12,SP-12]]).translate([-M,-M,-ST])
for x,y in bosses:
    socle=socle-cyl(3.4,ST+2).translate([x,y,-ST-1])-cyl(6.6,3.5).translate([x,y,-ST-0.01])
feetpos=[(30-M,14-M),(SL-30-M,14-M),(30-M,SP-14-M),(SL-30-M,SP-14-M)]
for x,y in feetpos: socle=socle-cyl(14.4,1.0).translate([x,y,-ST-0.01])
# rebord de centrage (4 segments, evite les fûts)
g=0.4
rails=[box(L-2*W-2*g-40,1.6,2.5).translate([W+g+20,W+g,0]),
       box(L-2*W-2*g-40,1.6,2.5).translate([W+g+20,P-W-g-1.6,0]),
       box(1.6,P-2*W-2*g-40,2.5).translate([W+g,W+g+20,0]),
       box(1.6,P-2*W-2*g-40,2.5).translate([L-W-g-1.6,W+g+20,0])]
rails=[r-box(14,5,3).translate([cx-7,P-W-g-3,-0.5]) for r in rails]   # degagement USB
for r in rails: socle=socle+r
# support de carte (calage + 3 clips), tourne pour que le cote USB regarde l'arriere
BX,BY=60.6,57.6; stand=3; board=1.6
def tray_features():
    t=m3.Manifold(); x0,y0=0,0; top=stand+board+1.6; arm=6; Wt=2.2
    for cxx,sx in [(x0,1),(x0+BX,-1)]:
        for cy,sy in [(y0,1),(y0+BY,-1)]:
            t=t+box(arm+Wt,Wt,top).translate([cxx-(Wt if sx>0 else arm),cy-(Wt if sy>0 else 0),0])
            t=t+box(Wt,arm+Wt,top).translate([cxx-(Wt if sx>0 else 0),cy-(Wt if sy>0 else arm),0])
            t=t+box(5,5,stand).translate([cxx if sx>0 else cxx-5,cy if sy>0 else cy-5,0])
    zb=stand+board
    def clip(w=7,tk=1.5):
        prof=[(-tk,0),(0,0),(0,zb+0.1),(1.0,zb+0.1),(1.0,zb+0.6),(0,zb+2.2),(-tk,zb+2.2)]
        return m3.CrossSection([prof]).extrude(w).rotate([90,0,0])
    for yc in [y0+BY-12,y0+12]: t=t+clip().translate([x0,yc+3.5,0])
    t=t+clip().rotate([0,0,-90]).translate([x0+BX-12-3.5,y0+BY,0])
    return t
tr=tray_features().rotate([0,0,-90])      # bord gauche (USB) -> arriere
bb=tr.bounding_box()
px0,py1=cx-BY/2,P-W-8                       # poche centree sur le passage USB, 8 mm du mur
tr=tr.translate([px0-0.0-(-0.0),0,0])
# repositionner : apres rotation, la poche occupe x in [0,BY], y in [-BX,0]
tr=tray_features().rotate([0,0,-90]).translate([px0,py1,0])
socle=socle+tr
# clips de cables (petites arches)
def arche(rot=0):
    a=box(10,5,9)-box(7,7,6).translate([1.5,-1,-0.01])
    return a.translate([-5,-2.5,0]).rotate([0,0,rot])
arches=[(25,60,0),(25,85,0),(60,78,90),(150,45,90),(145,97,0),(118,20,0)]
for x,y,rt in arches: socle=socle+arche(rt).translate([x,y,0])
# ---------- PATINS TPU
pied=cyl(14,2.5)
# ---------- export
def save(m,name):
    tm=to_trimesh(m); print(name,tm.is_watertight,tm.bounds.round(1).tolist()); tm.export(OUT+name+".stl")
# coque retournee : face du dessus a plat sur le plateau
sh_print=shell.rotate([180-ang,0,0]); bbx=sh_print.bounding_box(); sh_print=sh_print.translate([-bbx[0],-bbx[1],-bbx[2]])
save(sh_print,"1_coque_imprimer_dessus_sur_plateau")
so_print=socle.translate([M,M,ST]); save(so_print,"2_socle")
save(m3.Manifold.batch_boolean([pied.translate([i*18,0,0]) for i in range(4)],m3.OpType.Add),"3_patins_TPU_x4")
# ---------- apercus
knobs=m3.Manifold(); metal=m3.Manifold()
for x,y in pots: knobs=knobs+on_slope(cyl(15,15).translate([0,0,1])+cyl(12,2).translate([0,0,16]),x,y)
for x,y in swA+swB:
    metal=metal+on_slope(cyl(11,3)+cyl(3,13).translate([0,0,3]).rotate([10,0,0])+m3.Manifold.sphere(2.8,32).translate([0,-2.6,15.5]),x,y)
feet=sum([pied.translate([x,y,-ST-2.5+1]) for x,y in feetpos],m3.Manifold())
cable=cyl(5,25).rotate([-90,0,0]).translate([cx,P-3,4])
parts=[(shell,(0.2,0.22,0.26)),(socle,(0.95,0.52,0.12)),(feet,(0.08,0.08,0.08)),(knobs,(0.1,0.1,0.1)),(metal,(0.82,0.83,0.86)),(cable,(0.1,0.1,0.1))]
render_multi(parts,OUT+"apercu_assemble.png","Boîtier final assemblé",elev=30,azim=-62)
render_multi([(socle,(0.95,0.52,0.12))],OUT+"apercu_socle.png","Socle : support de carte à clips, clips de câbles, rebord de centrage",elev=50,azim=-60)
render_multi([(shell.rotate([180,0,0]),(0.2,0.22,0.26))],OUT+"apercu_coque_dessous.png","Coque vue de dessous : fûts de vis, passage USB",elev=55,azim=-120)
render_multi([(shell,(0.2,0.22,0.26)),(socle,(0.95,0.52,0.12))],OUT+"apercu_profil.png","Profil (pente ~10°)",elev=3,azim=0)

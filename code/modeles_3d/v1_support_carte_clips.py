import sys; import os; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from lib import *
OUT=os.path.join(os.path.dirname(os.path.abspath(__file__)),"sortie","tests")+os.sep; os.makedirs(OUT,exist_ok=True)
BX,BY=60.6,57.6; W=2.2; base_t=2; stand=3; board=1.6
OX,OY=BX+2*W+8,BY+2*W+8
tray=box(OX,OY,base_t)
x0,y0=(OX-BX)/2,(OY-BY)/2
top=base_t+stand+board+1.6
arm=6
for cx,sx in [(x0,1),(x0+BX,-1)]:
    for cy,sy in [(y0,1),(y0+BY,-1)]:
        wx=box(arm+W,W,top).translate([cx-(W if sx>0 else arm),cy-(W if sy>0 else 0),0])
        wy=box(W,arm+W,top).translate([cx-(W if sx>0 else 0),cy-(W if sy>0 else arm),0])
        ledge=box(5,5,base_t+stand).translate([cx if sx>0 else cx-5,cy if sy>0 else cy-5,0])
        tray=tray+wx+wy+ledge
zb=base_t+stand+board  # dessus de la carte
def clip(w=7,t=1.5):
    prof=[(-t,0),(0,0),(0,zb+0.1),(1.0,zb+0.1),(1.0,zb+0.6),(0,zb+2.2),(-t,zb+2.2)]
    s=m3.CrossSection([prof]).extrude(w)          # (n,z,w)
    return s.rotate([90,0,0])                      # (n,-w,z)
# 2 clips sur le bord gauche (cote USB), 1 en haut pres du coin droit
for yc in [y0+BY-12, y0+12]:
    tray=tray+clip().translate([x0,yc+3.5,0])
c=clip().rotate([0,0,-90]).translate([x0+BX-12-3.5,y0+BY,0])
tray=tray+c
tray=tray-text_solid("60 x 57",5,1).translate([OX/2,OY/2,base_t-0.6])
tray=tray-text_solid("USB",4,1).rotate([0,0,90]).translate([x0+6,OY/2-2,base_t-0.6])
tm=to_trimesh(tray); print(tm.is_watertight, tm.bounds.round(1).tolist())
tm.export(OUT+"test2_support_carte.stl")
render(tray,OUT+"test2_support_carte.png","Test 2 (v2) : support de carte avec 3 clips")

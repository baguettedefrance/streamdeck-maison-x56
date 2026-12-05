import sys; import os; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from lib import *
OUT=os.path.join(os.path.dirname(os.path.abspath(__file__)),"sortie","tests")+os.sep; os.makedirs(OUT,exist_ok=True)
# ---- Test 1 : gabarit de percage
T=2.5
plate=box(100,52,T)
rowA=[6.0,6.5,7.0,7.5,8.0]; rowB=[10.5,11.0,11.5,12.0,12.5]
for i,d in enumerate(rowA):
    x=12+i*19; plate=plate-cyl(d,10).translate([x,36,-1])
    plate=plate-text_solid(f"{d:.1f}",4,1).translate([x,46.5,T-0.6])
for i,d in enumerate(rowB):
    x=12+i*19; plate=plate-cyl(d,10).translate([x,14,-1])
    plate=plate-text_solid(f"{d:.1f}",4,1).translate([x,3.5,T-0.6])
plate.to_mesh(); to_trimesh(plate).export(OUT+"test1_gabarit_percage.stl")
render(plate,OUT+"test1_gabarit_percage.png","Test 1 : gabarit de perçage (épaisseur 2,5 mm)",elev=55)
# ---- Test 2 : support de carte 60 x 57
BX,BY=60.6,57.6; W=2.2; base_t=2; stand=3; board=1.6
OX,OY=BX+2*W+4,BY+2*W+4
tray=box(OX,OY,base_t)
x0,y0=(OX-BX)/2,(OY-BY)/2
top=base_t+stand+board+1.6
arm=8
for cx,sx in [(x0,1),(x0+BX,-1)]:
    for cy,sy in [(y0,1),(y0+BY,-1)]:
        # L walls outside pocket
        wx=box(arm+W,W,top).translate([cx-(W if sx>0 else arm),cy-(W if sy>0 else 0),0])
        wy=box(W,arm+W,top).translate([cx-(W if sx>0 else 0),cy-(W if sy>0 else arm),0])
        ledge=box(5,5,base_t+stand).translate([cx if sx>0 else cx-5,cy if sy>0 else cy-5,0])
        tray=tray+wx+wy+ledge
tray=tray-text_solid("60 x 57",5,1).translate([OX/2,OY/2,base_t-0.6])
to_trimesh(tray).export(OUT+"test2_support_carte.stl")
render(tray,OUT+"test2_support_carte.png","Test 2 : support de carte 60 x 57 mm (sans vis)")
print("ok")

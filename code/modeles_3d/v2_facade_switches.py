import sys; import os; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from lib import *
OUT=os.path.join(os.path.dirname(os.path.abspath(__file__)),"sortie","V2")+os.sep; os.makedirs(OUT,exist_ok=True)
T=2.5; D=12.0
# Plaque A : 3 switches en ligne, 32 mm entre centres
A=box(100,24,T)
for i in range(3):
    x=18+i*32; A=A-cyl(D,10).translate([x,12,-1])
A=A-text_solid("A  32 mm",4,1).translate([50,3,T-0.6])
# Plaque B : 4 switches en zigzag (releves sur photo, +-1 mm)
pts=[(0,0),(16,19),(0,48),(16,67)]
B=box(42,85,T)
ox,oy=13,9
for i,(x,y) in enumerate(pts):
    B=B-cyl(D,10).translate([ox+x,oy+y,-1])
B=B-text_solid("B",5,1).translate([33,6,T-0.6])
for nm,m in [("V2_test_plaque_A_3switches",A),("V2_test_plaque_B_4switches",B)]:
    tm=to_trimesh(m); print(nm,tm.is_watertight,tm.bounds.round(1).tolist()); tm.export(OUT+nm+".stl")
render(A,OUT+"V2_test_plaque_A_3switches.png","V2 : plaque A, 3 switches à 32 mm",elev=55)
render(B,OUT+"V2_test_plaque_B_4switches.png","V2 : plaque B, 4 switches en zigzag",elev=55)

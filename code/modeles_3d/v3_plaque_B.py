import sys; import os; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from lib import *
OUT=os.path.join(os.path.dirname(os.path.abspath(__file__)),"sortie","V3")+os.sep; os.makedirs(OUT,exist_ok=True)
T=2.5; D=12.0
for dec in [1.0,2.0]:
    pts=[(0,-dec),(16,19),(0,48),(16,67)]
    B=box(42,88,T); ox,oy=13,12
    for x,y in pts: B=B-cyl(D,10).translate([ox+x,oy+y,-1])
    B=B-text_solid(f"B +{dec:.0f}",4.5,1).translate([31,4,T-0.6])
    nm=f"V3_test_plaque_B_plus{dec:.0f}mm"
    tm=to_trimesh(B); print(nm,tm.is_watertight); tm.export(OUT+nm+".stl")
    render(B,OUT+nm+".png",f"V3 : plaque B, switch du bout décalé de {dec:.0f} mm",elev=55)

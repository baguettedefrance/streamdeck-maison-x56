import sys; import os; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from lib import *
OUT=os.path.join(os.path.dirname(os.path.abspath(__file__)),"sortie","apercu")+os.sep; os.makedirs(OUT,exist_ok=True)
L,P=170,105; HF,HB=28,45; R=7
ang=np.degrees(np.arctan((HB-HF)/P))
def corners(h_front,h_back,r,inset=0):
    cs=[]
    for x in [r+inset,L-r-inset]:
        for y,h in [(r+inset,h_front),(P-r-inset,h_back)]:
            cs.append(cyl(2*r,h).translate([x,y,0]))
    return m3.Manifold.batch_hull(cs)
shell=corners(HF,HB,R)
def ztop(y): return HF+(HB-HF)*y/P
def on_slope(part,x,y): return part.rotate([ang,0,0]).translate([x,y,ztop(y)])
pots=[(28+i*19,24) for i in range(4)]
swA=[(30+i*32,78) for i in range(3)]
bx,by=132,16
swB=[(bx,by),(bx+16,by+19),(bx,by+48),(bx+16,by+67)]
# trous (visuels)
for x,y in pots: shell=shell-on_slope(cyl(7.5,20).translate([0,0,-10]),x,y)
for x,y in swA+swB: shell=shell-on_slope(cyl(12,20).translate([0,0,-10]),x,y)
# socle
socle=m3.Manifold.batch_hull([cyl(2*10,6).translate([x,y,-6]) for x in [-1,L+1] for y in [-1,P+1]]).translate([0,0,0])
socle=m3.Manifold.batch_hull([cyl(20,6).translate([x,y,-6]) for x in [0,L] for y in [0,P]])
feet=sum([cyl(14,2).translate([x,y,-8]) for x in [12,L-12] for y in [12,P-12]],m3.Manifold())
knobs=m3.Manifold(); skirts=m3.Manifold()
for x,y in pots:
    k=cyl(15,15).translate([0,0,1])+cyl(12,2).translate([0,0,16]); k=k-cyl(1.5,3).translate([0,5,15])
    knobs=knobs+on_slope(k,x,y); skirts=skirts+on_slope(cyl(19,1.5),x,y)
metal=m3.Manifold()
for x,y in swA+swB:
    s=cyl(11,3)+cyl(3,13).translate([0,0,3]).rotate([10,0,0])+m3.Manifold.sphere(2.8,32).translate([0,-2.6,15.5])
    metal=metal+on_slope(s,x,y)
usb=cyl(5,20).rotate([90,0,0]).translate([L/2,P+20,10])
parts=[(shell,(0.22,0.24,0.28)),(socle,(0.95,0.52,0.12)),(feet,(0.08,0.08,0.08)),
       (knobs,(0.1,0.1,0.1)),(skirts,(0.95,0.52,0.12)),(metal,(0.82,0.83,0.86)),(usb,(0.1,0.1,0.1))]
render_multi(parts,OUT+"apercu_final_3-4.png","Aperçu du boîtier final (vue de trois-quarts)",elev=32,azim=-62)
render_multi(parts,OUT+"apercu_final_dessus.png","Aperçu du boîtier final (vue de dessus)",elev=80,azim=-90)
render_multi(parts,OUT+"apercu_final_profil.png","Aperçu du boîtier final (profil : inclinaison ~9°)",elev=5,azim=0)
print("ok", round(ang,1))

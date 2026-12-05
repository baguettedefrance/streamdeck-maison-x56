import numpy as np, manifold3d as m3, trimesh
from matplotlib.textpath import TextPath
from matplotlib.font_manager import FontProperties
from shapely.geometry import Polygon
from shapely.ops import unary_union

def box(x,y,z,center_xy=False):
    b=m3.Manifold.cube([x,y,z])
    return b.translate([-x/2,-y/2,0]) if center_xy else b
def cyl(d,h,n=96):
    return m3.Manifold.cylinder(h,d/2,d/2,n)

def text_solid(s,size,h,font="DejaVu Sans:bold"):
    tp=TextPath((0,0),s,size=size,prop=FontProperties(family="DejaVu Sans",weight="bold"))
    polys=[Polygon(p) for p in tp.to_polygons() if len(p)>2]
    # even-odd fill: xor all
    geom=None
    for p in polys:
        p=p.buffer(0)
        geom=p if geom is None else geom.symmetric_difference(p)
    geoms=getattr(geom,'geoms',[geom])
    contours=[]
    for g in geoms:
        contours.append(list(g.exterior.coords)[:-1])
        for i in g.interiors: contours.append(list(i.coords)[:-1][::-1])
    cs=m3.CrossSection(contours,m3.FillRule.EvenOdd)
    solid=cs.extrude(h)
    bb=solid.bounding_box()
    return solid.translate([-(bb[0]+bb[3])/2,-(bb[1]+bb[4])/2,0])

def to_trimesh(man):
    mesh=man.to_mesh()
    return trimesh.Trimesh(vertices=np.asarray(mesh.vert_properties)[:,:3],faces=np.asarray(mesh.tri_verts))

def render(man,path,title,elev=35,azim=-60):
    import matplotlib; matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    from mpl_toolkits.mplot3d.art3d import Poly3DCollection
    tm=to_trimesh(man)
    tris=tm.vertices[tm.faces]
    light=np.array([0.4,-0.5,0.8]);light/=np.linalg.norm(light)
    shade=np.clip(tm.face_normals@light,0,1)*0.65+0.3
    base=np.array([0.95,0.55,0.15])
    cols=np.outer(shade,base); cols=np.clip(cols,0,1)
    fig=plt.figure(figsize=(9,7),dpi=130); ax=fig.add_subplot(111,projection='3d')
    ax.add_collection3d(Poly3DCollection(tris,facecolors=cols,edgecolors='none'))
    mn,mx=tm.bounds; c=(mn+mx)/2; r=(mx-mn).max()/2
    ax.set_xlim(c[0]-r,c[0]+r);ax.set_ylim(c[1]-r,c[1]+r);ax.set_zlim(c[2]-r,c[2]+r)
    ax.set_box_aspect([1,1,1]); ax.view_init(elev,azim); ax.set_axis_off()
    ax.set_title(title,fontsize=13)
    fig.savefig(path,bbox_inches='tight',facecolor='white'); plt.close(fig)

def render(man,path,title,elev=35,azim=-60,W=1100,H=850,color=(0.95,0.55,0.15)):
    """Simple z-buffer renderer (orthographic) -> PNG."""
    import matplotlib; matplotlib.use("Agg"); import matplotlib.pyplot as plt
    tm=to_trimesh(man) if not isinstance(man,trimesh.Trimesh) else man
    e,a=np.radians(elev),np.radians(azim)
    # camera basis
    fwd=np.array([np.cos(e)*np.cos(a),np.cos(e)*np.sin(a),np.sin(e)])  # towards camera
    right=np.cross([0,0,1],fwd); right/=np.linalg.norm(right); up=np.cross(fwd,right)
    V=tm.vertices-tm.bounds.mean(0)
    P=np.stack([V@right,V@up,V@fwd],1)
    span=max(np.ptp(P[:,0])/W,np.ptp(P[:,1])/H)*1.12
    sx=(P[:,0]/span)+W/2; sy=H/2-(P[:,1]/span); z=P[:,2]
    light=np.array([0.3,-0.4,0.85]);light/=np.linalg.norm(light)
    n=tm.face_normals; sh=np.clip(n@light,0,1)*0.6+0.35
    col=np.clip(np.outer(sh,color),0,1)
    img=np.ones((H,W,3)); zb=np.full((H,W),-1e9)
    F=tm.faces; facing=(n@fwd)>-1e-6
    for fi in np.nonzero(facing)[0]:
        i0,i1,i2=F[fi]; xs=sx[[i0,i1,i2]]; ys=sy[[i0,i1,i2]]; zs=z[[i0,i1,i2]]
        x0,x1=int(max(xs.min(),0)),int(min(xs.max()+1,W)); y0,y1=int(max(ys.min(),0)),int(min(ys.max()+1,H))
        if x0>=x1 or y0>=y1: continue
        gx,gy=np.meshgrid(np.arange(x0,x1)+0.5,np.arange(y0,y1)+0.5)
        d=(ys[1]-ys[2])*(xs[0]-xs[2])+(xs[2]-xs[1])*(ys[0]-ys[2])
        if abs(d)<1e-12: continue
        w0=((ys[1]-ys[2])*(gx-xs[2])+(xs[2]-xs[1])*(gy-ys[2]))/d
        w1=((ys[2]-ys[0])*(gx-xs[2])+(xs[0]-xs[2])*(gy-ys[2]))/d
        w2=1-w0-w1
        m=(w0>=-1e-6)&(w1>=-1e-6)&(w2>=-1e-6)
        zz=w0*zs[0]+w1*zs[1]+w2*zs[2]
        sub=zb[y0:y1,x0:x1]; upd=m&(zz>sub)
        sub[upd]=zz[upd]; img[y0:y1,x0:x1][upd]=col[fi]
    fig=plt.figure(figsize=(W/100,H/100+0.5),dpi=100)
    ax=fig.add_axes([0,0,1,H/(H+50)]); ax.imshow(img); ax.axis('off')
    fig.suptitle(title,fontsize=15,y=0.99)
    fig.savefig(path,facecolor='white'); plt.close(fig)

def render_multi(parts,path,title,elev=30,azim=-65,W=1300,H=950):
    """parts: list of (manifold, rgb). Same z-buffer renderer, several colours."""
    import matplotlib; matplotlib.use("Agg"); import matplotlib.pyplot as plt
    tms=[(to_trimesh(m),np.array(c)) for m,c in parts]
    allv=np.vstack([t.vertices for t,_ in tms]); ctr=(allv.min(0)+allv.max(0))/2
    e,a=np.radians(elev),np.radians(azim)
    fwd=np.array([np.cos(e)*np.cos(a),np.cos(e)*np.sin(a),np.sin(e)])
    right=np.cross([0,0,1],fwd); right/=np.linalg.norm(right); up=np.cross(fwd,right)
    Pall=(allv-ctr)@np.stack([right,up],1)
    span=max(np.ptp(Pall[:,0])/W,np.ptp(Pall[:,1])/H)*1.1
    light=np.array([0.35,-0.5,0.8]);light/=np.linalg.norm(light)
    img=np.ones((H,W,3)); zb=np.full((H,W),-1e9)
    for tm,color in tms:
        V=tm.vertices-ctr; sx=(V@right)/span+W/2; sy=H/2-(V@up)/span; z=V@fwd
        n=tm.face_normals; sh=np.clip(n@light,0,1)*0.55+0.4
        spec=np.clip(n@((light+fwd)/np.linalg.norm(light+fwd)),0,1)**30*0.25
        col=np.clip(np.outer(sh,color)+spec[:,None],0,1)
        for fi in np.nonzero((n@fwd)>-1e-6)[0]:
            i0,i1,i2=tm.faces[fi]; xs=sx[[i0,i1,i2]]; ys=sy[[i0,i1,i2]]; zs=z[[i0,i1,i2]]
            x0,x1=int(max(xs.min(),0)),int(min(xs.max()+1,W)); y0,y1=int(max(ys.min(),0)),int(min(ys.max()+1,H))
            if x0>=x1 or y0>=y1: continue
            gx,gy=np.meshgrid(np.arange(x0,x1)+0.5,np.arange(y0,y1)+0.5)
            d=(ys[1]-ys[2])*(xs[0]-xs[2])+(xs[2]-xs[1])*(ys[0]-ys[2])
            if abs(d)<1e-12: continue
            w0=((ys[1]-ys[2])*(gx-xs[2])+(xs[2]-xs[1])*(gy-ys[2]))/d
            w1=((ys[2]-ys[0])*(gx-xs[2])+(xs[0]-xs[2])*(gy-ys[2]))/d
            w2=1-w0-w1; m=(w0>=-1e-6)&(w1>=-1e-6)&(w2>=-1e-6)
            zz=w0*zs[0]+w1*zs[1]+w2*zs[2]; sub=zb[y0:y1,x0:x1]; upd=m&(zz>sub)
            sub[upd]=zz[upd]; img[y0:y1,x0:x1][upd]=col[fi]
    fig=plt.figure(figsize=(W/100,H/100+0.5),dpi=100)
    ax=fig.add_axes([0,0,1,H/(H+50)]); ax.imshow(img); ax.axis('off')
    fig.suptitle(title,fontsize=16,y=0.99); fig.savefig(path,facecolor='white'); plt.close(fig)

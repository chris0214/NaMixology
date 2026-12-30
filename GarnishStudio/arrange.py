"""Background Blender 4.3.2. The .blend is editable; the Unity importer needs no DCC."""
import sys, math, json, random, struct
from pathlib import Path
import bpy,bmesh
from mathutils import Vector, Matrix
from math import sin,cos,pi,sqrt,exp
here=Path(__file__).resolve().parent
sys.path.insert(0,str(here))
from catalog import rows,mint
build=here/'Build'
V=Vector
tau=2*pi
Y=V((0,1,0))
def radial(angle):
    return V((cos(angle),0,sin(angle)))
def to_b(p):return (p[0]*.001,-p[2]*.001,p[1]*.001)
def un(p):return (p.x,p.z,-p.y)
white=(255,255,255)
brass=(248,185,78)
pine=(49,103,39)
vanilla=(255,233,194)
carmine=(156,14,38)
def mix(a,b,t):
    return tuple(round(i*(1-t)+j*t) for i,j in zip(a,b))
def frame(axis):
    y=V(axis).normalized()
    x=y.cross(Y if abs(y.y)<.95 else V((0,0,1))).normalized()
    return x,y,x.cross(y)
def start():
    global pts,faces,look
    pts=[];faces=[];look=[]
def point(p):
    pts.append(to_b(p));return len(pts)-1
def face(ids,tag,col,uv=None):
    faces.append(ids)
    look.append((tag,col,uv if uv else [(0.,0.)]*len(ids)))
def band(rows,tag,col,cyclic=True):
    for i in range(len(rows)-1):
        n=len(rows[i])
        for k in range(n if cyclic else n-1):
            m=(k+1)%n
            a,b=rows[i],rows[i+1]
            z=n if cyclic else n-1
            u,v=k/z,(k+1)/z
            x,y=i/(len(rows)-1),(i+1)/(len(rows)-1)
            face([a[k],b[k],b[m],a[m]],tag,col,[(u,x),(u,y),(v,y),(v,x)])
def globe(c,size,col,tag=4,m=10,n=7,axis=Y,shape=None):
    x,y,z=frame(axis)
    grid=[]
    for j in range(n+1):
        a=pi*(j/n-.5);t=sin(a)
        b=[]
        for k in range(m):
            r=k*tau/m
            p=V((cos(r)*max(.008,cos(a)),t,sin(r)*max(.008,cos(a))))
            if shape:p=shape(p,r)
            b.append(point(V(c)+x*size[0]*p.x+y*size[1]*p.y+z*size[2]*p.z))
        grid.append(b)
    band(grid,tag,col)
    face(grid[0],tag,col);face(grid[-1][::-1],tag,col)
def tube(path,r,col,tag=4,steps=8,cap=True,inner=0):
    path=list(map(V,path))
    grid=[];prev=None;holes=[]
    for j,c in enumerate(path):
        axis=(path[min(j+1,len(path)-1)]-path[max(j-1,0)]).normalized()
        if prev is None or abs(prev.dot(axis))>.998:prev=frame(axis)[0]
        x=(prev-axis*axis.dot(prev)).normalized()
        z=x.cross(axis)
        prev=x
        w=r if type(r)!=list else r[j]
        ring=[x*cos(k*tau/steps)+z*sin(k*tau/steps) for k in range(steps)]
        grid.append([point(c+a*w) for a in ring])
        if inner:holes.append([point(c+a*w*inner) for a in ring])
    band(grid,tag,col)
    if inner:
        band(holes[::-1],3,mix(col,(14,6,3),.67))
        for j in [0,-1]:band([grid[j],holes[j]],tag,col)
    elif cap:
        face(grid[0],tag,col);face(grid[-1][::-1],tag,col)
def leaf(base,direction,length,width,col,curve=.3,tag=5,lobes=0,res=8,notch=0):
    base=V(base);d=V(direction).normalized()
    side=d.cross(Y if abs(d.y)<.995 else V((0,0,1))).normalized()
    up=side.cross(d)
    grid=[]
    for i in range(res+1):
        t=i/res
        s=max(.018,sin(pi*t))
        ext=width*s**(.72 if tag==5 else .46)*(.85+t*.23)*(1+lobes*cos(5*pi*t))
        row=[]
        for j in range(5):
            v=(j-2)*.5
            h=(curve*(t-.2*t*t)-.12*t*t)*length+width*(.21*v*v-.11*abs(v)+.09*sin(6*t+2*v))*s
            reach=length*t-notch*max(0,1-abs(v)*2)*t**5
            row.append(point(base+d*reach+side*(ext*v)+up*h))
        grid.append(row)
    band(grid,tag,col,False)
def disc(kind,r,h,skin,pulp,star=0):
    count=50
    loops=[]
    for z,s in [(-h,.93),(-h+.6,1),(h-.6,1),(h,.93)]:
        row=[]
        for k in range(count):
            a=tau*k/count
            w=(.79+.21*cos(5*a+pi*.5)) if star else 1
            row.append(point((w*r*s*cos(a),r*.23+w*r*s*sin(a),z)))
        loops.append(row)
    band(loops,3,skin)
    for j in [0,-1]:
        ids=loops[j];uv=[(.5+cos(k*tau/count)*.5,.5+sin(k*tau/count)*.5) for k in range(count)]
        face(ids,kind,pulp,uv)
def fruit(idx):
    if idx==20:
        for j in range(3):
            c=radial(j*tau/3)*6.25+Y*(j-1)
            globe(c,(5.6,5.2,5.6),[(54,61,116),(62,66,121),(48,44,97)][j],4,10,6)
            for k in range(5):
                p=radial(k*tau/5)
                face([point(c+Y*4.85+p),point(c+Y*5.7+p*2.2),point(c+Y*5+radial((k+1)*tau/5))],3,(23,16,42))
    if idx==22:
        for j,n in enumerate([5,8,8,7,4]):
            for k in range(n):
                c=radial(tau*k/n+j*1.15)*[4.3,6.2,6.6,5.7,3.7][j]+Y*(j-2)*3.55
                globe(c,(2.84,2.78,2.81),(random.randint(33,61),12,45),4,6,4)
        globe((0,0,0),(5,8.9,5),(28,15,35),4,6,4)
    if idx==23:
        globe((0,0,0),(9,8.6,8.7),(180,8,29),4,18,11,shape=lambda p,a:V((p.x,p.y-max(0,p.y)**16*.17,p.z)))
        tube([(0,5,0),(1,10,0),(2,15,2),(5,20,2),(10,24,1)],[.73,.72,.6,.55,.69],(81,76,27),3)
    if idx==24:
        for j,n in enumerate([1,4,5,3]):
            for k in range(n):
                c=radial(k*tau/n+j)*[0,6.8,8,5.4][j]+Y*(j-1)*7.6
                globe(c,(4.85,5.6,4.94),mix((51,19,70),(135,44,98),random.random()),4,8,5)
        tube([(0,13,0),(2,18,0),(6,20,0)],.9,(107,93,30),3)
        leaf((2,18,0),(-1,.2,.3),16,6,pine,lobes=.24)
    if idx==25:
        globe((0,0,0),(11,11.6,10.9),(254,235,216),13,18,10,shape=lambda p,a:p*(1+.024*cos(11*a+p.y*2)))
        globe((0,10.2,0),(2.8,.7,2.8),(142,73,37),4)
    if idx==27:disc(9,21.5,2.7,(141,102,43),(157,192,45))
    if idx==28:
        arc=[-pi*.83+pi*.66*i/22 for i in range(23)]
        for z in [-4,4]:
            for lo,hi,color in [(0,31,(249,65,75)),(31,34,vanilla),(34,36,(45,135,43))]:
                a=[(lo*cos(t),lo*sin(t)) for t in arc] if lo else [(0,0)]
                a+=[(hi*cos(t),hi*sin(t)) for t in arc[::-1]]
                face([point((x,y+26,z)) for x,y in a],4,color,[(x/72+.5,(y+36)/36) for x,y in a])
            for k in range(8):
                a=-pi*.76+k*pi*.52/7
                globe((cos(a)*(18+k%2*4),26+sin(a)*(18+k%2*4),z),(.81,1.55,.33),(51,30,17),4,6,4)
        band([[point((36*cos(t),26+36*sin(t),z)) for t in arc] for z in [-4,4]],3,(24,132,72),False)
        for t in [arc[0],arc[-1]]:
            face([point((x*cos(t),26+x*sin(t),z)) for x,z in [(0,-4),(36,-4),(36,4),(0,4)]],4,(240,77,69))
    if idx==29:disc(10,24,3,(184,197,39),(255,223,66),1)
def botanic(idx):
    # Stalk datum is just below the serving lip.
    if 30<=idx<36:
        j=idx-30
        height=[35,66,39,62,74,83][j]
        def stalk(t):return V((5*t*t, height*t,2*sin(t*2.55)))
        tube([stalk(t/6) for t in [-4,0,1,2,3,4,5,6]],.86 if j<5 else 2.4,(89,139,39),5)
        for k in range([10,39,7,25,25,5][j]):
            t=[.08+k*.091,.085+k*.023,.11+k*.127,.07+k*.039,.414+k*.024,.03+k*.054][j]
            base=stalk(t)
            vec=radial(2.407*k+j*.58)
            scale=(1.14-.5*t)*random.uniform(.91,1.12)
            if j==4:
                globe(base+vec*2.6,(2.6,4,2.45),mix((73,28,123),(195,125,231),random.random()),6,7,4,vec*.39+Y)
                continue
            leaf(base,vec+Y*(t*.66+(.78 if j in [1,5] else .04)),
                [26,23,31,11,4,65][j]*scale,[10.6,1.87,12.7,4.44,3,3.37][j]*scale,
                mix([(27,119,48),(48,102,70),(39,113,28),(51,107,48),pine,(123,166,42)][j],
                    (152,206,48),random.random()*.47),.22,5,.078 if j==0 else 0,10 if j in [0,2,5] else 4)
    if idx==36:
        for k in range(3):
            leaf(radial(k*2.1)*3-Y*.45,radial(k*2.1),12,6.9,[(225,15,49),(180,9,32),(248,28,61)][k],.39,6,notch=1.6)
    if 37<=idx<=41:
        j=idx-37
        for k in range([5,5,6,14,9][j]):
            n=[5,5,6,14,9][j]
            a=k*tau/n+pi*.5
            norm=radial(a)
            c=[(255,189,209),[(92,39,153),(149,75,214),(87,40,173),(243,154,17),(254,198,41)][k%5],
               (248,219,249) if k%2 else (224,131,205),vanilla,(174,12,35)][j]
            base=norm*.53+Y*((k%3)*.24)
            leaf(base,norm+Y*([.05,.01,.06,-.04,1.5][j]+.08*cos(7*a)),
                [12,14,20 if k%2 else 15,14,20][j],[5.5,7.5,6.5 if k%2 else 8,2.2,4.5][j],c,
                [.3,.38,.42,.36,.55][j],6,.036,7,2.5 if j==0 else .35)
        if idx==39:
            for a in [.65,1.57,2.49]:leaf(Y*2,radial(a)+Y*.67,10,4,(190,22,103),.24,6)
        globe((0,2.3,0),(3.6,2.5,3.6),(240,149,23) if idx<41 else (85,11,20),6)
        for k in range(9):
            v=radial(k*tau/9)
            globe(Y*(5 if idx!=37 else 6.4)+v*2.5,(.66,1.2,.66),(255,206,71),6,5,3)
            if idx==37:tube([Y*2,Y*6+v*2.5],.15,vanilla,6,4)
def aromatics(idx):
    if idx==43:
        globe((0,0,0),(7.5,10.1,7),(54,31,42),4,14,10,shape=lambda p,a:p*(.987+.013*sin(10*a+3*p.y)))
        globe((0,9.3,0),(2.6,1.2,2.6),(23,12,10),3)
    if idx==44:
        globe((0,0,0),(9,9.65,9),(252,242,207),13,18,10,shape=lambda p,a:p*(1+.012*sin(a*13)+.09*max(0,p.y)**10))
        tube([(0,8,0),(0,10,0),(1,12,0)],[2,1.35,.2],vanilla,13)
    if idx==45:
        for off in [-2.7,2.7]:
            grid=[]
            for t in [-31,-23,0,22,43,60]:
                pts2=[]
                for i in range(29):
                    u=i/28;rad=1.12+2.49*u
                    v=radial(4*pi*u*(1 if off<0 else -1))
                    pts2.append(point(V((off+.48*sin(t*.1),t+.68*cos(37*u),0))+rad*v))
                grid.append(pts2)
            band(grid,11,(162,75,32),False)
    if idx==46:
        for k in range(8):
            v=radial(k*pi*.25)
            globe(v*7,(2.8,6.75,2.71),(142,61,24),11,8,5,v,lambda p,a:p*(1.1-.22*p.y))
            globe(v*8+Y*2.3,(1.42,3.29,1.18),(69,29,14),4,7,4,v)
        globe(Y,(2.5,3,2.5),(112,48,19),11)
    if idx==47:
        for j in range(3):
            v=radial(j*tau/3+.33)
            for sign in [-1,1]:
                globe(v*6+v.cross(Y)*(1.55*sign),(1.6,4.9,2.22),(91+9*j,40,18),4,8,5,v)
def barware(idx):
    if idx==48:
        tube([(0,-43,0),(0,64,0)],.88,(214,159,89),11)
        for j in range(16):
            a=j*tau/16
            grid=[]
            for t in [.03,.43,.93,1]:
                grid.append([point(radial(a+k*pi/16)*(34*t)+Y*(64-16*t-1.7*t*(k%2)-2.4*t**14*(k%2))) for k in range(3)])
            band(grid,12,[(236,42,70),(247,99,90),(237,44,58),(251,122,88)][j%4],False)
            tube([Y*63,Y*48+radial(a)*34],.38,vanilla,3,4)
        globe(Y*64,(3.4,2.1,3.4),brass,7)
    if 49<=idx<=51:
        tag=11 if idx==49 else 7
        c=(205,156,77) if idx==49 else brass
        tube([(-77,0,0),(-68,0,0),(66,0,0),(70,0,0)],[.12,.96,.96,1.5],c,tag,10)
        if idx==49:
            tube([(70+9*sin(k*pi/10),5*sin(k*pi/5),2*cos(k*pi/10)) for k in range(23)],.82,c,11,5)
        if idx==50:
            tube([(75+6*cos(k*pi/12),6*sin(k*pi/12),0) for k in range(25)],1,brass,7,7)
        if idx==51:
            globe((74,0,0),(5.3,5.3,5.3),vanilla,14,14,8)
            tube([(66,0,0),(70,0,0)],[1.8,3.7],brass,7)
    if 52<=idx<=54:
        pts=[(0,-89,0),(0,44,0)]
        rad=[3.25,3.25]
        if idx==53:
            for j in range(15):
                a=j*.072
                pts.append((14*(1-cos(a)),45+14*sin(a),0));rad.append(3.25+.38*(j%2))
            pts.append((36,74,0))
        else:pts.append((0,89,0))
        rad.append(3.25)
        tube(pts,rad,[(226,44,64),(39,162,148),(176,230,247)][idx-52],8 if idx!=54 else 14,16,inner=.76)
    if idx==55:
        tube([(0,-73,0),(0,69,0)],1.1,brass,7)
        globe((0,-70,0),(4.8,8.3,1.9),brass,7)
        for j in range(2):
            a=j*pi/4
            tube([(10*cos(k*pi/2+a),75+10*sin(k*pi/2+a),0) for k in range(5)],.89,brass,7,6)
        globe((0,75,0),(4.3,4.3,4.3),(22,174,161),14)
def crystals(idx,half):
    cols=[(255,255,248),(255,219,151),(211,69,16),(111,46,21)]
    color=cols[idx-56]
    base=[39.7,41.65,41.65,39.7]
    heights=[-1.4,-1.6,1.0,.65]
    a=pi if half else tau
    n=48 if half else 96
    # Continuous granulation + individual broken crystal facets, baked not instanced.
    for k in range(3):
        band([[point(radial(a*i/n)*base[l]+Y*(heights[l]+.34*sin(5.3*i))) for i in range(n+1)] for l in [k,k+1]],15,color,False)
    for i in range(71 if half else 142):
        size=random.uniform(.4,1.21)*(.62 if idx==59 else 1)
        x=random.random()*a;axis=radial(x)
        p=axis*random.uniform(40,41.8)+Y*random.uniform(-1.35,1.1)
        c=mix(color,vanilla,random.random()*.26)
        if idx==58 and i%3==0:c=(132,22,9)
        tips=[point(p+radial(x+j*pi*.5)*size+Y*random.uniform(-.28,.28)) for j in range(4)]
        for s in [-1,1]:
            end=point(p+Y*size*s)
            for j in range(4):face([end,tips[j],tips[(j+s)%4]],15,c)
def pack(data,idx,name,mesh):
    mesh.calc_loop_triangles()
    uv=mesh.uv_layers.active.data
    paint=mesh.color_attributes["Garnish"].data
    table={};verts=[];tris=[]
    for tri in mesh.loop_triangles:
        v=[mesh.vertices[j].co for j in tri.vertices]
        if (v[1]-v[0]).cross(v[2]-v[0]).length_squared<1e-24:continue
        for loop in tri.loops:
            co=mesh.vertices[mesh.loops[loop].vertex_index].co
            norm=mesh.corner_normals[loop].vector
            if norm.length_squared<.1:norm=tri.normal
            color=[round(x*255) for x in paint[loop].color]
            b=struct.pack('<8f4B',*un(co),*un(norm),*uv[loop].uv,*color)
            if b not in table:
                table[b]=len(verts);verts.append(b)
            tris.append(table[b])
    assert 0<len(verts)<65535 and tris
    data+=struct.pack('<2i',len(verts),len(tris))+b''.join(verts)+struct.pack('<%dH'%len(tris),*tris)
    print(name,len(verts),len(tris)//3)
    return len(tris)//3
def build_mint(idx):
    bpy.ops.import_scene.gltf(filepath=str(here/'CC0'/(mint[idx]+'.glb')))
    items=[o for o in bpy.context.selected_objects if o.type=='MESH']
    assert len(items)==1
    obj=items[0]
    obj.data.transform(obj.matrix_world);obj.parent=None;obj.matrix_world=Matrix.Identity(4)
    m=obj.modifiers.new('PCVR silhouette','DECIMATE')
    m.ratio={18:.086,19:.075,21:.083,26:.079,42:.048}[idx];m.use_collapse_triangulate=True
    bpy.context.view_layer.objects.active=obj
    bpy.ops.object.modifier_apply(modifier=m.name)
    geom=obj.data
    verts=geom.vertices
    bounds=[[f(v.co[k] for v in verts) for f in [min,max]] for k in range(3)]
    xyz=[b-a for a,b in bounds]
    mid=V([(b+a)*.5 for a,b in bounds])
    scale={18:.039,19:.038,21:.022,26:.055,42:.022}[idx]/max(xyz)
    print('Mint',idx,xyz)
    for v in verts:v.co=(v.co-mid)*scale
    for f in geom.polygons:f.use_smooth=True
    geom.update()
    return obj
def make(idx,half=False):
    start()
    if idx<18:
        obj=json.loads((build/('%02d.json'%idx)).read_text('utf8'))
        for p in obj['p']:point(p)
        for f,tag,c,uv in obj['f']:face(f,tag,c,uv)
    elif idx<30:fruit(idx)
    elif idx<42:botanic(idx)
    elif idx<48:aromatics(idx)
    elif idx<56:barware(idx)
    else:crystals(idx,half)
    mesh=bpy.data.meshes.new(rows[idx][1])
    mesh.from_pydata(pts,[],faces);mesh.update()
    if mesh.validate():raise ValueError(('mesh correction',idx))
    uv=mesh.uv_layers.new(name='Garden').data
    for poly,(tag,c,tex) in zip(mesh.polygons,look):
        poly.use_smooth=tag in [4,5,6,7,8,11,13,14]
        for loop,xy in zip(poly.loop_indices,tex):uv[loop].uv=xy
    obj=bpy.data.objects.new(rows[idx][1],mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj
def colorize(ob,idx):
    mesh=ob.data
    attr=mesh.color_attributes.new(name='Garnish',domain='CORNER',type='FLOAT_COLOR')
    for f in mesh.polygons:
        tag,col=(16,white) if idx in mint else look[f.index][:2]
        for i in f.loop_indices:attr.data[i].color=tuple(k/255 for k in col)+(tag/255.,)
    if idx not in mint:
        material=bpy.data.materials.new(rows[idx][1])
        material.use_nodes=True
        nodes=material.node_tree.nodes;bsdf=nodes.get("Principled BSDF")
        rgb=nodes.new('ShaderNodeVertexColor');rgb.layer_name='Garnish'
        rgb.location=(-460,220)
        material.node_tree.links.new(rgb.outputs['Color'],bsdf.inputs['Base Color'])
        if idx<12:
            tex=nodes.new('ShaderNodeTexImage')
            tex.location=(-510,-70);k=448 if idx%6<2 else 452
            tex.image=bpy.data.images.load(str(here.parent/'Assets/NocturneVR/Botanicals'/f'Cut{k}Color.jpg'),check_existing=True)
            material.node_tree.links.new(tex.outputs['Color'],bsdf.inputs['Base Color'])
        mesh.materials.append(material)
if '--verify' in sys.argv and '--read' not in sys.argv:
    raise RuntimeError('Use --read --verify to check the saved Blender file')
if '--read' in sys.argv:
    bpy.ops.wm.open_mainfile(filepath=str(here/'Garnishes.blend'))
elif (here/'Garnishes.blend').exists() and '--rebuild' not in sys.argv:
    raise RuntimeError('Use --read to export the saved scene or --rebuild to regenerate it')
else:bpy.ops.wm.read_factory_settings(use_empty=True)
data=bytearray(b'NGB1')
summ=[]
for slot in range(64):
    idx=slot if slot<60 else slot-4
    name=('%02d '%slot)+rows[idx][1]+(' half' if slot>=60 else '')
    random.seed(1713+slot)
    if '--read' in sys.argv:ob=bpy.data.objects[name]
    else:
        ob=build_mint(idx) if idx in mint else make(idx,slot>=60)
        colorize(ob,idx)
        ob.name=name;ob.data.name=name
        ob.location=((slot%8-3.5)*.195,(3.5-slot//8)*.128,0)
    count=pack(data,idx,name,ob.data)
    cn,en,mode,width=rows[idx]
    summ.append(f'{slot}\t{cn}\t{en}\t{mode}\t{width}\t{count}')
if '--read' not in sys.argv:
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.file.pack_all()
    bpy.ops.wm.save_as_mainfile(filepath=str(here/'Garnishes.blend'),compress=True)
if '--verify' in sys.argv:
    if (build/'Stock.bin').read_bytes()!=data:raise RuntimeError('Mesh buffer differs from the saved scene')
    if (build/'Index.tsv').read_text('utf-8')!='\n'.join(summ):raise RuntimeError('Catalog differs from source')
else:
    (build/'Stock.bin').write_bytes(data)
    (build/'Index.tsv').write_text('\n'.join(summ),'utf-8')
print("STOCK OK",len(data))

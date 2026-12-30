"""Python SOP. Millimetre controls; geometry in metres, Y up."""
import hou
from math import pi, sin, cos, sqrt
node=hou.pwd()
g=node.geometry()
g.clear()
def param(name):
    return node.parent().evalParm(name)
kind=int(param('variant'))
r=param('diameter')*.5
h=param('thickness')*.5
n=int(param('segments'))
ru=param('rind')
notch=min(param('groove')*.5,r*.17)
flavour=kind%6 if kind<12 else [0,2,1,2,2,0][kind-12]
tint=[(255,218,56),(115,193,59),(255,131,18),(248,89,26),(249,167,67),(246,199,32)][flavour]
white=(255,241,184)
tag=g.addAttrib(hou.attribType.Prim,'surface',0)
cd=g.addAttrib(hou.attribType.Prim,'pigment',(0,0,0))
uv=g.addAttrib(hou.attribType.Vertex,'uv',(0.,0.,0.))
def point(p):
    pt=g.createPoint()
    pt.setPosition(tuple(i*.001 for i in p))
    return pt
def face(pts,coords,k,c):
    prim=g.createPolygon()
    prim.setAttribValue(tag,k);prim.setAttribValue(cd,c)
    for p,tex in zip(pts,coords):
        v=prim.addVertex(p)
        v.setAttribValue(uv,(float(tex[0]),float(tex[1]),0.))
if kind<12:
    # A real fork for the rim, not two opaque discs penetrating the glass.
    half=kind>=6
    stop=param('depth')
    span=pi if half else 2*pi-2*notch/r
    start=0 if half else -pi*.5+notch/r
    step=n//2 if half else n
    line=[(notch,stop if half else -r+stop)]
    if half:line.append((notch,0))
    for j in range(step+1):
        a=start+span*j/step
        rad=r*(1+.006*sin(5*a+flavour)+.003*cos(13*a))
        line.append((cos(a)*rad,sin(a)*rad))
    if half:line.append((-notch,0))
    line.append((-notch,stop if half else -r+stop))
    base=-stop if half else r-stop
    coords=[(.5+.493*x/r,.5+.493*y/r) for x,y in line]
    rows=[]
    for f,z in [(.979,-h),(1,-.72*h),(1,.72*h),(.979,h)]:
        rows.append([point((x*f,y*f+base,z)) for x,y in line])
    for j in (0,3):
        pts=rows[j]
        face(pts if j else pts[::-1],coords if j else coords[::-1],1,(255,255,255))
    u=0
    for j,(x,y) in enumerate(line):
        e=(j+1)%len(line)
        dx=line[e][0]-x;dy=line[e][1]-y
        v=u+sqrt(dx*dx+dy*dy)/(1.28*r)
        skin=(2 if half else 1)<=j<(step+(2 if half else 1))
        for k in range(3):
            face((rows[k][j],rows[k][e],rows[k+1][e],rows[k+1][j]),
                [(u,k/3),(v,k/3),(v,(k+1)/3),(u,(k+1)/3)],2 if skin else 3,tint if skin else white)
        u=v
else:
    # Double-sided ribbon, with separate zest, pith and thin cut flanks.
    style=kind-12
    count=n
    wind=param('turns')
    ribbon=param('width')
    span=param('span')
    def curve(t):
        a=2*pi*wind*t
        rad=r*(.85+.14*cos(2*pi*t+style))
        if style==5:return hou.Vector3((span*(t-.5)+15*sin(2*pi*t),14*sin(4*pi*t),9*sin(2*pi*t)))
        if style==4:return hou.Vector3(((t-.5)*span,5*cos(5*t),rad*.85*sin(a)))
        if style==3:return hou.Vector3((rad*cos(a),span*(.75-t),rad*sin(a)))
        return hou.Vector3((span*(t-.5),rad*cos(a),rad*sin(a)))
    last=None
    for i in range(count+1):
        t=i/count
        center=curve(t)
        axis=(curve(t+.001)-curve(t-.001)).normalized()
        across=axis.cross(hou.Vector3((0,1,0) if style==3 else (0,0,1))).normalized()
        if style<3:
            across=axis.cross(hou.Vector3((1,0,0))).normalized()
        phase=(.52 if style<3 else .14)*sin(2*pi*t)+(t*pi if style==5 else .1)
        normal=axis.cross(across)
        across=across*cos(phase)+normal*sin(phase)
        normal=axis.cross(across)
        width=.5*ribbon*(.4+.6*min(1,t*9,(1-t)*9))
        row=[point(center+across*(a*width)+normal*(b*ru*.5)) for a,b in [(-1,-1),(1,-1),(1,1),(-1,1)]]
        if i in (0,count):face(row if i else row[::-1],[(0,0),(1,0),(1,1),(0,1)],3,white)
        if last:
            for k in range(4):
                m=(k+1)%4
                face([last[k],last[m],row[m],row[k]],[(i/12,0),(i/12,.45),((i+1)/12,.45),((i+1)/12,0)],2 if k==2 else 3,tint if k==2 else white)
        last=row

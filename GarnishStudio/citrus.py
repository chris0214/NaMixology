"""Run from an isolated hython process. Re-exports edits from Citrus.hip on request."""
from pathlib import Path
import json,sys,hou
work=Path(__file__).resolve().parent
build=work/'Build'
build.mkdir(exist_ok=True)
hip=work/'Citrus.hip'
code=(work/'citrus_sop.py').read_text('utf-8')
families=['Lemon','Lime','Valencia','Blood_orange','Ruby','Pomelo']
names=[('Wheel_' if j<6 else 'Crescent_')+families[j%6] for j in range(12)]+['Lemon_curl','Orange_curl','Lime_curl','Spiral','Express','Bow']
if '--verify' in sys.argv and '--read' not in sys.argv:raise RuntimeError('Use --read --verify to check the saved HIP')
if '--read' in sys.argv:hou.hipFile.load(str(hip),suppress_save_prompt=True,ignore_load_warnings=True)
elif hip.exists() and '--rebuild' not in sys.argv:raise RuntimeError("Use --read to export edited Citrus.hip, --rebuild explicitly regenerates")
for i,name in enumerate(names):
    if '--read' not in sys.argv:
        geo=hou.node('/obj').createNode('geo',name)
        geo.setPosition(hou.Vector2(((i%6)*3,-(i//6)*1.7)))
        geo.parm('tx').set((i%6-2.5)*.092)
        geo.parm('ty').set((1-i//6)*.11)
        geo.setColor(hou.Color((.34,.65,.22) if i%6==1 else (.93,.52,.14)))
        dia=[54,46,61,62,67,68][i%6] if i<12 else [18,22,15,24,16,12][i-12]
        params=geo.parmTemplateGroup()
        group=hou.FolderParmTemplate('cut','Atelier · citrus')
        for key,label,val,lo,hi in [
          ('variant','Profile',i,0,17),('diameter','Diameter mm',float(dia),12,83),('thickness','Slice mm',5.2,1,12),
          ('segments','Resolution',48 if i<12 else 72,20,144),('groove','Rim notch mm',4.6,2,8),
          ('depth','Notch depth mm',10. if i>=6 else dia*.30,3,23),('rind','Peel mm',1.4,.5,3.),
          ('turns','Wind',float([1.4,1.05,1.9,2.2,.68,.7][i%6]),.3,3.),
          ('width','Ribbon width mm',float([8,10,6,6,17,7][i%6]),3.,21.),
          ('span','Ribbon length mm',float([50,52,47,64,58,70][i%6]),25.,90.)]:
            T=hou.IntParmTemplate if type(val)==int else hou.FloatParmTemplate
            group.addParmTemplate(T(key,label,1,default_value=(val,),min=lo,max=hi,min_is_strict=True,max_is_strict=True))
        params.append(group);geo.setParmTemplateGroup(params)
        sop=geo.createNode('python','Cut_and_UV');sop.parm('python').set(code)
        sop.setDisplayFlag(True);sop.setRenderFlag(True)
    else:sop=hou.node('/obj/'+name+'/Cut_and_UV')
    raw=sop.geometry()
    if sop.errors() or not raw or not raw.prims(): raise RuntimeError((name,sop.errors()))
    obj={'p':[tuple(x*1000 for x in p.position()) for p in raw.points()],'f':[]}
    for face in raw.prims():
        obj['f'].append([[v.point().number() for v in face.vertices()],face.attribValue('surface'),face.attribValue('pigment'),[v.attribValue('uv')[:2] for v in face.vertices()]])
    target=build/('%02d.json'%i)
    if '--verify' in sys.argv:
        if json.loads(target.read_text('utf8'))!=json.loads(json.dumps(obj)):raise RuntimeError(f'Geometry mismatch: {name}')
    else:target.write_text(json.dumps(obj,separators=(',',':')),'utf8')
    print(name,len(obj['p']),len(obj['f']))
if '--read' not in sys.argv:hou.hipFile.save(str(hip),save_to_recent_files=False)

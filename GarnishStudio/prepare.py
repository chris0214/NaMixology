"""Unpack original CC0 maps byte-for-byte. Typeset the seven drawer labels for the shader."""
import argparse,hashlib,json,struct,zipfile
from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
from catalog import rows,mint
here=Path(__file__).resolve().parent
dest=here.parent/'Assets/NocturneVR/Botanicals'
dest.mkdir(exist_ok=True)

def prepare_maps():
    lic=[]
    for n in [448,450,451,452]:
        p=here/'CC0'/f'TC{n}.zip'
        with zipfile.ZipFile(p) as z:
            assert z.testzip() is None
            for ext,key in [('color_1k.jpg','Color.jpg'),('normal_opengl_1k.png','Normal.png')]:
                name=next(i for i in z.namelist() if i.endswith(ext))
                (dest/f'Cut{n}{key}').write_bytes(z.read(name))
        lic.append([p.name,'https://www.texturecan.com/details/%s/'%n,hashlib.sha256(p.read_bytes()).hexdigest()])
    for id,name in mint.items():
        p=here/'CC0'/(name+'.glb')
        data=p.read_bytes()
        assert data[:4]==b'glTF' and len(data)==struct.unpack_from('<I',data,8)[0]
        size=struct.unpack_from('<I',data,12)[0];g=json.loads(data[20:20+size])
        mat=g['materials'][0]
        print(name,len(g['meshes']),g['accessors'][g['meshes'][0]['primitives'][0]['indices']]['count']//3)
        for key,ref in [('Color',mat['pbrMetallicRoughness']['baseColorTexture']),('Normal',mat.get('normalTexture'))]:
            if not ref:continue
            img=g['images'][g['textures'][ref['index']]['source']]
            assert img['mimeType']=='image/jpeg'
            view=g['bufferViews'][img['bufferView']]
            start=28+size+view.get('byteOffset',0)
            (dest/f'Fruit{id}{key}.jpg').write_bytes(data[start:start+view['byteLength']])
        lic.append([p.name,'https://mint.gg/free-3d-models/'+name,hashlib.sha256(data).hexdigest()])
    (here/'CC0'/'manifest.json').write_text(json.dumps(lic,indent=2),'utf-8')

def prepare_lettering():
    # 8 columns, 7 ingredient pages and a final row for salts and controls.
    # Supersample the serifs and the spaces between glyphs before baking the mask.
    scale=4
    atlas=Image.new('L',(2048*scale,1024*scale),0)
    draw=ImageDraw.Draw(atlas)
    def line(x,y,words,face,size,tracking):
        # Leave room for the recessed rim and the two pins.
        tracking*=scale
        while size>=12:
            font=ImageFont.truetype('C:/Windows/Fonts/'+face,size*scale)
            advances=[font.getlength(char) for char in words]
            width=sum(advances)+tracking*(len(words)-1)
            if width<=208*scale:break
            size-=1
        else:
            raise ValueError(f'Label does not fit: {words}')
        left,top,right,bottom=font.getbbox(words)
        if bottom-top>40*scale:
            raise ValueError(f'Label too high: {words}')
        pen=x*scale-width*.5
        for char,advance in zip(words,advances):
            draw.text((round(pen),round(y*scale-(top+bottom)*.5)),char,font=font,fill=255,stroke_width=1)
            pen+=advance+tracking

    controls=[('上一组','Previous'),('下一组','Next'),('夜曲','Nocturne'),('酒饰','Garnish')]
    plates=[(row[0],row[1]) for row in rows]+controls
    if len(plates)!=64:
        raise ValueError('The drawer atlas needs 60 labels and 4 controls')
    for index,(cn,en) in enumerate(plates):
        x=(index%8)*256+128
        y=index//8*128
        line(x,y+45,cn,'STZHONGS.TTF',36,3)
        line(x,y+89,en.upper(),'pala.ttf',24,1.5)
    atlas.resize((2048,1024),Image.Resampling.LANCZOS).save(dest/'Lettering.png')

if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('--lettering-only',action='store_true',help='Rebuild the bilingual drawer labels without reading CC0 downloads')
    if not parser.parse_args().lettering_only:
        prepare_maps()
    prepare_lettering()
    print('Drawer lettering prepared')

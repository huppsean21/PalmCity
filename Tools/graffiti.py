from PIL import Image, ImageDraw, ImageFont, ImageFilter
import random, glob
random.seed(1986)
G='/usr/share/fonts/truetype/sand-box/google/'
def font(d, size):
    f=sorted(glob.glob(G+d+'/*.ttf'))[0]; return ImageFont.truetype(f,size)
tags=[("ZUMA",'Sedgwick Ave',(235,60,140),(255,210,40)),("REKS 86",'Knewave',(40,190,230),(250,250,250)),
      ("VYBE",'Rubik Spray Paint',(120,230,70),(30,30,30)),("KASPER",'Permanent Marker',(250,140,30),(250,240,120))]
W,H=1024,256
atlas=Image.new('RGBA',(W,H*4),(0,0,0,0))
for k,(t,fn,fill,hi) in enumerate(tags):
    cell=Image.new('RGBA',(W,H),(0,0,0,0))
    f=font(fn,170)
    d=ImageDraw.Draw(cell)
    bb=d.textbbox((0,0),t,font=f); tw,th=bb[2]-bb[0],bb[3]-bb[1]
    if tw>W-80:
        f=font(fn,int(170*(W-80)/tw)); bb=d.textbbox((0,0),t,font=f); tw,th=bb[2]-bb[0],bb[3]-bb[1]
    x=(W-tw)//2-bb[0]; y=(H-th)//2-bb[1]
    # spray halo
    halo=Image.new('RGBA',(W,H),(0,0,0,0)); hd=ImageDraw.Draw(halo)
    hd.text((x,y),t,font=f,fill=fill+(150,),stroke_width=16,stroke_fill=fill+(150,))
    halo=halo.filter(ImageFilter.GaussianBlur(9))
    cell=Image.alpha_composite(cell,halo); d=ImageDraw.Draw(cell)
    d.text((x,y),t,font=f,fill=fill+(255,),stroke_width=9,stroke_fill=(15,15,20,255))
    # highlight
    d.text((x-3,y-4),t,font=f,fill=None,stroke_width=0) if False else None
    # drips
    for i in range(14):
        dx=random.randint(x+10,x+tw-10); dy=y+th+bb[1]-random.randint(10,40)
        L=random.randint(15,60); w=random.randint(3,6)
        d.rectangle([dx,dy,dx+w,dy+L],fill=fill+(255,)); d.ellipse([dx-1,dy+L-3,dx+w+1,dy+L+4],fill=fill+(255,))
    # highlight dots
    for i in range(6):
        hx=random.randint(x,x+tw); hy=random.randint(y+bb[1],y+bb[1]+th//2)
        d.ellipse([hx,hy,hx+10,hy+10],fill=(255,255,255,230))
    cell=cell.rotate(random.uniform(-4,4),resample=Image.BICUBIC)
    atlas.paste(cell,(0,k*H),cell)
atlas.save('Graffiti.png')
# preview on a wall colour
bg=Image.new('RGBA',atlas.size,(150,140,125,255)); Image.alpha_composite(bg,atlas).convert('RGB').resize((512,512)).save('preview.jpg')

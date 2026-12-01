from PIL import Image, ImageOps, ImageStat, ImageDraw, ImageFilter, ImageEnhance
import random, math
random.seed(1986)
W='wood/'
def neutral(src, dst, target=0.72, sat=0.25):
    im=Image.open(src).convert('RGB').resize((1024,1024))
    im=ImageEnhance.Color(im).enhance(sat)
    m=sum(ImageStat.Stat(im).mean)/3/255
    im=ImageEnhance.Brightness(im).enhance(target/m)
    im.save(dst,quality=90)
neutral(W+'Planks021_1K-JPG_Color.jpg','out/Wood.jpg',0.75,0.35)
Image.open(W+'Planks021_1K-JPG_NormalGL.jpg').resize((1024,1024)).save('out/Wood_n.jpg',quality=92)
neutral(W+'RoofingTiles006_1K-JPG_Color.jpg','out/RoofTile.jpg',0.7,0.2)
Image.open(W+'RoofingTiles006_1K-JPG_NormalGL.jpg').resize((1024,1024)).save('out/RoofTile_n.jpg',quality=92)
# grime atlas: 2x2 cells of 512 -- cracks, oil stain, litter, puddle
S=512; A=Image.new('RGBA',(S*2,S*2),(0,0,0,0))
def cell(i):
    return Image.new('RGBA',(S,S),(0,0,0,0))
# cracks
c=cell(0); d=ImageDraw.Draw(c)
def crack(x,y,a,L,w):
    if L<8 or w<1: return
    for s in range(int(L/6)):
        nx=x+6*math.cos(a); ny=y+6*math.sin(a); d.line([x,y,nx,ny],fill=(20,18,16,255),width=int(w)); x,y=nx,ny; a+=random.uniform(-0.35,0.35)
        if random.random()<0.06: crack(x,y,a+random.choice([-1,1])*random.uniform(0.5,1.1),L*0.5,w*0.7)
crack(30,260,0,520,11); crack(250,30,1.5,400,8)
A.paste(c,(0,0))
# oil stain
c=cell(1); d=ImageDraw.Draw(c)
for k in range(60):
    r=random.uniform(30,120); x=256+random.gauss(0,50); y=256+random.gauss(0,40)
    d.ellipse([x-r,y-r*0.7,x+r,y+r*0.7],fill=(26,25,24,255))
c=c.filter(ImageFilter.GaussianBlur(6))
px=c.load()
for y in range(S):
    for x in range(S):
        r,g,b,a=px[x,y]
        if a>0: px[x,y]=(r,g,b,255 if a>130+random.randint(-60,60) else 0)
A.paste(c,(S,0))
# litter
c=cell(2); d=ImageDraw.Draw(c)
for k in range(26):
    x=random.randint(30,480); y=random.randint(30,480); col=random.choice([(235,232,220),(210,200,170),(200,40,35),(40,90,170),(230,200,40),(160,160,160)])
    w=random.randint(14,46); h=random.randint(10,34); ang=random.uniform(0,180)
    poly=[(x+w*math.cos(math.radians(ang+t))*0.5, y+h*math.sin(math.radians(ang+t))*0.5) for t in (0,90+random.randint(-20,20),180,270+random.randint(-20,20))]
    d.polygon(poly,fill=col+(255,),outline=(60,60,60,255))
for k in range(30):
    x=random.randint(20,490); y=random.randint(20,490); d.line([x,y,x+random.randint(-9,9),y+random.randint(-9,9)],fill=(230,220,200,255),width=3)
for k in range(6):
    x=random.randint(40,470); y=random.randint(40,470); d.rounded_rectangle([x,y,x+30,y+14],5,fill=random.choice([(180,30,30),(40,140,60),(190,190,195)])+(255,))
A.paste(c,(0,S))
# puddle
c=cell(3); d=ImageDraw.Draw(c)
for k in range(40):
    r=random.uniform(40,140); x=256+random.gauss(0,60); y=256+random.gauss(0,35)
    d.ellipse([x-r,y-r*0.6,x+r,y+r*0.6],fill=(38,44,52,255))
c=c.filter(ImageFilter.GaussianBlur(8)); px=c.load()
for y in range(S):
    for x in range(S):
        r,g,b,a=px[x,y]; px[x,y]=(38,44,52,255 if a>140 else 0)
A.paste(c,(S,S))
A.save('out/Grime.png')
bg=Image.new('RGBA',A.size,(120,118,112,255)); Image.alpha_composite(bg,A).convert('RGB').resize((512,512)).save('out/grime_prev.jpg')

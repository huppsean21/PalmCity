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
# cracks: thin grey-brown hairlines with branches, not black ink
c=cell(0); d=ImageDraw.Draw(c)
def crack(x,y,a,L,w):
    if L<8 or w<1: return
    for s in range(int(L/6)):
        nx=x+6*math.cos(a); ny=y+6*math.sin(a); g=random.randint(58,74); d.line([x,y,nx,ny],fill=(g,g-4,g-8,255),width=max(1,int(w))); x,y=nx,ny; a+=random.uniform(-0.16,0.16)
        if random.random()<0.03: crack(x,y,a+random.choice([-1,1])*random.uniform(0.5,1.1),L*0.5,w*0.7)
crack(60,250,0.05,380,3); crack(250,70,1.55,300,2)
A.paste(c,(0,0))
# oil stain: a soaked-in smear -- dark core fading to a ragged, lighter rim, plus drips
import numpy as np
rng=np.random.default_rng(1986)
yy,xx=np.mgrid[0:S,0:S].astype(float)
f=np.zeros((S,S))
for k in range(14):
    cx=256+rng.normal(0,55); cy=256+rng.normal(0,40); r=rng.uniform(45,110)
    f+=np.exp(-(((xx-cx)/r)**2+((yy-cy)/(r*0.75))**2))
for k in range(18):
    cx=256+rng.normal(0,120); cy=256+rng.normal(0,90); r=rng.uniform(4,12)
    f+=0.9*np.exp(-(((xx-cx)/r)**2+((yy-cy)/r)**2))
n=np.zeros((S,S))
for oct,amp in ((8,0.5),(16,0.3),(64,0.2)):
    g=rng.random((oct,oct)); n+=amp*np.array(Image.fromarray((g*255).astype(np.uint8)).resize((S,S),Image.BICUBIC))/255.
f=np.clip(f/f.max(),0,1)
v=f*0.85+(n-0.5)*0.45
alpha=(v>0.14)
dk=np.clip((v-0.14)/0.7,0,1)
col=(105-70*dk+(n-0.5)*20).clip(25,120)
alpha[:12,:]=0; alpha[-12:,:]=0; alpha[:,:12]=0; alpha[:,-12:]=0
o=np.zeros((S,S,4),np.uint8); o[...,0]=col; o[...,1]=col*0.97; o[...,2]=col*0.93; o[...,3]=alpha*255
A.paste(Image.fromarray(o,'RGBA'),(S,0))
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

# Dirt.png: the grubby base strip (multiply). u tiles (wraps seamlessly), v=0 is the kerb/wall edge.
# White = clean; blotchy brown-grey dirt everywhere at low strength, heavier toward the edge.
import numpy as np
rng=np.random.default_rng(7)
DW,DH=1024,256
def tile_noise(cells_u,cells_v):
    g=rng.random((cells_v,cells_u)); g=np.concatenate([g,g[:,:1]],1)   # wrap in u
    im=Image.fromarray((g*255).astype(np.uint8)).resize((DW+DW//cells_u,DH),Image.BICUBIC)
    return np.array(im,float)[:,:DW]/255.
n=0.5*tile_noise(8,3)+0.3*tile_noise(32,8)+0.2*tile_noise(128,32)
v=np.linspace(0,1,DH)[:,None]
edge=np.clip(1-v/0.55,0,1)**1.6                         # strong in the first ~half
blot=np.clip((n-0.42)*2.2,0,1)                          # patchy stains
dirt=0.10*n+0.16*blot+edge*(0.26+0.28*n)                # 0 clean .. ~0.7 grubby (edges ~25% darker, round 7)
dirt=np.clip(dirt,0,0.72)
r=1-dirt; g=1-dirt*1.04; b=1-dirt*1.12
D=(np.stack([r,g,b],-1).clip(0,1)*255).astype(np.uint8)
Image.fromarray(D[::-1].copy(),'RGB').save('out/Dirt.png')   # PIL row 0 is v=1, so flip: dirty edge at v=0


# Streaks.png: wall grime (multiply), u tiles every ~6 m, v=0 at the ground, v=1 at the roofline.
# Rain streaks hanging from the roofline and from sill heights, stained/peeling patches, and a damp, darker top band.
rng=np.random.default_rng(11)
SW,SH=1024,512
dk=np.zeros((SH,SW))                                    # row 0 = top of the wall (PIL), flipped on save
yy=np.arange(SH)[:,None]
def drip(x,y0,L,w,a):
    xs=np.arange(SW)
    for y in range(int(y0),min(SH,int(y0+L))):
        t=(y-y0)/L
        cx=x+3*np.sin(y*0.05+x)                         # a little wobble
        d=np.minimum(np.abs(xs-cx),SW-np.abs(xs-cx))    # wrap in u
        dk[y]+=a*(1-t)**1.3*np.clip(1-d/(w*(1-0.5*t)),0,1)
for k in range(70):                                     # from the roofline
    drip(rng.uniform(0,SW),rng.uniform(0,12),rng.uniform(60,330),rng.uniform(3,13),rng.uniform(0.12,0.30))
for sill in (0.30,0.62):                                # under window sills (roughly one storey up / two up)
    for k in range(26):
        drip(rng.uniform(0,SW),sill*SH+rng.uniform(-8,8),rng.uniform(30,140),rng.uniform(3,9),rng.uniform(0.10,0.24))
top=np.clip(1-yy/(SH*0.12),0,1)**1.5*0.22             # damp band under the eaves
dk+=top
nz=0.35*tile_noise(8,4)+0.35*tile_noise(32,16)+0.3*tile_noise(128,64)            # reuse the wrap-in-u noise (DW x DH) -> resize
nz=np.array(Image.fromarray((nz*255).astype(np.uint8)).resize((SW,SH),Image.BICUBIC),float)/255.
for k in range(4):                                      # stained / peeling patches, ragged (few, so tiling doesn't show)
    cx=rng.uniform(0,SW); cy=rng.uniform(SH*0.15,SH*0.85); r=rng.uniform(25,70)
    xs=np.arange(SW)[None,:]; dx=np.minimum(np.abs(xs-cx),SW-np.abs(xs-cx))
    f=np.exp(-((dx/r)**2+((yy-cy)/(r*0.8))**2))+(nz-0.5)*0.9
    dk+=np.where(f>0.45,rng.uniform(0.05,0.10)*(0.6+0.8*nz),0)
dk+=0.06*nz                                             # general uneven weathering
dk=np.clip(dk,0,0.55)
W2=np.stack([1-dk,1-dk*1.05,1-dk*1.12],-1).clip(0,1)
Image.fromarray((W2*255).astype(np.uint8),'RGB').save('out/Streaks.png')   # row 0 is the roofline = v=1

# Builds Palm City's surface textures from CC0 ambientCG scans (downloaded from ambientcg.com).
import numpy as np, glob
from PIL import Image, ImageFilter
A='/workspace/pcgfx/acg2/'; O='/workspace/pcgfx/tex2/'
rng=np.random.default_rng(1986)
def load(asset,kind,size):
    f=glob.glob(f'{A}{asset}/*_{kind}.jpg')[0]
    im=Image.open(f).convert('RGB' if kind!='Roughness' and kind!='Displacement' and kind!='AmbientOcclusion' else 'L').resize((size,size),Image.LANCZOS)
    return np.asarray(im).astype(np.float32)/255.
def save(a,name,q=84):
    a=np.clip(a,0,1)
    Image.fromarray((a*255+0.5).astype(np.uint8)).save(O+name+('.png' if name.endswith(('_g','_e')) else '.jpg'),**({} if name.endswith(('_g','_e')) else {'quality':q}))
def lum(c): return c[...,0]*0.299+c[...,1]*0.587+c[...,2]*0.114
def detail(c,mean=0.8,sat=0.35):
    """Normalise to a mean brightness and keep only some of the hue, so the game's own colour tints it."""
    L=lum(c)[...,None]; c=L+(c-L)*sat
    return c*(mean/max(1e-3,lum(c).mean()))
def noise(size,scale,seed):
    r=np.random.default_rng(seed); n=r.random((scale,scale)).astype(np.float32)
    im=Image.fromarray((n*255).astype(np.uint8)).resize((size,size),Image.BICUBIC)
    # tile: blend with rolled copy
    a=np.asarray(im).astype(np.float32)/255.
    return a
def fbm(size,seed,oct=4,base=4):
    s=np.zeros((size,size),np.float32);amp=0.5;tot=0
    for i in range(oct):
        k=base*2**i; n=np.random.default_rng(seed+i).random((k,k)).astype(np.float32)
        n=np.tile(n,(3,3)); im=Image.fromarray((n*255).astype(np.uint8)).resize((size*3,size*3),Image.BICUBIC)
        s+=amp*np.asarray(im).astype(np.float32)[size:2*size,size:2*size]/255.; tot+=amp; amp*=0.5
    return s/tot
def normal_from_height(h,strength):
    dx=(np.roll(h,-1,1)-np.roll(h,1,1))*strength; dy=(np.roll(h,-1,0)-np.roll(h,1,0))*strength
    n=np.dstack([-dx,dy,np.ones_like(h)]); n/=np.linalg.norm(n,axis=2,keepdims=True); return n*0.5+0.5
def blend_normal(n1,n2):
    a=n1*2-1; b=n2*2-1; r=np.dstack([a[...,0]+b[...,0],a[...,1]+b[...,1],a[...,2]*b[...,2]])
    r/=np.linalg.norm(r,axis=2,keepdims=True); return r*0.5+0.5

S=2048
# ---------- Road: real asphalt, worn markings, tyre tracks, cracks and oil (u across four lanes, v along) ----------
c=load('Asphalt031','Color',S); n=load('Asphalt031','NormalGL',S)
g=lum(c); g=0.16+0.10*(g-g.mean())/max(1e-3,g.std())*0.5
road=np.dstack([g,g*0.99,g*0.96])
u=(np.arange(S)+0.5)/S; U=np.tile(u,(S,1)); V=1-U.T
lane=np.abs(np.mod(U*4,1)-0.5)
road*= (1-0.10*np.exp(-((lane-0.2)/0.06)**2))[...,None]          # tyre tracks polished darker
road*= (1+0.06*np.exp(-((lane-0.36)/0.05)**2))[...,None]         # dusty middle of each lane
oil=fbm(S,11,4,6); road*=(1-0.22*np.clip((oil-0.6)/0.2,0,1)*np.exp(-((lane-0.0)/0.25)**2))[...,None]
patch=fbm(S,12,3,3); road*=np.where(patch>0.68,0.86,1.0)[...,None]
wear=fbm(S,13,4,24)
def paint(mask,col):
    global road
    m=(mask & (wear>0.33)).astype(np.float32)*np.clip((wear-0.33)*6,0,1)
    m=np.asarray(Image.fromarray((m*255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.8))).astype(np.float32)/255.
    road=road*(1-m[...,None])+np.array(col)[None,None,:]*m[...,None]*(0.85+0.15*lum(c)[...,None]/lum(c).mean())
paint(((U>0.035)&(U<0.05))|((U>0.95)&(U<0.965)),(0.70,0.69,0.65))
paint((((U>0.2465)&(U<0.2535))|((U>0.7465)&(U<0.7535)))&(V<0.45),(0.70,0.69,0.65))
paint(((U>0.486)&(U<0.494))|((U>0.506)&(U<0.514)),(0.66,0.52,0.16))
# cracks
cr=fbm(S,14,5,5); crack=(np.abs(cr-0.5)<0.006)&(fbm(S,15,2,3)>0.5); road*=np.where(crack,0.45,1.0)[...,None]
h=lum(c)*0.5-crack*0.8
save(road,'Road'); save(blend_normal(n,normal_from_height(h,1.5)),'Road_n',90)
# ---------- Crosswalk: asphalt with worn white bars (painted where v < 0.55) ----------
S2=512
cc=load('Asphalt031','Color',S2); g=lum(cc); g=0.16+0.05*(g-g.mean())/g.std()
cw=np.dstack([g,g*0.99,g*0.96]); u2=(np.arange(S2)+0.5)/S2; U2=np.tile(u2,(S2,1)); V2=1-U2.T
w2=fbm(S2,21,3,32); m=((V2<0.55)&(w2>0.25)).astype(np.float32)*np.clip((w2-0.25)*10,0,1)
cw=cw*(1-m[...,None])+np.array([0.72,0.71,0.68])*m[...,None]
save(cw,'Crosswalk'); save(load('Asphalt031','NormalGL',S2),'Crosswalk_n',90)
# ---------- Asphalt (car parks, roofs): darker grainy asphalt, tinted by the game ----------
save(detail(load('Asphalt025C','Color',S),0.8,0.2),'Asphalt'); save(load('Asphalt025C','NormalGL',S),'Asphalt_n',90)
# ---------- Concrete pavement: real concrete with 3 x 3 slab joints per 4 m repeat, gum and stains ----------
c=detail(load('Concrete031','Color',S),0.82,0.3); n=load('Concrete031','NormalGL',S)
j=np.zeros((S,S),np.float32); step=S//3
for k in range(3):
    j[:,k*step:k*step+3]=1; j[k*step:k*step+3,:]=1
c*=(1-0.45*j)[...,None]
st=fbm(S,31,4,5); c*=(1-0.18*np.clip((st-0.58)/0.2,0,1))[...,None]
gum=(rng.random((S,S))>0.99985).astype(np.float32); gum=np.asarray(Image.fromarray((gum*255).astype(np.uint8)).filter(ImageFilter.MaxFilter(5))).astype(np.float32)/255.
c*=(1-0.35*gum)[...,None]
save(c,'Concrete'); save(blend_normal(n,normal_from_height(-j*0.6,3)),'Concrete_n',90)
# ---------- Grass: dry, patchy SoCal lawn mixed with bare dirt ----------
gr=load('Grass004','Color',S); dirt=load('Ground037','Color',S)
mix=np.clip((fbm(S,41,4,4)-0.6)/0.12,0,1)[...,None]*0.8
gr=gr*(0.42/lum(gr).mean()); dirt=dirt*(0.40/lum(dirt).mean())*np.array([1.05,0.95,0.8])
gg=gr*(1-mix)+dirt*mix
L=lum(gg)[...,None]; gg=L+(gg-L)*0.45; gg*=0.8/lum(gg).mean()
save(gg,'Grass'); save(load('Grass004','NormalGL',S),'Grass_n',90)
# ---------- Sand ----------
save(detail(load('Ground054','Color',S),0.82,0.25),'Sand'); save(load('Ground054','NormalGL',S),'Sand_n',90)

# ---------- Facades: same window grid as Prims.BuildFacade (4 x 4 windows per repeat), on real plaster or brick ----------
def facade(asset,name,sat,mean,seed):
    S=1024; cell=S//4; f=cell/64.
    rep=4 if 'Brick' in asset else 1
    base=detail(np.tile(load(asset,'Color',S//rep),(rep,rep,1))[:S,:S] if rep>1 else load(asset,'Color',S),mean,sat)
    bn=np.tile(load(asset,'NormalGL',S//rep),(rep,rep,1))[:S,:S] if rep>1 else load(asset,'NormalGL',S)
    if base.shape[0]<S: base=np.asarray(Image.fromarray((np.clip(base,0,1)*255).astype(np.uint8)).resize((S,S))).astype(np.float32)/255.
    r=np.random.default_rng(seed); kind=r.choice([0,1,2],size=(4,4),p=[0.62,0.26,0.12])
    alb=base.copy(); gloss=np.zeros((S,S,4),np.float32); gloss[...,3]=0.10; glow=np.zeros((S,S,3),np.float32); rel=np.zeros((S,S),np.float32)
    yy,xx=np.mgrid[0:S,0:S]; cx=(xx%cell)/f; cy=(yy%cell)/f   # cy measured from the TOP in image space
    cyu=64-cy   # Unity v increases upward; image row 0 is the top
    K=kind[(S-1-yy)//cell, xx//cell]
    win=(cx>=14)&(cx<50)&(cyu>=16)&(cyu<50)
    frame=win&((cx<16)|(cx>=48)|(cyu<18)|(cyu>=48)|((cx>=31)&(cx<33)))
    glass=win&~frame
    blind=glass&(K==1)&(cyu>26)
    up=(cyu-16)/34.
    gl=np.dstack([0.13+0.05*up,0.16+0.05*up,0.20+0.06*up])
    lit=np.dstack([0.40+0*up,0.34+0*up,0.22+0*up])
    sl=0.62+0.05*((cyu//3)%2)
    alb=np.where(frame[...,None],np.array([0.30,0.29,0.28]),alb)
    alb=np.where((glass&(K!=1))[...,None],np.where((K==2)[...,None],lit,gl),alb)
    alb=np.where(blind[...,None],np.dstack([sl,sl*0.96,sl*0.88]),alb)
    alb=np.where((glass&(K==1)&(cyu<=26))[...,None],gl,alb)
    # sills and streaks of grime running down from each sill
    sill=(cyu>=12)&(cyu<16)&(cx>=12)&(cx<52)
    alb=np.where(sill[...,None],alb*0.8,alb)
    streak_n=np.asarray(Image.fromarray((r.random((1,S))*255).astype(np.uint8)).resize((S,S),Image.BILINEAR)).astype(np.float32)/255.
    streak=(cx>=13)&(cx<51)&(cyu<12)
    alb=np.where(streak[...,None],alb*(1-0.30*(1-cyu/12)*streak_n)[...,None],alb)
    # ground-floor-like dirt band at each floor line, and broad weathering
    alb*= (1-0.10*(cyu<2))[...,None]
    wea=fbm(S,seed+5,4,3); alb*=(1-0.16*np.clip((wea-0.55)/0.25,0,1))[...,None]
    # AC units in a few windows (box below sill)
    gloss[...,0]=np.where(glass&~blind,0.75,np.where(frame,0.4,0)); gloss[...,3]=np.where(glass&~blind,0.9,np.where(frame,0.5,np.where(blind,0.6,0.1)))
    pane=(glass&~blind)|blind
    glow=np.where((pane&(K==2))[...,None],0.85,np.where((pane&(K==1))[...,None],0.18,0.0))*np.ones(3)
    rel=np.where(win,np.where(glass,-0.4,0.1),0)+np.where(sill,0.4,0)
    nm=blend_normal(bn,normal_from_height(np.asarray(Image.fromarray(((rel+1)*100).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.2))).astype(np.float32)/100.,4))
    save(alb,name); save(nm,name+'_n',90); save(gloss,name+'_g'); save(glow,name+'_e')
facade('Plaster007','Facade',0.25,0.80,321)
facade('Bricks101','FacadeBrick',0.6,0.60,654)
print('ok')
# ---------- Stucco: plain weathered render for small shops, garages and hoardings ----------
st=detail(load('Plaster007','Color',2048),0.80,0.25); w=fbm(2048,77,4,3); st*=(1-0.15*np.clip((w-0.55)/0.25,0,1))[...,None]
save(st,'Stucco'); save(load('Plaster007','NormalGL',2048),'Stucco_n',90)
print('stucco ok')

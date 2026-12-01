# Parody shop signs, posters and awning canvas for Palm City. Fonts: Google Fonts (SIL OFL); the images are original.
from PIL import Image, ImageDraw, ImageFont, ImageFilter
import numpy as np, glob, random
G='/usr/share/fonts/truetype/sand-box/google/'
def font(name,size):
    f=sorted(glob.glob(G+name+'/*.ttf'))
    return ImageFont.truetype(f[0],size)
random.seed(1986)
def grime(im,amount=0.25,seed=0):
    a=np.asarray(im.convert('RGB')).astype(np.float32)/255.
    r=np.random.default_rng(seed); h,w=a.shape[:2]
    n=Image.fromarray((r.random((h//16+1,w//16+1))*255).astype(np.uint8)).resize((w,h),Image.BICUBIC)
    n=np.asarray(n).astype(np.float32)/255.
    streak=Image.fromarray((r.random((1,w))*255).astype(np.uint8)).resize((w,h),Image.BILINEAR)
    s=np.asarray(streak).astype(np.float32)/255.*np.linspace(0,1,h)[:,None]
    a*= (1-amount*n)[...,None]*(1-amount*0.25*s)[...,None]
    a+= (r.random(a.shape[:2])[...,None]-0.5)*0.04
    return Image.fromarray((np.clip(a,0,1)*255).astype(np.uint8))
def sign(w,h,bg,fg,text,fnt,sub=None,subf=None,border=None,seed=0):
    im=Image.new('RGB',(w,h),bg); d=ImageDraw.Draw(im)
    if border: d.rectangle([6,6,w-7,h-7],outline=border,width=10)
    size=int(h*0.62) if sub is None else int(h*0.5)
    f=font(fnt,size)
    while d.textlength(text,font=f)>w*0.9: size-=4; f=font(fnt,size)
    bb=d.textbbox((0,0),text,font=f); tw,th=bb[2]-bb[0],bb[3]-bb[1]
    y=(h-th)//2-bb[1] if sub is None else int(h*0.08)-bb[1]
    d.text(((w-tw)//2+4,y+4),text,font=f,fill=(0,0,0))
    d.text(((w-tw)//2,y),text,font=f,fill=fg)
    if sub:
        f2=font(subf or fnt,int(h*0.2)); bb=d.textbbox((0,0),sub,font=f2)
        d.text(((w-(bb[2]-bb[0]))//2,int(h*0.72)-bb[1]),sub,font=f2,fill=fg)
    return grime(im,0.22,seed)
O='/workspace/pcgfx/signs/'
# storefront signs for the park shops (5:1)
sign(1280,256,(176,28,24),(250,214,90),'CLUCK SHACK','Bungee','FRIED CHICKEN  -  OPEN LATE','Oswald',(250,214,90),1).save(O+'Sign_Food.jpg',quality=88)
sign(1280,256,(24,30,44),(235,235,230),'FADEZ BARBERS','Alfa Slab One','CUTS  -  SHAVES  -  LINE-UPS','Oswald',(200,40,40),2).save(O+'Sign_Barber.jpg',quality=88)
sign(1280,256,(232,226,210),(30,30,32),'THREADZ','Archivo Black','URBAN CLOTHING  -  SHOES  -  HATS','Oswald',(30,30,32),3).save(O+'Sign_Clothes.jpg',quality=88)
sign(1280,256,(30,30,30),(220,40,30),'IRON SIGHT','Black Ops One','GUNS  &  AMMO  -  LICENSED DEALER','Oswald',(220,40,30),4).save(O+'Sign_Guns.jpg',quality=88)
sign(1280,256,(28,70,120),(245,245,240),'QUIK COAT','Bungee','PAINT  &  BODY  -  NO QUESTIONS','Oswald',(245,200,40),5).save(O+'Sign_Spray.jpg',quality=88)
sign(1280,256,(40,40,40),(240,200,40),'IRON PIT GYM','Anton','MUSCLE BEACH STYLE  -  FREE WEIGHTS','Oswald',(240,200,40),6).save(O+'Sign_Gym.jpg',quality=88)
# atlas of 8 downtown shop signs, 2 across x 4 down, each 1024 x 256
shops=[((120,20,20),(255,230,120),'LIQUOR','Anton','BEER  WINE  LOTTO'),((20,60,40),(240,240,220),'PAWN & GOLD','Alfa Slab One','WE BUY  -  WE SELL'),
       ((230,220,200),(30,60,140),'SUDS LAUNDRY','Archivo Black','COIN-OP  24 HRS'),((240,240,240),(180,20,20),'DISCOUNT RX','Archivo Black','PHARMACY  -  PHOTO'),
       ((250,170,190),(90,30,40),'DONUT HOLE','Carter One','HOT COFFEE  -  FRESH DAILY'),((30,30,30),(60,220,120),'24/7 MARKET','Bebas Neue','ICE  -  SNACKS  -  SMOKES'),
       ((250,210,40),(20,20,20),'CHECKS CASHED','Anton','PAYDAY LOANS  -  NO CREDIT'),((20,20,24),(220,60,200),'INK CITY TATTOO','Black Ops One','WALK-INS WELCOME')]
atlas=Image.new('RGB',(2048,1024))
for i,(bg,fg,t,f,s) in enumerate(shops):
    atlas.paste(sign(1024,256,bg,fg,t,f,s,'Oswald',fg,10+i),((i%2)*1024,(i//2)*256))
atlas.save(O+'ShopSigns.jpg',quality=88)
# posters, 4 across x 2 down, 256 x 384 each
posters=[((230,200,60),(20,20,20),'VOTE','NO ON 13'),((20,20,20),(240,60,40),'DRIVE-BY','IN THEATERS'),((240,236,226),(30,30,30),'LOST DOG','CALL 555-0142'),
         ((200,40,60),(250,240,220),'K-JAH','RADIO 94.6'),((40,90,160),(250,250,250),'BOXING','SAT NIGHT'),((250,250,250),(200,20,20),'SALE','EVERYTHING'),
         ((60,60,60),(240,200,40),'RAVE','WAREHOUSE 9'),((20,120,90),(250,240,200),'JESUS','SAVES')]
pa=Image.new('RGB',(1024,768))
for i,(bg,fg,t,s) in enumerate(posters):
    im=Image.new('RGB',(256,384),bg); d=ImageDraw.Draw(im)
    f=font('Anton',96); 
    while d.textlength(t,font=f)>230: f=font('Anton',f.size-6)
    bb=d.textbbox((0,0),t,font=f); d.text(((256-bb[2]+bb[0])//2,90-bb[1]),t,font=f,fill=fg)
    f2=font('Oswald',36); bb=d.textbbox((0,0),s,font=f2); d.text(((256-bb[2]+bb[0])//2,250-bb[1]),s,font=f2,fill=fg)
    d.rectangle([20,200,236,206],fill=fg)
    pa.paste(grime(im,0.45,30+i),((i%4)*256,(i//4)*384))
pa.save(O+'Posters.jpg',quality=85)
# awning canvas: light and dark stripes, tinted by the game
a=np.zeros((256,256,3),np.float32)
x=np.arange(256); stripe=((x//32)%2==0).astype(np.float32)
a[:]=(0.95-0.45*stripe)[None,:,None]
im=grime(Image.fromarray((a*255).astype(np.uint8)),0.3,99); im.save(O+'Awning.jpg',quality=88)
# world shells (round 3): more parody chains, hotels on the strip, the port and the airport
world=[('Burger',(200,30,30),(255,220,60),'BUN SLINGER','Bungee','BURGERS  -  FRIES  -  SHAKES',(255,220,60)),
       ('Pizza',(20,110,50),(250,245,230),'SLICE PALACE','Carter One','PIZZA BY THE SLICE  -  DELIVERY',(220,40,40)),
       ('Chicken2',(250,200,40),(150,20,20),'CLUCK SHACK','Bungee','DRIVE-THRU  -  BUCKETS  -  WINGS',(150,20,20)),
       ('Hotel1',(240,170,190),(40,30,60),'HOTEL PALMERA','Alfa Slab One','VACANCY  -  POOL  -  COLOR TV',(40,30,60)),
       ('Hotel2',(120,220,220),(20,40,70),'SEABREEZE MOTEL','Carter One','WEEKLY RATES  -  OCEAN VIEW',(20,40,70)),
       ('Hotel3',(250,240,220),(200,60,60),'THE CORAL CLUB','Bebas Neue','COCKTAILS  -  LIVE MUSIC',(200,60,60)),
       ('Hotel4',(40,40,90),(250,200,90),'STARLITE INN','Anton','NO VACANCY',(250,200,90)),
       ('Port',(30,60,90),(240,240,230),'PORT OF PALM CITY','Archivo Black','TERMINAL 3  -  AUTHORIZED ONLY',(240,200,40)),
       ('Freight',(180,90,30),(250,250,240),'BAYSIDE FREIGHT','Anton','SHIPPING  -  STORAGE  -  TRUCKING',(250,250,240)),
       ('Airport',(30,50,80),(250,250,250),'PALM CITY INTL','Archivo Black','DEPARTURES  -  ARRIVALS',(250,200,60)),
       ('Safehouse',(60,60,62),(230,230,225),'SAFEHOUSE','Black Ops One','SAVE YOUR GAME HERE',(230,60,40)),
       ('Feed',(120,70,40),(250,235,200),'VALLEY FEED & SEED','Alfa Slab One','HAY  -  TACK  -  TRACTOR PARTS',(250,235,200)),
       ('Police',(20,30,70),(245,245,250),'POLICE','Archivo Black','PALM CITY POLICE DEPARTMENT',(240,200,60))]
for i,(n,bg,fg,t,f,sub,b) in enumerate(world):
    sign(1280,256,bg,fg,t,f,sub,'Oswald',b,40+i).save(O+'Sign_'+n+'.jpg',quality=88)
print('ok')

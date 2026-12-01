import numpy as np, scipy.io.wavfile as W, scipy.signal as S, subprocess, os, json, glob, shutil, soundfile as SF
SR=44100
K='sounddl/k/'
OUT='out/Audio'
shutil.rmtree('out',ignore_errors=True)
meta=json.load(open('sounddl/meta.json'))
tts=json.load(open('tts_out/meta.json'))
credits=[]   # (event, file, source desc, url, license)
rng=np.random.default_rng(3)

def load_any(path,stereo=False):
    a,sr=SF.read(path,always_2d=True,dtype='float32')
    if sr!=SR:
        g=np.gcd(sr,SR); a=S.resample_poly(a,SR//g,sr//g,axis=0).astype(np.float32)
    return a if stereo else a.mean(1)
def fs(sid,stereo=False): return load_any('wav/%s.wav'%sid,stereo)
def kn(rel,stereo=False):
    tmp='/tmp/k.wav'; subprocess.run(['ffmpeg','-v','error','-y','-i',K+rel,'-ar',str(SR),tmp],check=True)
    return load_any(tmp,stereo)
def seg(a,t0,t1=None): return a[int(t0*SR):(int(t1*SR) if t1 else None)]
def trim(a,db=-42,pad=0.01):
    env=np.abs(a) if a.ndim==1 else np.abs(a).max(1)
    th=env.max()*10**(db/20); idx=np.where(env>th)[0]
    if len(idx)==0: return a
    s=max(0,idx[0]-int(pad*SR)); e=min(len(a),idx[-1]+int(pad*SR)*4)
    return a[s:e]
def peak(a,db=-1):
    m=np.abs(a).max(); return a*(10**(db/20)/m) if m>0 else a
def rms(a,db):
    r=np.sqrt(np.mean(a**2)); a=a*(10**(db/20)/r) if r>0 else a
    m=np.abs(a).max()
    return a*(0.97/m) if m>0.97 else a   # never clip
def fade(a,i=0.005,o=0.03):
    a=a.copy(); n=len(a); fi=min(n//2,int(i*SR)); fo=min(n//2,int(o*SR))
    sh=(-1,) if a.ndim==1 else (-1,1)
    if fi: a[:fi]*=np.linspace(0,1,fi).reshape(sh)
    if fo: a[-fo:]*=np.linspace(1,0,fo).reshape(sh)
    return a
def loop(a,x=0.25):
    n=int(x*SR); n=min(n,len(a)//3)
    head,body,tail=a[:n],a[n:-n] if n else a,a[-n:]
    sh=(-1,) if a.ndim==1 else (-1,1)
    k=np.linspace(0,1,n).reshape(sh)
    # equal-power crossfade of the tail into the head
    mix=tail*np.cos(k*np.pi/2)+head*np.sin(k*np.pi/2)
    return np.concatenate([mix,body]) if n else a
def pitch(a,f):
    n=int(len(a)/f); x=np.linspace(0,len(a)-1,n)
    if a.ndim==1: return np.interp(x,np.arange(len(a)),a).astype(np.float32)
    return np.stack([np.interp(x,np.arange(len(a)),a[:,c]) for c in range(a.shape[1])],1).astype(np.float32)
def filt(a,kind,f,order=2):
    sos=S.butter(order,f,btype=kind,fs=SR,output='sos'); return S.sosfilt(sos,a,axis=0).astype(np.float32)
def shelf_low(a,f,gain_db):
    lo=filt(a,'lowpass',f); return a+lo*(10**(gain_db/20)-1)
def sat(a,d): return (np.tanh(a*d)/np.tanh(d)).astype(np.float32)
def radio(a):
    a=filt(filt(a,'highpass',450,4),'lowpass',2800,4); a=sat(peak(a,-3),3.0)
    noise=filt(rng.standard_normal(int(0.12*SR)).astype(np.float32),'highpass',1500)*0.25
    q=np.concatenate([noise*np.linspace(1,0.6,len(noise)),np.zeros(int(0.03*SR),np.float32),a,np.zeros(int(0.02*SR),np.float32),noise[:int(0.08*SR)]])
    return q
def megaphone(a):
    a=filt(filt(a,'highpass',600,4),'lowpass',3500,4); a=sat(peak(a,-2),5.0)
    echo=np.zeros(len(a)+int(0.18*SR),np.float32); echo[:len(a)]+=a; echo[int(0.18*SR):]+=0.3*a
    return echo
def muffle(a,f=900):
    a=filt(a,'lowpass',f,4); ir=rng.standard_normal(int(0.25*SR)).astype(np.float32)*np.exp(-np.linspace(0,8,int(0.25*SR))).astype(np.float32)*0.03
    return (a+S.fftconvolve(a,ir)[:len(a)]).astype(np.float32)
def splits(a,min_gap=0.12,db=-30,min_len=0.15):
    env=np.abs(a) if a.ndim==1 else np.abs(a).max(1)
    win=int(0.01*SR); env=np.convolve(env,np.ones(win)/win,'same'); th=env.max()*10**(db/20)
    on=env>th; out=[]; i=0; n=len(a); gap=int(min_gap*SR)
    while i<n:
        if on[i]:
            j=i; last=i
            while j<n and j-last<gap:
                if on[j]: last=j
                j+=1
            if (last-i)/SR>=min_len: out.append(a[max(0,i-int(0.005*SR)):min(n,last+int(0.05*SR))])
            i=j
        else: i+=1
    return out
def write(event,name,a,src,stereo=False,q=5):
    d=os.path.join(OUT,event); os.makedirs(d,exist_ok=True)
    if not stereo and a.ndim>1: a=a.mean(1)
    a=np.clip(a,-1,1)
    tmp='/tmp/w.wav'; W.write(tmp,SR,(a*32767).astype(np.int16))
    p=os.path.join(d,name+'.ogg')
    subprocess.run(['ffmpeg','-v','error','-y','-i',tmp,'-c:a','libvorbis','-q:a',str(q),p],check=True)
    for s in (src if isinstance(src,list) else [src]): credits.append((event,name,s))
def F(sid): d=meta[str(sid)]; return 'freesound:%s'%sid
KEN={'impact':'kenney:Impact Sounds','interface':'kenney:Interface Sounds','rpg':'kenney:RPG Audio','voice':'kenney:Voiceover Pack'}
def T(fn): d=tts[fn]; return 'tts:%s:%s'%(d['voice'],d['text'])
def ttsl(bank): return sorted([k for k,v in tts.items() if v['bank']==bank])
def ttsa(fn): return load_any(fn)

# ---------------- engines ----------------
L=['Idle','Low','Med','High']
gioco={'Idle':401552,'Low':401556,'Med':401555,'High':401551}
def eng(set_,layer,a,src):
    a=rms(loop(fade(a,0.0,0.0),min(0.3,len(a)/SR/4)), -16 if layer in('Idle','Low') else -14)
    write('Vehicles/Engine/%s/%s'%(set_,layer),set_.lower()+'_'+layer.lower(),a,src)
for l in L:
    base=fs(gioco[l])
    eng('Sedan',l,base,F(gioco[l]))
    sp=pitch(filt(base,'highpass',90),1.22); sp=sat(peak(sp,-3),1.8)
    eng('Sports',l,sp,F(gioco[l]))
    mu=shelf_low(pitch(base,0.8),180,7); mu=sat(peak(mu,-3),2.2)
    if l=='Idle':
        v8=fs(535038); mu=v8   # a real V8 burble at idle
        eng('Muscle',l,mu,F(535038))
    else:
        eng('Muscle',l,mu,F(gioco[l]))
bus=fs(54909)
for l,f in zip(L,[1.0,1.3,1.62,1.95]):
    t=pitch(bus,f) if f!=1 else bus
    if l=='Idle': t=0.6*t+0.4*np.resize(fs(535044),len(t))
    eng('Truck',l,shelf_low(t,150,3),[F(54909)]+([F(535044)] if l=='Idle' else []))
bk=seg(fs(119455),2.0,18.0)
hay=seg(fs(49327),11.5,13.2)
eng('Bike','Idle',bk,F(119455))
eng('Bike','Low',pitch(bk,1.5),F(119455))
eng('Bike','Med',sat(peak(pitch(bk,2.1),-3),2.0),F(119455))
eng('Bike','High',pitch(hay,0.62),F(49327))
sc=fs(747916)
for l,f in zip(L,[0.8,1.0,1.35,1.75]):
    eng('Scooter',l,pitch(sc,f),F(747916))

# ---------------- vehicles ----------------
for sid in (401558,50898):
    write('Vehicles/EngineStart','start_%s'%sid,fade(peak(trim(fs(sid)),-3),0.002,0.15),F(sid))
write('Vehicles/EngineStop','stop_401557',fade(peak(trim(fs(401557)),-4),0.002,0.2),F(401557))
for sid in (629324,118243):
    write('Vehicles/Gear','gear_%s'%sid,fade(peak(trim(fs(sid)),-3)),F(sid))
for sid,(t0,t1) in {76806:(1.0,4.0),71736:(2.0,5.0),76805:(1.0,4.0)}.items():
    a=filt(seg(fs(sid),t0,t1),'highpass',300)
    write('Vehicles/Skid','skid_%s'%sid,rms(loop(a,0.4),-14),F(sid))
for sid in (332056,151624,332058):
    write('Vehicles/CrashLight','crash_light_%s'%sid,fade(peak(trim(fs(sid)),-2)),F(sid))
for i in range(5):
    write('Vehicles/CrashLight','metal_heavy_%d'%i,fade(peak(kn('impact-sounds/Audio/impactMetal_heavy_00%d.ogg'%i),-3)),KEN['impact'])
for sid in (237375,592388,420356,675470):
    write('Vehicles/CrashHeavy','crash_%s'%sid,fade(peak(trim(fs(sid)),-1),0.002,0.2),F(sid))
for sid in (235968,843247):
    write('Vehicles/Explosion','boom_%s'%sid,fade(peak(trim(fs(sid)),-1),0.002,0.5),F(sid))
def hornloop(a):
    a=trim(a); n=len(a); mid=a[int(n*0.25):int(n*0.75)]
    return rms(loop(mid,min(0.06,len(mid)/SR/4)),-12)
for sid in (434878,32417,182474 if False else 185479):
    write('Vehicles/HornCar','horn_%s'%sid,hornloop(fs(sid)),F(sid))
write('Vehicles/HornTruck','airhorn_131930',hornloop(fs(131930)),F(131930))
for ev,ids in {'Vehicles/DoorOpen':(50697,465610,260078),'Vehicles/DoorClose':(208695,173009,778421),'Vehicles/DoorSlam':(32415,213563,415927)}.items():
    for sid in ids:
        write(ev,ev.split('/')[1].lower()+'_%s'%sid,fade(peak(trim(fs(sid)),-2 if 'Slam' in ev else -5)),F(sid))
write('Vehicles/Handbrake','handbrake_173007',fade(peak(trim(fs(173007)),-6)),F(173007))
write('Vehicles/Alarm','alarm_51747',peak(trim(fs(51747)),-4),F(51747))
write('Vehicles/Struggle','struggle_682137',fade(peak(trim(fs(682137)),-4)),F(682137))
for i in (1,2,3,4):
    write('Vehicles/Struggle','cloth_%d'%i,fade(peak(kn('rpg-audio/Audio/cloth%d.ogg'%i),-6)),KEN['rpg'])
write('Vehicles/Freewheel','freewheel_274481',rms(loop(fs(274481),0.2),-20),F(274481))

# ---------------- footsteps ----------------
for surf,k in (('Concrete','concrete'),('Grass','grass'),('Wood','wood'),('Carpet','carpet')):
    for i in range(5):
        write('Footsteps/'+surf,'%s_%d'%(k,i),fade(peak(trim(kn('impact-sounds/Audio/footstep_%s_00%d.ogg'%(k,i))),-4)),KEN['impact'])
for sid in (778568,464699,505160):
    for j,p in enumerate(splits(fs(sid),0.08,-28,0.06)[:3]):
        write('Footsteps/Sand','sand_%s_%d'%(sid,j),fade(peak(p,-5)),F(sid))
for sid in (398554,144103,816413,778437):
    write('Footsteps/Metal','metal_%s'%sid,fade(peak(trim(fs(sid)),-5)),F(sid))
for j,(sid,t0,t1,f) in enumerate([(9508,0.0,0.35,1.25),(186748,0,0.4,1.1),(398032,0.0,0.4,1.3),(212143,0.0,0.35,1.2)]):
    if not os.path.exists('wav/%s.wav'%sid): continue
    a=pitch(trim(fs(sid)),f); a=seg(a,t0,t1)
    write('Footsteps/Water','water_%d'%j,fade(peak(a,-8),0.002,0.12),F(sid))
for i in range(5):
    write('Footsteps/Land','land_%d'%i,fade(peak(kn('impact-sounds/Audio/impactSoft_heavy_00%d.ogg'%i),-4)),KEN['impact'])

# ---------------- melee, guns ----------------
for sid in (60013,59988,389590,420668):
    write('Melee/Whoosh','whoosh_%s'%sid,fade(peak(trim(fs(sid)),-6)),F(sid))
for i in range(5):
    write('Melee/Hit','punch_%d'%i,fade(peak(kn('impact-sounds/Audio/impactPunch_medium_00%d.ogg'%i),-3)),KEN['impact'])
    write('Melee/HitHeavy','punch_heavy_%d'%i,fade(peak(kn('impact-sounds/Audio/impactPunch_heavy_00%d.ogg'%i),-2)),KEN['impact'])
for sid in (244513,390462):
    write('Melee/Hit','punch_%s'%sid,fade(peak(trim(fs(sid)),-3)),F(sid))
for j,p in enumerate(splits(fs(460509),0.1,-26,0.08)[:3]):
    write('Melee/HitHeavy','face_%d'%j,fade(peak(p,-2)),F(460509))
for sid in (417994,82027,187136):
    write('Melee/BodyFall','fall_%s'%sid,fade(peak(trim(fs(sid)),-4)),F(sid))
for ev,ids,db in (('Weapons/Pistol',(163456,427592),-0.5),('Weapons/Shotgun',(163455,266105),-0.3),('Weapons/SMG',(212602,136766),-1),
                 ('Weapons/Reload',(396331,405538),-6),('Weapons/DryFire',(881271,),-8),('Weapons/Ricochet',(148840,392975),-6),
                 ('Weapons/Impact',(496509,),-6),('Weapons/Glass',(141563,418194),-4)):
    for sid in ids:
        write(ev,ev.split('/')[1].lower()+'_%s'%sid,fade(peak(trim(fs(sid)),db),0.001,0.08),F(sid))
for i in range(3):
    write('Weapons/Impact','hit_metal_%d'%i,fade(peak(kn('impact-sounds/Audio/impactMetal_light_00%d.ogg'%i),-8)),KEN['impact'])
    write('Weapons/Glass','glass_%d'%i,fade(peak(kn('impact-sounds/Audio/impactGlass_heavy_00%d.ogg'%i),-5)),KEN['impact'])
write('Weapons/Switch','switch_click',fade(peak(kn('rpg-audio/Audio/metalClick.ogg'),-8)),KEN['rpg'])
write('Weapons/Switch','switch_latch',fade(peak(kn('rpg-audio/Audio/metalLatch.ogg'),-8)),KEN['rpg'])

# ---------------- voices ----------------
def voice(ev,name,a,src,db=-3,shout=False):
    a=filt(trim(a),'highpass',110)
    if shout: a=sat(peak(a,-3),1.6)
    write(ev,name,fade(peak(a,db),0.003,0.05),src)
for sid in (795468,464685,578788,536751):
    voice('Voice/Grunt','grunt_%s'%sid,fs(sid),F(sid),-5)
    voice('Gym/Effort','effort_%s'%sid,fs(sid),F(sid),-6)
for sid in (416838,416839,90164,547209,257709,719053):
    voice('Voice/Pain','pain_%s'%sid,fs(sid),F(sid),-3)
for sid in (442288,256603):
    for j,p in enumerate(splits(fs(sid),0.18,-24,0.2)[:4]):
        voice('Voice/Pain','pain_%s_%d'%(sid,j),p,F(sid),-3)
for sid in (547344,339162,222501):
    voice('Voice/PainF','pain_f_%s'%sid,fs(sid),F(sid),-3)
for sid in (219719,203594,457961):
    voice('Voice/Scream','scream_%s'%sid,fs(sid),F(sid),-2)
for sid in (235592,400183,219856,261419):
    voice('Voice/ScreamF','scream_f_%s'%sid,fs(sid),F(sid),-2)
write('Voice/Panic','crowd_panic_459101',rms(fade(seg(fs(459101,True),0,12),0.05,1.0),-16),F(459101),stereo=True)
voice('Voice/Laugh','laugh_529818',fs(529818),F(529818),-5)
for sid in (433921,402395):
    voice('Voice/LaughF','laugh_f_%s'%sid,fs(sid),F(sid),-5)
for g in ('M','F'):
    for kind in ('Insult','Flee','Chatter','Victim','Hey'):
        for fn in ttsl(kind+g):
            voice('Voice/'+kind+('F' if g=='F' else ''),os.path.basename(fn)[:-4].lower(),ttsa(fn),T(fn),-3 if kind!='Chatter' else -6,shout=kind!='Chatter')
voice('Voice/FleeF','omg_241482',fs(241482),F(241482),-3)
for sid in (345431,476542):
    voice('Voice/Hey','hey_%s'%sid,fs(sid),F(sid),-4)
for fn in ttsl('Jacker'):
    voice('Voice/Jacker',os.path.basename(fn)[:-4].lower(),ttsa(fn),T(fn),-3,shout=True)

# ---------------- police ----------------
for sid in (159753,395400):
    a=fs(sid); a=seg(a,1.0,min(len(a)/SR-1.0,16.0))
    write('Police/Siren','siren_%s'%sid,rms(loop(a,0.5),-12),F(sid))
for fn in ttsl('Dispatch'):
    write('Police/Dispatch',os.path.basename(fn)[:-4].lower(),peak(radio(trim(ttsa(fn))),-6),T(fn))
write('Police/Dispatch','dispatch_752406',peak(radio(trim(fs(752406))),-6),F(752406))
for sid in (536801,648463,524205,825989,732209):
    write('Police/Radio','radio_%s'%sid,fade(peak(trim(fs(sid)),-8)),F(sid))
for nm in ('war_call_for_backup','war_get_down','war_look_out'):
    write('Police/Radio','vo_'+nm,peak(radio(trim(kn('voiceover-pack/Male/%s.ogg'%nm))),-7),KEN['voice'])
for fn in ttsl('Megaphone'):
    write('Police/Megaphone',os.path.basename(fn)[:-4].lower(),peak(megaphone(trim(ttsa(fn))),-3),T(fn))
write('Police/Megaphone','surrounded_165341',peak(megaphone(trim(fs(165341))),-3),F(165341))
write('Police/Heli','heli_187678',rms(loop(fs(187678),0.3),-14),F(187678))

# ---------------- beds (stereo) ----------------
def bed(ev,name,sid,t0,t1,db=-20):
    a=fs(sid,True); a=seg(a,t0,min(t1,len(a)/SR))
    if a.shape[1]==1: a=np.repeat(a,2,1)
    write(ev,name,rms(loop(a,1.5),db),F(sid),stereo=True,q=4)
bed('Ambience/Downtown','downtown_traffic',512142,0,45)
bed('Ambience/Downtown','downtown_square',240233,10,55)
bed('Ambience/DowntownNight','downtown_night',237329,0,50)
bed('Ambience/Suburb','suburb_birds',195437,0,33)
bed('Ambience/Crickets','crickets',175020,0,45)
bed('Ambience/Beach','surf',531015,0,50,-18)
bed('Ambience/Beach','surf_close',530699,0,21,-18)
bed('Ambience/Wind','wind_rolling',210220,0,30,-22)
bed('Ambience/Wind','wind_open',697217,0,40,-22)
bed('Ambience/Walla','street_crowd',451734,0,44)
bed('Ambience/Walla','street_people',557197,0,35)
bed('Weather/Rain','rain_heavy',507902,0,45,-16)
bed('Weather/RainLight','rain_light',167034,0,26,-20)
bed('Weather/RainLight','rain_slow',177479,0,40,-20)
bed('Water/Underwater','underwater',179927,0,28,-20)
for sid in (166703,510917):
    for j,p in enumerate(splits(fs(sid),0.25,-24,0.3)[:4]):
        write('Ambience/Gulls','gull_%s_%d'%(sid,j),fade(peak(p,-6),0.01,0.1),F(sid))
for j,p in enumerate(splits(fs(182503),0.3,-22,0.4)[:6]):
    write('Ambience/Birds','bird_%d'%j,fade(peak(p,-8),0.01,0.1),F(182503))
# thunder: sharp cracks for near strikes, rolling rumbles for far ones
for sid in (475094,193170,347853):
    write('Weather/ThunderNear','thunder_near_%s'%sid,fade(peak(trim(fs(sid,True)),-1),0.002,0.8),F(sid),stereo=True)
for sid in (414050,712017,581124):
    a=filt(trim(fs(sid,True)),'lowpass',1800)
    write('Weather/ThunderFar','thunder_far_%s'%sid,fade(peak(a,-3),0.05,1.0),F(sid),stereo=True)

# ---------------- water, gym, intimate, ui ----------------
for sid in (398032,212143):
    write('Water/Splash','splash_%s'%sid,fade(peak(trim(fs(sid)),-3)),F(sid))
for sid in (442773,9508):
    write('Water/SplashBig','splash_big_%s'%sid,fade(peak(trim(fs(sid)),-1)),F(sid))
for sid in (379334,530158):
    for j,p in enumerate(splits(fs(sid),0.2,-22,0.3)[:4]):
        write('Water/Swim','stroke_%s_%d'%(sid,j),fade(peak(p,-6),0.01,0.08),F(sid))
for sid in (539823,):
    write('Water/Underwater','bubbles_%s'%sid,rms(loop(fs(sid),0.3),-22),F(sid))
for ev,ids in (('Gym/Weights',(197899,766862)),('Gym/Rack',(766863,197902)),('Gym/Bag',(766865,))):
    for sid in ids:
        write(ev,ev.split('/')[1].lower()+'_%s'%sid,fade(peak(trim(fs(sid)),-4)),F(sid))
write('Gym/Treadmill','treadmill_243654',rms(loop(seg(fs(243654),1,18),0.4),-20),F(243654))
for fn in ttsl('GymLine'):
    voice('Gym/Line',os.path.basename(fn)[:-4].lower(),ttsa(fn),T(fn),-5,shout=True)
# intimate: everything is heard through a closed door or car body: muffled, low, never graphic
for sid in (444389,389677,655947):
    write('Intimate/Creak','creak_%s'%sid,fade(peak(muffle(trim(fs(sid)),1800),-10)),F(sid))
for sid in (508279,389677):
    a=muffle(trim(fs(sid)),700)
    write('Intimate/Rock','rock_%s'%sid,rms(loop(a,0.3),-24),F(sid))
for sid in (179303,430594,419020,344209):
    write('Intimate/Kiss','kiss_%s'%sid,fade(peak(muffle(trim(fs(sid)),2500),-12)),F(sid))
for sid in (377742,635014,397673,433921):
    write('Intimate/Giggle','giggle_%s'%sid,fade(peak(muffle(trim(fs(sid)),1600),-10)),F(sid))
for fn in ttsl('IntimateLine'):
    write('Intimate/Line',os.path.basename(fn)[:-4].lower(),fade(peak(muffle(trim(ttsa(fn)),1300),-10)),T(fn))
write('Intimate/Murmur','murmur_260124',rms(loop(muffle(fs(260124),700),0.5),-30),F(260124))
ui={'UI/Click':['interface-sounds/Audio/click_001.ogg','interface-sounds/Audio/select_001.ogg','interface-sounds/Audio/select_002.ogg'],'UI/Confirm':['interface-sounds/Audio/confirmation_00%d.ogg'%i for i in (1,2)],
    'UI/Back':['interface-sounds/Audio/back_00%d.ogg'%i for i in (1,2)],'UI/Error':['interface-sounds/Audio/error_00%d.ogg'%i for i in (4,6)],
    'UI/Cheat':['interface-sounds/Audio/confirmation_004.ogg'],'UI/Pickup':['rpg-audio/Audio/handleCoins.ogg','rpg-audio/Audio/handleCoins2.ogg'],
    'UI/Passed':['voiceover-pack/Male/mission_completed.ogg'],'UI/Save':['interface-sounds/Audio/confirmation_003.ogg']}
for ev,files in ui.items():
    for f in files:
        src=KEN['voice'] if 'voiceover' in f else KEN['rpg'] if 'rpg' in f else KEN['interface']
        write(ev,os.path.basename(f)[:-4],fade(peak(kn(f),-6 if ev!='UI/Passed' else -3)),src)
json.dump(credits,open('out/credits.json','w'),indent=0)
print('files',len(credits))

# --- sex appeal reactions (added for GR-10; run tts_body.py first) ---
for kind in ('ComplimentF','DissF','AcceptF','RefuseF','PrivateF'):
    for fn in ttsl(kind):
        voice('Voice/'+kind,os.path.basename(fn)[:-4].lower(),ttsa(fn),T(fn),-6 if kind in ('ComplimentF','PrivateF','AcceptF') else -4)

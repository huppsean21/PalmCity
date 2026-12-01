import soundfile as sf, os, json
from kokoro_onnx import Kokoro
k=Kokoro('kokoro/kokoro-v1.0.onnx','kokoro/voices-v1.0.bin')
L={
 'InsultM':[("am_michael","Hey! Watch where you're going, asshole!"),("am_fenrir","Get the hell outta here!"),("am_adam","What the fuck is your problem, man?"),("am_puck","Back off, man! Back off!"),("am_echo","You crazy son of a bitch!"),("am_michael","Hey buddy, you wanna die?")],
 'InsultF':[("af_nicole","Learn to drive, dumbass!"),("af_sarah","Screw you, jerk!"),("af_bella","Are you out of your damn mind?"),("af_heart","Watch it, creep!"),("af_nicole","Oh, hell no. Back off!")],
 'FleeM':[("am_michael","Somebody call the cops!"),("am_fenrir","He's got a gun!"),("am_adam","Don't shoot! Don't shoot!"),("am_puck","Run! Everybody run!")],
 'FleeF':[("af_bella","Oh my God! Run!"),("af_sarah","Help! Somebody help me!"),("af_nicole","Get away from me!"),("af_heart","Somebody call nine one one!")],
 'ChatterM':[("am_michael","Man, this city never sleeps."),("am_adam","I need a drink."),("am_puck","Yeah, I hear you."),("am_echo","Traffic's a nightmare today."),("am_fenrir","You see the game last night?")],
 'ChatterF':[("af_heart","Did you see that?"),("af_sarah","Whatever, man."),("af_nicole","Nice day for the beach."),("af_bella","Hey, how you doing?"),("af_heart","I am so done with this week.")],
 'VictimM':[("am_fenrir","Hey! That's my car!"),("am_michael","Thief! Somebody stop him!"),("am_adam","Are you kidding me?"),("am_echo","Hey! Get your hands off my car!")],
 'VictimF':[("af_sarah","Get outta my car!"),("af_bella","Not my ride! Come on!"),("af_nicole","My car! Somebody stop him!")],
 'HeyM':[("am_michael","Hey!"),("am_adam","Watch it!"),("am_puck","Excuse you!")],
 'HeyF':[("af_sarah","Hey!"),("af_bella","Excuse me!"),("af_nicole","Watch it!")],
 'Jacker':[("am_onyx","Out of the car! Now!"),("am_onyx","Move it!"),("am_onyx","Get out!"),("am_onyx","Thanks for the ride, chump.")],
 'Dispatch':[("af_kore","All units, suspect heading north on Coral Drive."),("am_eric","We have a grand theft auto in progress."),("af_kore","Shots fired. Requesting backup."),("am_eric","Suspect is in a stolen vehicle. Proceed with caution."),("af_kore","Unit twelve, respond to a disturbance downtown."),("am_eric","Copy that, en route.")],
 'Megaphone':[("am_eric","Pull over! Now!"),("am_eric","Stop the vehicle!"),("am_eric","This is the Palm City Police. Get on the ground!")],
 'IntimateLine':[("af_bella","Come here, you."),("am_michael","Mmm, I missed you."),("af_heart","Oh, you're bad."),("af_nicole","Hey, not so fast."),("am_adam","You look amazing tonight."),("af_bella","Shh, somebody'll hear us.")],
 'GymLine':[("am_michael","Come on, one more!"),("am_fenrir","Feel the burn!")],
}
os.makedirs('tts_out',exist_ok=True); meta={}
for bank,items in L.items():
  for i,(v,t) in enumerate(items):
    speed=1.12 if bank.startswith(('Insult','Flee','Victim','Jacker','Megaphone','Hey')) else 1.0
    a,sr=k.create(t,voice=v,speed=speed,lang='en-us')
    fn='tts_out/%s_%d.wav'%(bank,i); sf.write(fn,a,sr); meta[fn]=dict(bank=bank,voice=v,text=t)
    print(fn,v,t)
json.dump(meta,open('tts_out/meta.json','w'),indent=1)

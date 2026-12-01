# Voice lines for sex appeal reactions (women on the street) - Kokoro-82M, Apache-2.0
import soundfile as sf, os, json
from kokoro_onnx import Kokoro
k=Kokoro('kokoro/kokoro-v1.0.onnx','kokoro/voices-v1.0.bin')
L={
 'ComplimentF':[("af_bella","Well, hello there, handsome."),("af_heart","Mmm. Looking good."),("af_nicole","Somebody's been working out."),("af_sarah","Nice ride, baby."),("af_bella","Call me sometime, okay?")],
 'DissF':[("af_sarah","Ew. Keep walking."),("af_nicole","Not in a million years."),("af_heart","Maybe lay off the burgers, huh?"),("af_bella","Don't even think about it.")],
 'AcceptF':[("af_bella","Okay, you're kinda cute."),("af_heart","Sure, why not?"),("af_nicole","Come here, you."),("af_sarah","Mmm, I like you.")],
 'RefuseF':[("af_sarah","In your dreams."),("af_nicole","Uh, no thanks."),("af_heart","I don't think so, honey."),("af_bella","Try the gym first.")],
 'PrivateF':[("af_bella","Wanna go somewhere private?"),("af_heart","Your car or mine?"),("af_nicole","Let's get out of here.")],
}
meta=json.load(open('tts_out/meta.json'))
for bank,items in L.items():
  for i,(v,t) in enumerate(items):
    a,sr=k.create(t,voice=v,speed=1.0,lang='en-us')
    fn='tts_out/%s_%d.wav'%(bank,i); sf.write(fn,a,sr); meta[fn]=dict(bank=bank,voice=v,text=t)
    print(fn,v,t)
json.dump(meta,open('tts_out/meta.json','w'),indent=1)

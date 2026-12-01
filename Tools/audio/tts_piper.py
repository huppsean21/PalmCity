#!/usr/bin/env python3
"""Generate Palm City pedestrian voice lines with Piper TTS (MIT).

Only commercially safe voices are used:
  kristin, ljspeech, norman  — trained from scratch on public-domain data
  john                       — public-domain LibriVox, finetuned from kristin
  bryce                      — public-domain, the speaker's own voice
Ryan, hfc_female (CC BY-NC-SA), lessac (research-only licence), and models
finetuned from those, are not used. Accents are not faked by pitching a
mismatched voice.
"""
import json, os, subprocess, uuid
from pathlib import Path

ROOT = Path('/workspace/palmcity-people')
PIPER = ROOT / 'piper' / 'piper'
VOICE_DIR = ROOT / 'voices' / 'en' / 'en_US'
OUT = ROOT / 'tts_out'
WAV = OUT / 'wav'
OGG = OUT / 'Voice'

VOICES = {
    'kristin': VOICE_DIR / 'kristin/medium/en_US-kristin-medium.onnx',
    'ljspeech': VOICE_DIR / 'ljspeech/medium/en_US-ljspeech-medium.onnx',
    'norman': VOICE_DIR / 'norman/medium/en_US-norman-medium.onnx',
    'john': VOICE_DIR / 'john/medium/en_US-john-medium.onnx',
    'bryce': VOICE_DIR / 'bryce/medium/en_US-bryce-medium.onnx',
}

# length_scale: <1 faster (anger, panic), >1 slower (elderly, calm)
# Banks map to Resources/Audio/Voice/<Bank>/
# F suffix = women's banks already used by the game.
LINES = {
    # --- expand everyday street talk ---
    'Chatter': [
        ('john', 1.0, "Man, this city never sleeps."),
        ('bryce', 1.0, "I need a drink."),
        ('norman', 1.05, "Traffic's a nightmare today."),
        ('john', 1.0, "You see the game last night?"),
        ('bryce', 1.0, "It's hotter than hell out here."),
        ('norman', 1.08, "Another day, another dollar."),
        ('john', 1.0, "I swear the buses never come."),
        ('bryce', 0.98, "Yeah, I hear you."),
    ],
    'ChatterF': [
        ('kristin', 1.0, "Did you see that?"),
        ('ljspeech', 1.0, "Nice day for the beach."),
        ('kristin', 1.0, "I am so done with this week."),
        ('ljspeech', 1.0, "Hey, how you doing?"),
        ('kristin', 0.98, "Whatever, man."),
        ('ljspeech', 1.0, "I could go for a coffee right now."),
        ('kristin', 1.0, "This humidity is killing me."),
        ('ljspeech', 1.02, "Cute shoes. Where'd you get those?"),
    ],
    'Hey': [
        ('bryce', 0.92, "Hey!"),
        ('john', 0.92, "Watch it!"),
        ('norman', 0.95, "Excuse you!"),
        ('bryce', 0.9, "Hey, I'm walking here!"),
        ('john', 0.92, "Easy, pal."),
        ('norman', 0.95, "Look where you're going!"),
    ],
    'HeyF': [
        ('kristin', 0.92, "Hey!"),
        ('ljspeech', 0.92, "Excuse me!"),
        ('kristin', 0.9, "Watch it!"),
        ('ljspeech', 0.92, "Hey, personal space!"),
        ('kristin', 0.95, "Do you mind?"),
        ('ljspeech', 0.9, "Ow! Hello?"),
    ],
    'Bump': [
        ('bryce', 0.92, "The hell was that?"),
        ('john', 0.92, "You bumped me, dipshit."),
        ('norman', 0.95, "Watch where you're going, son."),
        ('bryce', 0.9, "You trying to start something?"),
        ('john', 0.92, "Say excuse me, asshole."),
        ('norman', 0.98, "Well I never. Some people."),
    ],
    'BumpF': [
        ('kristin', 0.9, "Hey! You hit me!"),
        ('ljspeech', 0.92, "Rude! Watch it!"),
        ('kristin', 0.9, "What is your problem?"),
        ('ljspeech', 0.92, "You did not just bump into me."),
        ('kristin', 0.95, "Hands off, jerk."),
        ('ljspeech', 0.92, "Excuse you!"),
    ],
    'Insult': [
        ('bryce', 0.88, "Hey! Watch where you're going, asshole!"),
        ('john', 0.88, "Get the hell outta here!"),
        ('norman', 0.92, "What the hell is your problem, man?"),
        ('bryce', 0.88, "Back off, man! Back off!"),
        ('john', 0.9, "You crazy son of a bitch!"),
        ('bryce', 0.86, "Hey buddy, you wanna die?"),
        ('john', 0.88, "Keep walking before I drop you."),
        ('norman', 0.92, "I've had just about enough of you."),
    ],
    'InsultF': [
        ('kristin', 0.88, "Learn to drive, dumbass!"),
        ('ljspeech', 0.88, "Screw you, jerk!"),
        ('kristin', 0.9, "Are you out of your damn mind?"),
        ('ljspeech', 0.9, "Watch it, creep!"),
        ('kristin', 0.86, "Oh, hell no. Back off!"),
        ('ljspeech', 0.88, "Don't you dare touch me again!"),
        ('kristin', 0.88, "Who the hell do you think you are?"),
        ('ljspeech', 0.9, "Get out of my face!"),
    ],
    'Flee': [
        ('john', 0.86, "Somebody call the cops!"),
        ('bryce', 0.84, "He's got a gun!"),
        ('norman', 0.88, "Don't shoot! Don't shoot!"),
        ('john', 0.84, "Run! Everybody run!"),
        ('bryce', 0.86, "Holy shit, get down!"),
        ('norman', 0.88, "I'm getting out of here!"),
        ('john', 0.84, "Go, go, go!"),
        ('bryce', 0.86, "This is insane! Run!"),
    ],
    'FleeF': [
        ('kristin', 0.84, "Oh my God! Run!"),
        ('ljspeech', 0.84, "Help! Somebody help me!"),
        ('kristin', 0.86, "Get away from me!"),
        ('ljspeech', 0.86, "Somebody call nine one one!"),
        ('kristin', 0.84, "He's crazy! Run!"),
        ('ljspeech', 0.84, "Please, don't hurt me!"),
        ('kristin', 0.86, "I'm out of here!"),
        ('ljspeech', 0.84, "Oh God, oh God, go!"),
    ],
    'CallCops': [
        ('john', 0.95, "Yeah, I need the police, right now."),
        ('norman', 1.0, "There's a maniac on this street. Send a unit."),
        ('bryce', 0.95, "Get me the cops. This guy just lost it."),
        ('john', 0.95, "Palm City Police? Yeah, I got a problem here."),
        ('norman', 1.0, "I'm reporting a disturbance. Hurry up."),
        ('bryce', 0.95, "Somebody better send a squad car."),
    ],
    'CallCopsF': [
        ('kristin', 0.95, "I need the police, this guy is out of control!"),
        ('ljspeech', 0.95, "Yes, I want to report a crazy man on the street."),
        ('kristin', 0.95, "Send a cop, now!"),
        ('ljspeech', 1.0, "Can I get an officer over here, please?"),
        ('kristin', 0.95, "I'm calling the cops on you!"),
        ('ljspeech', 0.95, "Hello, police? It's an emergency."),
    ],
    'NearMiss': [
        ('bryce', 0.86, "Hey! You almost ran me over, asshole!"),
        ('john', 0.86, "Learn to drive, you maniac!"),
        ('norman', 0.9, "Slow down, you idiot!"),
        ('bryce', 0.86, "Watch the damn road!"),
        ('john', 0.88, "You trying to kill somebody?"),
        ('norman', 0.9, "This isn't a racetrack!"),
    ],
    'NearMissF': [
        ('kristin', 0.86, "Hey! You almost hit me!"),
        ('ljspeech', 0.86, "Learn to drive, dumbass!"),
        ('kristin', 0.88, "What are you, drunk?"),
        ('ljspeech', 0.86, "Slow the hell down!"),
        ('kristin', 0.86, "You almost killed me, you jerk!"),
        ('ljspeech', 0.88, "Get off the sidewalk, idiot!"),
    ],
    'Victim': [
        ('john', 0.88, "Hey! That's my car!"),
        ('bryce', 0.88, "Thief! Somebody stop him!"),
        ('norman', 0.92, "Are you kidding me?"),
        ('john', 0.88, "Hey! Get your hands off my car!"),
        ('bryce', 0.86, "That's my ride, you bastard!"),
        ('norman', 0.92, "I don't believe this! Help!"),
        ('john', 0.88, "Come back here, you son of a bitch!"),
        ('bryce', 0.88, "He stole my damn car!"),
    ],
    'VictimF': [
        ('kristin', 0.88, "Get outta my car!"),
        ('ljspeech', 0.88, "Not my ride! Come on!"),
        ('kristin', 0.86, "My car! Somebody stop him!"),
        ('ljspeech', 0.88, "That's mine, you asshole!"),
        ('kristin', 0.88, "I cannot believe you just did that!"),
        ('ljspeech', 0.86, "Help! He took my car!"),
    ],
    'Jacker': [
        ('bryce', 0.86, "Out of the car! Now!"),
        ('john', 0.86, "Move it!"),
        ('bryce', 0.84, "Get out!"),
        ('john', 0.9, "Thanks for the ride, chump."),
        ('bryce', 0.86, "Keys. Now. Don't be a hero."),
        ('john', 0.86, "End of the road, pal. Out!"),
    ],
    'Cop': [
        ('norman', 0.95, "Palm City Police. Hold it right there."),
        ('john', 0.95, "Step aside, sir."),
        ('norman', 0.95, "Keep your hands where I can see them."),
        ('john', 0.92, "Don't move. I said don't move."),
        ('norman', 0.95, "You're coming with me."),
        ('john', 0.92, "On the ground. Now."),
        ('norman', 0.95, "Let me see some I.D."),
        ('john', 0.95, "This is the police. Break it up."),
    ],
    'Gang': [
        ('bryce', 0.9, "This is our block, fool."),
        ('john', 0.9, "You lost? Yeah, you look lost."),
        ('bryce', 0.88, "Keep walking. This ain't a tour."),
        ('john', 0.9, "We run this street. Remember that."),
        ('bryce', 0.88, "You staring at me? Keep your eyes to yourself."),
        ('john', 0.9, "Wrong corner, pal."),
        ('bryce', 0.86, "You want a problem? I can make one."),
        ('john', 0.88, "Get off our turf before you get dropped."),
    ],
    'GangF': [
        ('kristin', 0.9, "This is our block. Keep moving."),
        ('ljspeech', 0.9, "You lost, sweetheart?"),
        ('kristin', 0.88, "Don't stare. It isn't polite."),
        ('ljspeech', 0.9, "Wrong street for you."),
        ('kristin', 0.88, "We don't do tourists on this corner."),
        ('ljspeech', 0.88, "You looking for a fight? Because you'll find one."),
    ],
    # Territorial / prejudiced: turf, looks, status. NO real-world racial or ethnic slurs.
    'Turf': [
        ('bryce', 0.9, "You don't belong on this block."),
        ('john', 0.9, "Get the hell off our turf."),
        ('norman', 0.98, "This is a quiet street. We like it that way."),
        ('bryce', 0.88, "This ain't your side of town, asshole."),
        ('john', 0.9, "Take your fancy ass back downtown."),
        ('norman', 1.0, "We don't want trouble hanging around here."),
        ('bryce', 0.9, "Nice shoes. Wrong street."),
        ('john', 0.88, "Go back to the strip, tourist."),
    ],
    'TurfF': [
        ('kristin', 0.92, "You don't belong here."),
        ('ljspeech', 0.95, "This is our neighborhood. Keep walking."),
        ('kristin', 0.9, "Take that attitude somewhere else."),
        ('ljspeech', 0.95, "We don't want suits on this block."),
        ('kristin', 0.9, "Wrong part of town for you, honey."),
        ('ljspeech', 0.92, "Go back downtown where you came from."),
        ('kristin', 0.9, "This ain't a welcome wagon."),
        ('ljspeech', 0.95, "People like you don't last on this street."),
    ],
    'Snub': [
        ('norman', 1.0, "God, look at this guy. Do you even have a job?"),
        ('john', 0.98, "This is a business district, not a playground."),
        ('norman', 1.02, "Some of us have work to do. Move along."),
        ('john', 0.98, "You look like you crawled out of an alley."),
        ('norman', 1.0, "I don't want your kind of trouble on this street."),
        ('john', 0.95, "Scram. You're lowering the property value."),
        ('norman', 1.0, "I'm calling the cops if you hang around."),
        ('john', 0.98, "Go wait tables somewhere else, pal."),
    ],
    'SnubF': [
        ('ljspeech', 1.0, "Ugh. This is a respectable street."),
        ('kristin', 0.98, "Do you even own a real shirt?"),
        ('ljspeech', 1.0, "Please don't loiter in front of the shops."),
        ('kristin', 0.95, "You look like trouble, and I don't need it."),
        ('ljspeech', 1.02, "I'm sure there's a better block for... whatever this is."),
        ('kristin', 0.98, "Move along. You're scaring the customers."),
        ('ljspeech', 1.0, "We have standards around here."),
        ('kristin', 0.95, "Don't even think about hanging around."),
    ],
    'Thug': [
        ('bryce', 0.88, "The fuck you looking at?"),
        ('john', 0.88, "You want a shove? Keep staring."),
        ('bryce', 0.86, "Say something. I dare you."),
        ('john', 0.88, "Pretty boy thinks he's tough."),
        ('bryce', 0.86, "I'll knock your teeth out."),
        ('john', 0.88, "Step up or shut up."),
        ('bryce', 0.9, "You picked the wrong day, asshole."),
        ('john', 0.88, "Come on then. Let's go."),
    ],
    'ThugF': [
        ('kristin', 0.88, "The hell are you looking at?"),
        ('ljspeech', 0.9, "Keep staring and see what happens."),
        ('kristin', 0.86, "You want a problem? I got one."),
        ('ljspeech', 0.88, "Don't test me, pretty boy."),
        ('kristin', 0.88, "I'll wipe that look off your face."),
        ('ljspeech', 0.9, "Walk away, before this gets ugly."),
    ],
    'Point': [
        ('john', 0.95, "That's the guy. Right there."),
        ('bryce', 0.95, "Yo, check him out."),
        ('norman', 1.0, "Would you look at that."),
        ('john', 0.95, "Hey, it's him again."),
        ('bryce', 0.92, "Get a load of this clown."),
        ('norman', 1.0, "There he is. That's the one."),
    ],
    'PointF': [
        ('kristin', 0.95, "That's him. That's the guy."),
        ('ljspeech', 0.98, "Oh my God, look at him."),
        ('kristin', 0.95, "There he is. Don't be obvious."),
        ('ljspeech', 0.95, "Is that the one you were talking about?"),
        ('kristin', 0.92, "Wow. Just... wow."),
        ('ljspeech', 0.98, "Girl, look. Over there."),
    ],
    'Compliment': [
        ('john', 1.0, "Looking sharp, man."),
        ('bryce', 0.98, "Damn, you been working out?"),
        ('norman', 1.05, "You look well, son. Keep it up."),
        ('john', 1.0, "Nice ride."),
        ('bryce', 0.98, "Alright, I see you."),
        ('norman', 1.05, "That's a good look. Respectable."),
    ],
    'ComplimentF': [
        ('kristin', 1.0, "Well, hello there, handsome."),
        ('ljspeech', 1.0, "Mmm. Looking good."),
        ('kristin', 0.98, "Somebody's been working out."),
        ('ljspeech', 1.0, "Nice ride, baby."),
        ('kristin', 1.0, "Call me sometime, okay?"),
        ('ljspeech', 1.0, "You wear that well."),
        ('kristin', 0.98, "Damn. Okay, I see you."),
        ('ljspeech', 1.02, "Hi. I like your style."),
        ('kristin', 1.0, "You should come say hi more often."),
        ('ljspeech', 1.0, "Don't be a stranger, handsome."),
    ],
    'Diss': [
        ('bryce', 0.95, "You look like hell, man."),
        ('john', 0.98, "Maybe hit the gym, pal."),
        ('norman', 1.02, "You ought to take better care of yourself."),
        ('bryce', 0.95, "Damn, what happened to you?"),
        ('john', 0.98, "I'd keep walking if I were you."),
        ('norman', 1.02, "That's a shame. It really is."),
    ],
    'DissF': [
        ('kristin', 0.95, "Ew. Keep walking."),
        ('ljspeech', 1.0, "Not in a million years."),
        ('kristin', 0.98, "Maybe lay off the burgers, huh?"),
        ('ljspeech', 1.0, "Don't even think about it."),
        ('kristin', 0.95, "Yeah, no. Hard pass."),
        ('ljspeech', 0.98, "You might want to try a mirror first."),
        ('kristin', 0.95, "Not even if you paid me."),
        ('ljspeech', 1.0, "Keep it moving, buddy."),
    ],
    'AcceptF': [
        ('kristin', 1.0, "Okay, you're kinda cute."),
        ('ljspeech', 1.0, "Sure, why not?"),
        ('kristin', 0.98, "Come here, you."),
        ('ljspeech', 1.0, "Mmm, I like you."),
        ('kristin', 1.0, "Alright. You've got my attention."),
        ('ljspeech', 1.02, "I could make some time for you."),
        ('kristin', 0.98, "Don't get shy now."),
        ('ljspeech', 1.0, "Okay, handsome. I'm listening."),
    ],
    'RefuseF': [
        ('kristin', 1.0, "In your dreams."),
        ('ljspeech', 1.0, "Uh, no thanks."),
        ('kristin', 1.0, "I don't think so, honey."),
        ('ljspeech', 1.0, "Try the gym first."),
        ('kristin', 0.98, "Absolutely not."),
        ('ljspeech', 1.02, "I'm going to pretend you didn't say that."),
        ('kristin', 1.0, "Cute try. Still no."),
        ('ljspeech', 1.0, "Not today. Not ever."),
    ],
    'PrivateF': [
        ('kristin', 1.0, "Wanna go somewhere quieter?"),
        ('ljspeech', 1.0, "Let's get out of here."),
        ('kristin', 0.98, "I know a place. Come on."),
        ('ljspeech', 1.0, "Walk me off this street."),
        ('kristin', 1.0, "Buy a girl a ride out of here?"),
        ('ljspeech', 1.02, "You, me, somewhere with a door."),
    ],
    'FlirtyF': [
        ('kristin', 0.98, "You keep looking. I don't mind."),
        ('ljspeech', 1.0, "Buy me a drink and we can talk."),
        ('kristin', 0.98, "Careful. I bite."),
        ('ljspeech', 1.0, "Is that a smile for me?"),
        ('kristin', 1.0, "I like a man who takes care of himself."),
        ('ljspeech', 1.0, "Don't be shy. I don't bite. Much."),
        ('kristin', 0.98, "You gonna say something, or just stare?"),
        ('ljspeech', 1.02, "If you want my number, you have to ask."),
    ],
    'Nice': [
        ('john', 1.05, "Morning. You have a good one."),
        ('norman', 1.1, "Take care now."),
        ('bryce', 1.0, "Hey, how's it going?"),
        ('john', 1.05, "After you, pal."),
        ('norman', 1.1, "Nice day, isn't it?"),
        ('bryce', 1.0, "You need a hand, just say."),
    ],
    'NiceF': [
        ('ljspeech', 1.05, "Hi there. Cute day, huh?"),
        ('kristin', 1.02, "Hey, I like your energy."),
        ('ljspeech', 1.05, "You have a good one, okay?"),
        ('kristin', 1.0, "Need directions? I've got you."),
        ('ljspeech', 1.05, "Morning! Love that shirt."),
        ('kristin', 1.02, "Stay safe out there."),
    ],
    'AttitudeF': [
        ('kristin', 0.95, "And what?"),
        ('ljspeech', 0.98, "Can I help you, or are you just lost?"),
        ('kristin', 0.95, "Boy, please."),
        ('ljspeech', 0.98, "Don't start. I'm not in the mood."),
        ('kristin', 0.92, "You must have me confused with somebody patient."),
        ('ljspeech', 0.95, "I said what I said."),
        ('kristin', 0.95, "Try that again. I dare you."),
        ('ljspeech', 0.98, "Not today."),
    ],
}

LICENSE = {
    'kristin': ('public domain (LibriVox, trained from scratch)', 'https://librivox.org', 'https://brycebeattie.com/files/tts/'),
    'ljspeech': ('public domain (LJ Speech, trained from scratch)', 'https://keithito.com/LJ-Speech-Dataset/', 'https://brycebeattie.com/files/tts/'),
    'norman': ('public domain (LibriVox, trained from scratch)', 'https://librivox.org', 'https://brycebeattie.com/files/tts/'),
    'john': ('public domain (LibriVox, finetuned from kristin)', 'https://librivox.org', 'https://brycebeattie.com/files/tts/'),
    'bryce': ("public domain (speaker's own recordings)", 'https://brycebeattie.com/files/tts/', 'https://brycebeattie.com/files/tts/'),
}

def synth(voice, text, length, wav_path):
    model = VOICES[voice]
    env = os.environ.copy()
    env['LD_LIBRARY_PATH'] = str(ROOT / 'piper') + ((':' + env['LD_LIBRARY_PATH']) if env.get('LD_LIBRARY_PATH') else '')
    p = subprocess.run(
        [str(PIPER), '--model', str(model), '--output_file', str(wav_path),
         '--length_scale', str(length)],
        input=text.encode(), env=env, stdout=subprocess.PIPE, stderr=subprocess.PIPE)
    if p.returncode != 0 or not wav_path.exists():
        raise RuntimeError(f'piper failed {voice}: {p.stderr.decode()[-400:]}')

def to_ogg(wav_path, ogg_path):
    # Short street reverb, slight presence, mono 44.1k Vorbis.
    af = "highpass=f=130,lowpass=f=7200,aecho=0.8:0.85:40:0.18,volume=1.38"
    p = subprocess.run(
        ['ffmpeg', '-y', '-v', 'error', '-i', str(wav_path),
         '-ac', '1', '-ar', '44100', '-af', af,
         '-c:a', 'libvorbis', '-q:a', '5', str(ogg_path)],
        stdout=subprocess.PIPE, stderr=subprocess.PIPE)
    if p.returncode != 0 or not ogg_path.exists():
        raise RuntimeError('ffmpeg failed: ' + p.stderr.decode()[-400:])

META_TEMPLATE = '''fileFormatVersion: 2
guid: {guid}
AudioImporter:
  externalObjects: {{}}
  serializedVersion: 8
  defaultSettings:
    serializedVersion: 2
    loadType: 0
    sampleRateSetting: 0
    sampleRateOverride: 44100
    compressionFormat: 1
    quality: 0.7
    conversionMode: 0
    preloadAudioData: 1
  platformSettingOverrides: {{}}
  forceToMono: 1
  normalize: 1
  loadInBackground: 0
  ambisonic: 0
  3D: 1
  userData: 
  assetBundleName: 
  assetBundleVariant: 
'''

FOLDER_META = '''fileFormatVersion: 2
guid: {guid}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
'''

def main():
    WAV.mkdir(parents=True, exist_ok=True)
    OGG.mkdir(parents=True, exist_ok=True)
    meta = []
    n = 0
    for bank, items in LINES.items():
        bdir = OGG / bank
        bdir.mkdir(parents=True, exist_ok=True)
        fmeta = bdir.with_suffix(bdir.suffix + '.meta') if False else Path(str(bdir) + '.meta')
        if not fmeta.exists():
            fmeta.write_text(FOLDER_META.format(guid=uuid.uuid4().hex))
        for i, (voice, length, text) in enumerate(items):
            stem = f'piper_{voice}_{i}'
            wav = WAV / f'{bank}_{stem}.wav'
            ogg = bdir / f'{stem}.ogg'
            print(f'{bank}/{stem}: {voice}: {text}', flush=True)
            synth(voice, text, length, wav)
            to_ogg(wav, ogg)
            (Path(str(ogg) + '.meta')).write_text(META_TEMPLATE.format(guid=uuid.uuid4().hex))
            lic, url, train = LICENSE[voice]
            meta.append({
                'bank': f'Voice/{bank}', 'file': f'{stem}.ogg', 'voice': voice,
                'text': text, 'length_scale': length, 'license': lic, 'url': url, 'training': train,
            })
            n += 1
    (OUT / 'meta.json').write_text(json.dumps(meta, indent=2))
    print(f'DONE lines={n} banks={len(LINES)}')

if __name__ == '__main__':
    main()

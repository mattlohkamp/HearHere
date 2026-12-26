# Writes sound files in every supported format to ./au. Usage: make_audio_fixtures.py <path to ffmpeg>
# Each holds 10 s of tone, 441 Hz on the left and 882 Hz on the right, at half of full level. "mono" files hold 441 Hz.
# "long" files run 10 minutes. Files starting with "bad" are damaged.
import os, random, struct, subprocess, sys
from concurrent.futures import ThreadPoolExecutor
os.makedirs('au', exist_ok=True)
def make(job):
    name, args, secs = job
    mono = 'mono' in name
    src = 'aevalsrc=0.5*sin(2*PI*441*t)%s:s=44100:d=%d' % ('' if mono else '|0.5*sin(2*PI*882*t)', secs)
    r = subprocess.run([sys.argv[1], '-v', 'error', '-y', '-f', 'lavfi', '-i', src] + args.split() + ['au/' + name], capture_output=True, text=True)
    return name + ': ' + r.stderr.strip() if r.returncode else None
jobs = [(n, a, 10) for n, a in [
    ('cbr.mp3', '-b:a 192k'), ('mono.mp3', '-b:a 96k'), ('vbr_noheader.mp3', '-q:a 4 -write_xing 0'),
    ('name # %20 & \u00e9\u97f3.mp3', '-b:a 192k'),
    ('aac.m4a', '-c:a aac -b:a 192k'), ('alac16.m4a', '-c:a alac'), ('alac24.m4a', '-c:a alac -sample_fmt s32p'), ('adts.aac', '-b:a 192k'),
    ('f16.flac', '-sample_fmt s16'), ('f24.flac', '-sample_fmt s32'), ('mono.flac', ''), ('f96k.flac', '-ar 96000'),
    ('v2.wma', '-c:a wmav2 -b:a 192k'),
    ('vorbis.mka', '-c:a libvorbis -q:a 6'), ('opus.mka', '-c:a libopus -b:a 192k'), ('flac.mka', '-c:a flac'), ('aac.mka', '-c:a aac -b:a 192k'), ('mp3.mka', '-c:a libmp3lame -b:a 192k'),
    ('vorbis.ogg', '-c:a libvorbis -q:a 6'), ('mono.ogg', '-c:a libvorbis -q:a 6'), ('vorbis.oga', '-c:a libvorbis -q:a 6'), ('opus.ogg', '-c:a libopus -b:a 192k'),
    ('flac.oga', '-c:a flac'), ('mono_22k.ogg', '-ar 22050 -c:a libvorbis -q:a 6'), ('opus.opus', '-c:a libopus -b:a 192k'), ('mono.opus', '-c:a libopus -b:a 96k'),
    ('s8.aiff', '-c:a pcm_s8'), ('s16.aiff', '-c:a pcm_s16be'), ('s24.aif', '-c:a pcm_s24be'), ('s32.aiff', '-c:a pcm_s32be'),
    ('f32.aifc', '-c:a pcm_f32be -f aiff'), ('sowt.aifc', '-c:a pcm_s16le -f aiff'), ('mono.aiff', ''), ('s16.wav', ''), ('f32.wav', '-c:a pcm_f32le')]]
jobs += [('long.mp3', '-b:a 128k', 600), ('long.ogg', '-c:a libvorbis -q:a 4', 600), ('long.opus', '-c:a libopus -b:a 128k', 600), ('long_noheader.mp3', '-q:a 9 -write_xing 0', 600)]
with ThreadPoolExecutor(6) as pool:
    for e in pool.map(make, jobs):
        if e: print(e)
# AIFF with a root note of 57, 25 cents flat, and a loop over frames 1000 to 1999
def aiff(name, mode, frames=4410):
    ch = lambda i, d: i + struct.pack('>I', len(d)) + d + b'\0' * (len(d) & 1)
    mk = lambda i, p, n: struct.pack('>HIB', i, p, len(n)) + n + b'\0' * (1 - len(n) % 2)
    d = b'AIFF' + ch(b'COMM', struct.pack('>hIhHQ', 1, frames, 16, 16383 + 15, 44100 << 48))
    d += ch(b'MARK', struct.pack('>H', 2) + mk(1, 1000, b'start') + mk(2, 2000, b'the end!'))
    d += ch(b'INST', struct.pack('>BbBBBBhhHHhHH', 57, 25, 0, 127, 1, 127, 0, mode, 1, 2, 0, 0, 0))
    d += ch(b'SSND', bytes(8) + struct.pack('>%dh' % frames, *([1000] * frames)))
    open('au/' + name, 'wb').write(b'FORM' + struct.pack('>I', len(d)) + d)
aiff('loop_forward.aiff', 1); aiff('loop_pingpong.aiff', 2)
random.seed(1)
for n in ('cbr.mp3', 'aac.m4a', 'f16.flac', 'v2.wma', 'vorbis.mka', 'vorbis.ogg', 'opus.opus', 's16.aiff'):
    good = open('au/' + n, 'rb').read(); ext = n[n.index('.'):]
    save = lambda k, b: open('au/bad_%s%s' % (k, ext), 'wb').write(b)
    save('empty', b''); save('junk', b'x' * 5000); save('cut', good[:len(good) // 2]); save('stub', good[:60])
    b = bytearray(good)
    for _ in range(200): b[random.randrange(len(b))] = random.randrange(256)
    save('flipped', b)

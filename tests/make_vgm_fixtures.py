# Writes small Master System (SN76489) VGMs to ./tv: one that loops, its gzipped twin, junk, a long one, and
# 60 damaged files that crash or hang libvgm in places. The last group is why rendering is a separate process.
import struct, gzip, random, os
os.makedirs('tv', exist_ok=True)
def vgm(cmds, total, loopoff, loops):
    h = bytearray(0x40); h[0:4] = b'Vgm '; d = cmds + b'\x66'
    struct.pack_into('<I', h, 8, 0x150); struct.pack_into('<I', h, 4, 0x40 + len(d) - 4)
    struct.pack_into('<I', h, 0xc, 3579545); struct.pack_into('<I', h, 0x18, total); struct.pack_into('<I', h, 0x34, 0xc)
    if loops: struct.pack_into('<I', h, 0x1c, 0x40 + loopoff - 0x1c); struct.pack_into('<I', h, 0x20, loops)
    struct.pack_into('<HBB', h, 0x28, 9, 16, 0); return bytes(h) + d
w = lambda b: b'\x50' + bytes([b])
wait = lambda n: b'\x61' + struct.pack('<H', n)
tone = lambda n: w(0x80 | n & 15) + w(n >> 4)
c = b''.join(w(x) for x in (0x9f, 0xbf, 0xdf, 0xff)) + tone(508) + w(0x90) + wait(44100)
lo = len(c); c += tone(254) + wait(44100) + tone(170) + wait(44100)
v = vgm(c, 132300, lo, 88200)                       # 220 Hz, then 440 and 660 Hz looping
save = lambda n, b: open('tv/' + n, 'wb').write(b)
save('loop.vgm', v); save('gz.vgz', gzip.compress(v)); save('junk.vgm', bytes(500))
save('long.vgm', vgm(b''.join(tone(200 + i % 300) + wait(60000) for i in range(200)), 12000000, 0, 0))
o = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'fixtures', 'accept.vgm'), 'rb').read()
save('accept.vgm', o); random.seed(1)
for i in range(60):
    b = bytearray(random.choice([o, v]))
    for _ in range(random.randint(1, 8)): b[random.randrange(4, len(b))] = random.randrange(256)
    if i % 3 == 0: b = b[:random.randrange(20, len(b))]
    save('fz%02d.vgm' % i, b)

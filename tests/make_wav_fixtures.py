import struct,numpy as np,os
os.makedirs('fx',exist_ok=True)
t=np.arange(4410);x=.5*np.sin(2*np.pi*441*t/44100)
def w(n,raw,tag,bits,ch=1,smpl=None,ext=False,acid=None):
    al=bits//8*ch;f=struct.pack('<HHIIHH',0xFFFE if ext else tag,ch,44100,44100*al,al,bits)
    if ext:f+=struct.pack('<HHIH',22,bits,3,tag)+bytes(14)
    c=b'fmt '+struct.pack('<I',len(f))+f+b'data'+struct.pack('<I',len(raw))+raw+(b'\0' if len(raw)&1 else b'')
    if smpl:
        ty,a,b,nt,fr=smpl;s=struct.pack('<9I',0,0,0,nt,fr,0,0,1,0)+struct.pack('<6I',0,ty,a,b,0,0);c+=b'smpl'+struct.pack('<I',60)+s
    if acid:c+=b'acid'+struct.pack('<I',24)+acid
    open('fx/'+n+'.wav','wb').write(b'RIFF'+struct.pack('<I',len(c)+4)+b'WAVE'+c)
i16=(x*32767).astype('<i2').tobytes()
i24=b''.join(int(v*8388607).to_bytes(3,'little',signed=True) for v in x)
w('u8',(x*127+128).astype('u1').tobytes(),1,8);w('i16_fwd',i16,1,16,smpl=(0,1000,1999,60,0));w('i24ext',i24,1,24,ext=True,smpl=(0,0,99,72,0x80000000))
w('i16_ping',i16,1,16,smpl=(1,1000,2000,60,0));w('i16_back',i16,1,16,smpl=(2,1000,1999,60,0));w('f64',x.astype('<f8').tobytes(),3,64);w('adpcm',i16,2,4)
w('badloop',i16,1,16,smpl=(0,1000,999999,60,0));w('acid',i16,1,16,acid=struct.pack('<IHHfIHHf',2,57,0x8000,0,4,4,4,120))
open('fx/empty.wav','wb').write(b'');open('fx/junk.wav','wb').write(b'x'*500)

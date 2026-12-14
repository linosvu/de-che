"""Losslessly package Godot's rendered PNG frames as an animated PNG; no image edits."""
import struct,zlib
from pathlib import Path
root=Path(__file__).resolve().parents[2]/'model3d/farmer/building-v2/review'
frames=sorted((root/'frames').glob('building*.png'))
def chunks(data):
 offset=8
 while offset<len(data):
  size=struct.unpack_from('>I',data,offset)[0]
  yield data[offset+4:offset+8],data[offset+8:offset+8+size]
  offset+=size+12
def chunk(tag,data):return struct.pack('>I',len(data))+tag+data+struct.pack('>I',zlib.crc32(tag+data)&0xffffffff)
header=dict(chunks(frames[0].read_bytes()))[b'IHDR']
width,height=struct.unpack_from('>II',header)
out=bytearray(b'\x89PNG\r\n\x1a\n')+chunk(b'IHDR',header)+chunk(b'acTL',struct.pack('>II',len(frames),0))
sequence=0
for i,frame in enumerate(frames):
 parts=list(chunks(frame.read_bytes()));assert dict(parts)[b'IHDR']==header
 out+=chunk(b'fcTL',struct.pack('>IIIIIHHBB',sequence,width,height,0,0,1,24,0,0));sequence+=1
 data=b''.join(data for tag,data in parts if tag==b'IDAT')
 if i==0:out+=chunk(b'IDAT',data)
 else:out+=chunk(b'fdAT',struct.pack('>I',sequence)+data);sequence+=1
out+=chunk(b'IEND',b'')
path=root/'building-v2-animated.png';path.write_bytes(out)
print(path,len(out),'bytes',len(frames),'frames')







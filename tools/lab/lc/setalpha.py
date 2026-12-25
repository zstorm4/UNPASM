# setalpha.py <in.tga> <out.tga> <alpha> [r g b] : the picture's top-left texel (the one pasm's lightmapper reads; in these bottom-up files the last row's first) gets that alpha (and colour), nothing else changes
import sys
t=bytearray(open(sys.argv[1],'rb').read()); W,H=t[12]|t[13]<<8,t[14]|t[15]<<8; o=18+t[0]+(0 if t[17]&0x20 else (H-1)*W*4); assert t[16]==32; print('was B,G,R,A',tuple(t[o:o+4])); t[o+3]=int(sys.argv[3])
if len(sys.argv)>6: t[o+2],t[o+1],t[o]=map(int,sys.argv[4:7])
open(sys.argv[2],'wb').write(t); print('now',tuple(t[o:o+4]))

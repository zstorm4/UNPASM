# greymask.py <masks.csv> <Local> <out.csv> [mode]: mask transmission per material from pasm's own search of the Local TGA tree, top-left texel:
# mode grey = (1 - alpha) in every channel; col = (1 - alpha) x (B, G, R) where any colour (as unpasm), tint 1...
import sys,os,struct
lv=["Access The Ruins","Breakout","Career Decision","Clean Up","Coliseum 1","Coliseum 2","Coliseum 3","Coliseum 4","Colonel Alloy","Destroy Mil Base","Destroy The Comm Array","Escape Mil City","Factory Demo","Final Battle","General Corrosive","Hold Your Ground","Mil City Hub","Morbot Gateway","Morbot Region","Night Sneak","Race To The Rocket","RAT Race","Reactor","Research Facility","Ruins","Seal the Mines","Secret Rendezvous","Sniper","Space Dock","Space Station","Spy Vs. Spy","Swarmer Boss","Warpath","Wasteland Chase","Wasteland Journey","Window Washer","Zombiebot Boss"]
def find(loc,n):
	c=['TGA','TGA/Effects','TGA/Layouts','TGA/Levels']+['TGA/Levels/'+l for l in lv]+['TGA/Props','TGA/Props/MIL','TGA/Robots','TGA/texture anims','TGA/Weapons']
	for d in c:
		p=os.path.join(loc,d,n+'.tga')
		if os.path.exists(p): return p
def corner(p):
	b=open(p,'rb').read(); idl=b[0]; w,h=struct.unpack_from('<HH',b,12); bpp=b[16]; d=b[17]; bp=bpp//8; o=18+idl
	if b[2]!=2: return None
	row=0 if d&0x20 else h-1
	q=o+row*w*bp; px=b[q:q+bp]
	if bp==1: return (px[0],px[0],px[0],255)
	if bp==3: return (px[0],px[1],px[2],255)
	return tuple(px[:4])
mode=sys.argv[4] if len(sys.argv)>4 else 'grey'
out=open(sys.argv[3],'w'); out.write('grp,name,mR,mG,mB\n')
for ln in open(sys.argv[1]).read().splitlines()[1:]:
	p=ln.split(','); tex=p[1].split(' ')[1]; f=find(sys.argv[2],tex)
	if f is None: print('not found',tex); out.write(ln+'\n'); continue
	c=corner(f); a=c[3]/255
	if a>=1: print('opaque?',tex,c); out.write(ln+'\n'); continue
	if mode=='grey' or not any(c[:3]): m=(1-a,)*3
	else: m=tuple((1-a)*c[i]/255 for i in range(3))
	print(tex,c,['%.4f'%x for x in m],'unpasm',p[2:5])
	out.write('%s,%s,%r,%r,%r\n'%(p[0],p[1],*m))

p='D:/unpasm-source/Output/meshwork/a3w/src/src/core/Decompile.cs'
b=open(p,'rb').read();nl=b'\r\n' if b.count(b'\r\n')>b.count(b'\n')/2 else b'\n'
a=b"			m.Commands.Tint = new Vec3( 1, 1, 1 );"+nl+b"			m.Layers[0].Commands.Tint = new Vec3( 1, 1, 1 );"
assert b.count(a)==1
b=b.replace(a,b"			// (not in a world's volumes: pasm leaves their undrawn triangles out of the lighting, LMG_StaticallyLightMaterial(), so it"+nl+b"			// reads no tint there, and the .wld stays as it was)"+nl+b"			if( !KeepLightMaps ) m.Commands.Tint = m.Layers[0].Commands.Tint = new Vec3( 1, 1, 1 );")
open(p,'wb').write(b)
p='D:/unpasm-source/Output/meshwork/wld/a3_NOTES.md';s=open(p,encoding='utf-8').read()
s=s.replace("**every volume** of the worlds checked.","all 1,691 volumes (910 before). **Not baked.**")
s=s.replace("**The two do not fight.**","**The two do not contradict each other, but neither gives the other.**")
s=s.replace("The charts leave the order inside them open, and the strips pin it: with the mesh search's\norders put in, the charts stayed where they were (section 5).","A strip leaves many orders open and the charts leave many: an order found for one alone\nbreaks the other as soon as the two hang together (we06, we09: section 5), so the search has to hold both at once.")
open(p,'w',encoding='utf-8',newline='\n').write(s)

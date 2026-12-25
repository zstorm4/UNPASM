# dump faces in base ids: joint/<x>.txt lines by base face id: vb numbers from the base corner 0, 9 floats, packet, place
import os,sys
os.environ['CIN']='rk8'; os.environ['COUT']='rk_tmp'
exec(open('z_cons.py').read().split("os.makedirs(OUT")[0])
for n in N:
	D=open('dump/%s_0.txt'%n.replace(' ','_')).read().split('\n'); lo=D[0]; w=D[1].split(); F=[l.split() for l in D[2:] if l]
	# D's faces stand in the order of the file (rk8), so face i of D is O[n][i]
	out=[None]*86; fix=0
	for i,(g,r) in enumerate(O[n]):
		v=F[i][:3]; p=[F[i][3+k*3:6+k*3] for k in range(3)]; q=[(k-r)%3 for k in range(3)]
		# this face's corner c is base corner (c+r)%3
		vb=[v[(k-r)%3] for k in range(3)]; pp=[p[(k-r)%3] for k in range(3)]
		fc=-1
		if F[i][14]!='-1': fc=vb.index(F[i][14]) if F[i][14] in vb else -2
		out[g]=vb+sum(pp,[])+[F[i][12],F[i][13],str(fc)]
	open('joint/%s.txt'%n[-1],'w').write(' '.join(w[1:4]+[w[5]])+'\n'+'\n'.join(' '.join(x) for x in out)+'\n')
	print(n,'first corners',[x[14] for x in out].count('-1'),'free', 'order',' '.join('%d'%(g*3+r) for g,r in O[n]))

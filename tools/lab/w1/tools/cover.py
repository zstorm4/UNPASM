import os,difflib
M='D:/unpasm-source/Output/meshwork/'
N=lambda s:[l.strip() for l in s.replace('\r','').split('\n')]
rd=lambda p:N(open(p,encoding='latin1').read().replace('\xef\xbb\xbf',''))
cls=lambda L,c:[l.replace(c,'WalkJoin') for l in L]
def files(r): return {os.path.relpath(os.path.join(d,f),r).replace('\\','/') for d,_,F in os.walk(r) for f in F if f.endswith('.cs')}
A='w1/src/src/'; O=lambda p:p if p else ''
import subprocess
old=[set(rd(M+'w1/tools/base/src/'+f)) for f in ()]
for r in ('w3m/src/src','w3m/srcs/src','w4n/srcs/src','w4n/srck/src'):
	out=[]
	for f in sorted(files(M+r)):
		L=rd(M+r+'/'+f); have=set()
		for g in ([f] if f!='lmtools/WalkJoin.cs' else ['lmtools/WalkJoin.cs','lmtools/WalkJoinB.cs','lmtools/WalkJoinC.cs']):
			for b in (M+A+g,M+'w1/tools/base/src/'+g):
				if os.path.exists(b): have|=set(cls(cls(rd(b),'WalkJoinB'),'WalkJoinC'))
		miss=[l for l in L if len(l)>3 and l not in have and '3DS port' not in l and 'Author' not in l]
		if miss: out.append((f,miss))
	print('==',r,'lines not in w1-tools or its base:',sum(len(m) for _,m in out))
	for f,m in out:
		print('  ',f,len(m)); [print('      ',x[:150]) for x in m[:7]]

# ldiff.py <folder a> <folder b> <list>...: a list's items in a's order against b's (a: right), in b's numbers
import sys,struct,difflib,subprocess,os; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc; os.chdir('D:/unpasm-source/Output/meshwork/w3m')
def one(d):
	s=wldsrc.load(d+'/we14multi14.wld')[0]; t=s.mats[55]; K=[frozenset(tuple(round(c,2) for c in struct.unpack('<3f',s.pos[i])) for i in s.ix[t.first+3*z:t.first+3*z+3]) for z in range(t.num//3)]
	subprocess.run([os.getcwd()+'/y36/lmtools.exe','walkjoin','D:/unpasm-source/Original_Sources/retailxbox.mst',d,'data','x/wj','we14multi14','55','-all','-links','-charts','-show','x/ld.txt','-order','x/_t3'],capture_output=True); L={}
	for l in open('x/ld.txt'):
		q=l.rstrip('\n').split('\t')
		if q[0]=='L': k=q[1]
		elif q[0]=='in': L[k]=list(dict.fromkeys(int(z) for z in q[1].split()))
	return K,L
Ka,La=one(sys.argv[1]); Kb,Lb=one(sys.argv[2]); n={k:i for i,k in enumerate(Kb)}
for l in sys.argv[3:]:
	A=[n[Ka[z]] for z in La[l]]; B=Lb[l]; print(l,len(A),[(t[0][0],A[t[1]-1] if t[1] else -1,A[t[1]:t[2]],B[t[3]:t[4]]) for t in difflib.SequenceMatcher(None,A,B,False).get_opcodes() if t[0]!='equal'][:40])

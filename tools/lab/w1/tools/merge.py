# merges sibling versions of one file whose common ancestor is lost: hunk by hunk between X and Y, the wording found in the other siblings is the old one, so the other wording is the change; an insertion is kept; both new = conflict (printed, X | Y)
import difflib,sys
M='D:/unpasm-source/Output/meshwork/'
rd=lambda p:[l.rstrip() for l in open(M+p,encoding='latin1').read().replace('\r','').split('\n')]
def merge(X,Y,O,nm):
	R=[]; con=0; st={'x':0,'y':0,'ins':0}
	has=lambda b:sum(1 for o in O if all(l in o for l in b if l.strip()))
	for t,a,b,c,d in difflib.SequenceMatcher(None,X,Y,autojunk=False).get_opcodes():
		x,y=X[a:b],Y[c:d]
		if t=='equal': R+=x; continue
		if not [l for l in x if l.strip()] or not [l for l in y if l.strip()]: R+=x or y; st['ins']+=1; continue
		hx,hy=has(x),has(y)
		if hx>hy: R+=y; st['y']+=1
		elif hy>hx: R+=x; st['x']+=1
		else: con+=1; R+=['<<<<<<< X']+x+['=======']+y+['>>>>>>> Y']; print('CONFLICT %s %d: X lines %d (in %d others), Y lines %d (in %d)'%(nm,con,len(x),hx,len(y),hy))
	print(nm,st,'conflicts',con); return R
if __name__=='__main__':
	for f in ('WalkJoin','JointOrder'):
		f='lmtools/%s.cs'%f; S=rd('w3m/src/src/'+f); T=rd('w3m/srcs/src/'+f); V=rd('w4n/srcs/src/'+f); C=rd('w5c/srcm/src/'+f); B=rd('w1/tools/base/src/'+f)
		R=merge(S,T,[V,C,B],f+' src+srcs'); open('tools/%s.1'%f.split('/')[1],'w',encoding='latin1',newline='\n').write('\n'.join(R))
		R2=merge(R,V,[S,T,C,B],f+' +w4n'); open('tools/%s.2'%f.split('/')[1],'w',encoding='latin1',newline='\n').write('\n'.join(R2))

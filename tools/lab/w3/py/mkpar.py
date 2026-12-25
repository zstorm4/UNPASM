# mkpar.py <whole> <kind> <out tsv> <item:corner,item:corner,item:corner>...: parents told by corners of the pieces
import sys,struct; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
s=wldsrc.load(sys.argv[1])[0]; t=s.mats[int(sys.argv[2])]; o=[]
for a in sys.argv[4:]: o.append(' '.join('%.9g'%v for q in a.split(',') for z,c in [map(int,q.split(':'))] for v in struct.unpack('<3f',s.pos[s.ix[t.first+3*z+c]])))
open(sys.argv[3],'w').write('\n'.join(o)+'\n'); print('\n'.join(o))

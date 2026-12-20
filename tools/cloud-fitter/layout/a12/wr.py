# write a state as a data file: layout lines from writer2 on the committed base, lamp lines from r31/a
import sys
from h import *
import writer2
R31='/home/user/work/we06/r31/a/store/we06multi06.txt'
def write(st,path,tmp='/tmp/a12_w.txt'):
    writer2.write(b,st,tmp)
    W=open(tmp).read().split('\n'); A=open(R31).read().split('\n')
    an=[l for l in A if not l.startswith('#!')]; wn=[l for l in W if not l.startswith('#!')]
    assert len(an)==len(wn) and all(x.split()[:1]==y.split()[:1] for x,y in zip(an,wn))
    it=iter(an); out=[l if l.startswith('#!') else next(it) for l in W]
    os.makedirs(os.path.dirname(path),exist_ok=True); open(path,'w').write('\n'.join(out))
if __name__=='__main__':
    write(base_state(),'chk_base/store/we06multi06.txt')

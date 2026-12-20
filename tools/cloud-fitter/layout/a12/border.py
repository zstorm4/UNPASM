from evalx import *
import itertools
st=base_state()
R=[fmt(c) for c in RET[3] if any(l[0]=='44' for l in c)]
FR=R[:11]
CONS=[[('44:1b','44:2b','44:11b'),('44:1b','44:11b','44:2b')],[('44:14b','44:0b','44:4b'),('44:14b','44:4b','44:0b')],
      [('44:6b','44:7b','44:9b'),('44:6b','44:9b','44:7b')]]
def ok(order):
    for alts in CONS:
        sub=tuple(x for x in order if x in alts[0])
        if sub not in alts: return False
    return True
def ev(order): return evalx(st,{3:block_from(parse('|'.join(FR+list(order))))},vols=(3,))[3]
if __name__=='__main__':
    tries=[['44:1b','44:2b','44:14b','44:0b']+R[14:22]+['44:4b'],
           ['44:14b','44:1b','44:2b','44:0b']+R[14:22]+['44:4b'],
           ['44:1b','44:2b','44:0b']+R[14:22]+['44:14b','44:4b']]
    for t in tries: print(ok(t),ev(t),t)

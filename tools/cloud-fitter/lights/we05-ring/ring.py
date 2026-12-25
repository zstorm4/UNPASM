# ring.py: the 16 fill lights as one ring (designers' array): centre cx cz, height y, radius R, turn th0 (deg), power P (r x i), colour
import sys,math,copy; sys.path.insert(0,'/home/user/work/we05m/agentD'); sys.path.insert(0,'/home/user/work/we05m/agentD/scripts')
from lt import load,save
FS=open('/home/user/work/we05m/agentD/tmp/FS').read().strip().split(',')
def angles(L,cx=-61.71,cz=-126.5):
    A={}
    for l in L:
        if l['name'] in FS: A[l['name']]=round(math.degrees(math.atan2(l['pos'][2]-cz,l['pos'][0]-cx))/22.5)%16
    return A
def make(L,A,cx,cz,y,R,th0,P=None,col=None,r=None):
    M=copy.deepcopy(L)
    for l in M:
        if l['name'] in A:
            a=math.radians(A[l['name']]*22.5+th0); l['pos']=[cx+R*math.cos(a),y,cz+R*math.sin(a)]
            if r is not None: l['r']=r
            if P is not None: l['i']=P/l['r']
            if col is not None: l['col']=list(col)
    return M

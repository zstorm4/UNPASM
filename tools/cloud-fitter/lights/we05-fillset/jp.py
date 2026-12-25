import sys; sys.path.insert(0,'/home/user/work/we05m/agentC'); from lt import *
J=[l.split() for l in open('/home/user/work/we05m/agentA/jumppad_exact.txt') if l.strip()]
def apply(C,dy,I,r=80.0,col=(0.215686291,0.976470649,0.266666681)):
    jp={}
    for w in J:
        p=[float(x) for x in w[2:5]]
        c=min((x for x in C if x['name']<'lmfit011'),key=lambda x:math.dist(x['pos'],p)); jp[c['name']]=p
    L=[]
    for c in C:
        c=dict(c)
        if c['name'] in jp:
            c['pos']=[jp[c['name']][0],jp[c['name']][1]+dy,jp[c['name']][2]]; c['col']=list(col); c['i']=I; c['r']=r
        L.append(c)
    return L

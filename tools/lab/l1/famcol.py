# famcol.py <data>: each family's free colours, averaged and as 0-255 numbers
import sys,statistics as st
F={'green':'gA1 gA2 gA3 wB1 wB4','warm':'gC1 gC2 gC3 gC4 wE1 wE2','blue':'gD1 gD2 gD3 gD4 wD1 wD2','cream small':'gB1 gB2','cream':'wB2 wB3 wC1 wC2 wn2 wn3 wn5 wn6 rw1 rw2 dL1 dL2 dH1 dH2 dH3 hB hC hD hE wn1 wn4 st01 st02 st03 st04 st07 st08 st10 ufit100'}
P={}
for l in open(sys.argv[1],encoding='latin1'):
    p=l.split()
    if not l.startswith('#') and len(p)>12: P[p[0][2:]]=[float(v) for v in p[9:12]]
for k,v in F.items():
    q=[[c/max(P[n]) for c in P[n]] for n in v.split()]; m=[st.median(x[i] for x in q) for i in range(3)]; s=[st.pstdev([x[i] for x in q])/len(q)**.5 for i in range(3)]
    print('%-12s %2d lamps: %.4f/%.4f/%.4f (+-%.4f) = %.1f/%.1f/%.1f'%(k,len(q),*m,max(s),*[255*x for x in m]))

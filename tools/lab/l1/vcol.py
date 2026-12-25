# vcol.py <vl csv>: retail's channel ratios against the bake's on vertex-lit corners (uncompressed): the correction the lamps' G and B need, by brightness and by the bake's own hue
import sys
V=[[float(v) for v in l.split(',')] for l in open(sys.argv[1])]
def fit(q,c):
    # least squares of retail_c - retail_R * (bake_c / bake_R) against retail_R * (bake_c / bake_R): the relative change of channel c
    n=sum((v[3+c]-v[3]*v[6+c]/v[6])*(v[3]*v[6+c]/v[6]) for v in q); d=sum((v[3]*v[6+c]/v[6])**2 for v in q); return n/d
for name,test in (('cream (B/R 0.80-0.87, G/R 0.97-1.02)',lambda v:.80<v[8]/v[6]<.87 and .97<v[7]/v[6]<1.02),('all under x 440',lambda v:True)):
    for lo,hi in ((40,90),(90,160),(160,246),(40,246)):
        q=[v for v in V if v[0]<440 and v[6]>10 and lo<=v[3]<hi and max(v[3:9])<250 and test(v)]
        if len(q)<8: continue
        g,b=fit(q,1),fit(q,2)
        print('%-40s R %3d-%3d: %3d corners, G x%.4f, B x%.4f -> cream G %.4f B %.4f'%(name,lo,hi,len(q),1+g,1+b,.9961*(1+g),.8392*(1+b)))

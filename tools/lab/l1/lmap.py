import csv
W=list(csv.DictReader(open('walk.csv'))); L=[q for q in W if not int(q['flags'])&1 and q['shader'] not in('18','31')]
def info(i):
    q=L[i]; c=[[float(q[a+str(k)]) for a in 'xyz'] for k in range(3)]; n=[[float(q['n'+a+str(k)]) for a in 'xyz'] for k in range(3)]
    s=(.8293,.4226,-.3657); return '%d walk %s seg %s mtl %s %s f%s s%s'%(i,q['place'],q['seg'],q['mtl'],q['tex'],q['flags'],q['shader']),c,n,[sum(a*b for a,b in zip(s,x)) for x in n]

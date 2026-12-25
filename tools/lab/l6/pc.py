import csv
r=csv.reader(open('pc/walk.csv')); h=next(r); o=open('sim/walk.csv','w',newline=''); w=csv.writer(o,lineterminator='\n'); w.writerow(h); n=0; b=0
for x in r:
    if x[1]=='0': continue
    if x[7:10]==x[10:13]: b+=1
    x[0]=str(n); x[1]=str(int(x[1])-1); n+=1; w.writerow(x)
print(n,'degenerate',b)

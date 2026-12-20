import sys,subprocess
# rows at x=450, y 480..600: expect blue (aid), white, white, blue (wld) rows, ~13-14 px apart, the blue ones ~40 apart
out=subprocess.run(['convert',sys.argv[1],'-crop','1x116+450+470','txt:-'],capture_output=True,text=True).stdout
blue=[]
for l in out.splitlines()[1:]:
    y=int(l.split(',')[1].split(':')[0])+470
    if '48,150,250' in l or '#3096FA' in l.upper(): blue.append(y)
runs=[];
for y in blue:
    if runs and y-runs[-1][-1]<=1: runs[-1].append(y)
    else: runs.append([y])
c=[(r[0]+r[-1])/2 for r in runs if len(r)>=8]
print('ok' if len(c)==2 and 36<=c[1]-c[0]<=44 else 'bad:'+','.join('%d'%x for x in c))

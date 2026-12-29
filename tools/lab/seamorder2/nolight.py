import re,sys
o=[l for l in open(sys.argv[1],encoding='latin1',newline='').read().split('\n') if not re.match(r'[A-Za-z]\S* [012] -?[\d.]',l)]
open(sys.argv[2],'w',encoding='latin1',newline='').write('\n'.join(o))

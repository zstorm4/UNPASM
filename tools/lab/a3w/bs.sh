cd /d/unpasm-source/Output/meshwork/a3w; git -C bis rev-list --reverse e581d8e..f986348 > work/revs.txt; W=$1; lo=${2:-18}; hi=${3:-114}
while [ $((hi-lo)) -gt 1 ]; do m=$(((lo+hi)/2)); c=$(sed -n ${m}p work/revs.txt); bash work/bis.sh $c > work/bis1.out; r=$(./b16/lmtools.exe wldkinds -diff rec/bis/$W.wld rec/dep/$W.wld | grep -c another); echo "$m ${c:0:7} $r $(tail -1 work/bis1.out)"; if [ "$r" = 0 ]; then lo=$m; else hi=$m; fi; done
git -C bis log -1 --format='first bad: %h %s' $(sed -n ${hi}p work/revs.txt)

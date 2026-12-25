# killtree.sh <pid file>: stops the process I started (its pid saved) and what it started itself, nothing else
p=$(cat $1); k(){ for c in $(ps -ef | awk -v p=$1 '$3==p{print $2}'); do k $c; done; ps -p $1 > /dev/null 2>&1 && ps -ef | awk -v p=$1 '$2==p' | cut -c1-120 && kill $1; }; k $p

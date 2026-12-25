# show13.sh <folder> <out>: kind 13's lists for the lab
cd /d/unpasm-source/Output/meshwork/w7; W3_START=2 W3_IDX=1 timeout 150 lab7/lab.exe walkjoin ../../../Original_Sources/retailxbox.mst $1 data x/wj we02multi02 ${3:-13} -links -all -charts -late 3 -byround -lead -sum -exactstrips -show $2 -order ${4:-x/o13_$$.txt} | grep "cost\|unp" | cut -c1-260

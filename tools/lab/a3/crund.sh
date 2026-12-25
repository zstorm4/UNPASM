# crund.sh <APE folder under meshwork> <tag> <build> <flags> <meshes>: crun.sh on any folder's files
cd /d/unpasm-source/Output/meshwork/a3; B=$1; shift; sed "s#meshwork/o23/APE#meshwork/$B#" crun.sh > crun_tmp_$$.sh; bash crun_tmp_$$.sh "$@"

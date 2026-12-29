// charts <scene>: every cut triangle: number, volume, chart, page, corners
#include "bake.h"
int main( int a, char **v ) { Scene S; S.Load( v[1] ); for( int i = 0; i < S.nCut; i++ ) { auto &t = S.T[i]; printf( "%d %d %d %d", i, t.vol, t.chart, t.chart < 0 ? -1 : S.C[t.chart].page ); for( int c = 0; c < 3; c++ ) printf( " %.9g %.9g %.9g", t.p[c].x, t.p[c].y, t.p[c].z ); puts( "" ); } }

// chk <frag> <want> <scenes...>: how many of the rays retail's bytes decide come out wrong in each scene
#include "model.h"
#include "rec.h"
int main( int a, char **v ) { vector<Rec> R; { FILE *F = fopen( v[1], "rb" ); Rec r; while( fread( &r, sizeof r, 1, F ) == 1 ) R.push_back( r ); fclose( F ); } vector<int> w( R.size(), -1 ); { FILE *F = fopen( v[2], "r" ); int i, k; while( fscanf( F, "%d %d", &i, &k ) == 2 ) w[i] = k; fclose( F ); }
	for( int s = 3; s < a; s++ ) { Scene S; S.Load( v[s] ); int nd = S.T.size(); Tri d = S.T[0]; d.p[0] = d.p[1] = d.p[2] = { 1e7f, 1e7f, 1e7f }; d.ray = 0; d.thru = 1; d.N = { 1, 0, 0 }; S.T.push_back( d ); printf( "%s:", v[s] ); int n = 0; string z; for( size_t i = 0; i < R.size(); i++ ) if( w[i] >= 0 && (S.Ray( R[i].tri < 0 ? nd : R[i].tri, R[i].s, R[i].e, R[i].kind ) > 0) != (w[i] > 0) ) n++, z += " " + std::to_string( i ); printf( " %d wrong%s\n", n, z.c_str() ); } }

// resid <scene> <lights> <aid> <ret> <out.csv>: every block with texels: page, bx, by, world centre, normal, equal, mean (retail - ours) of decoded texels, mean ours, sun, lamps
#include "model.h"
int main( int a, char **v ) {
	Model M; M.Load( v[1], v[2], v[3], v[4] ); vector<Rgb> I; M.Light_( I ); vector<uint8_t> P; M.Pages( I, P ); if( const char *d = getenv( "TGA" ) ) for( int p = 0; p < M.S.nPages; p++ ) { if( !M.S.pw[p] ) continue; char f[500]; snprintf( f, sizeof f, "%s/%03d%s.tga", d, p + (getenv( "PAGE0" ) ? atoi( getenv( "PAGE0" ) ) : 0), getenv( "TAG" ) ? getenv( "TAG" ) : "8multi08" ); FILE *F = fopen( f, "rb" ); fseek( F, 18, SEEK_SET ); (void)!fread( &P[(size_t)M.S.poff[p] * 4], 1, (size_t)M.S.pw[p] * M.S.ph[p] * 4, F ); fclose( F ); } auto B = M.AllBlocks(); vector<uint8_t> o; M.Encode( P, B, o ); vector<uint8_t> sv = M.ret;
	vector<f32> lamp( M.nT, 0 ), sun( M.nT, 0 ); for( size_t k = 0; k < M.L.size(); k++ ) if( M.L[k].type != 3 ) for( size_t j = 0; j < M.E[k].i.size(); j++ ) (M.L[k].type == 2 ? sun : lamp)[M.E[k].i[j]] += M.E[k].e[j] * M.L[k].vcol.x * 255;
	FILE *F = fopen( v[5], "w" ); fprintf( F, "page,bx,by,n,x,y,z,nx,ny,nz,eq,dr,dg,db,mr,mg,mb,sun,lamp,tri,byte\n" );
	for( size_t k = 0; k < B.size(); k++ ) {
		int b = B[k], n = 0, tri = -1; V3 p = { 0, 0, 0 }, q = { 0, 0, 0 }; f32 su = 0, la = 0; for( int t = 0; t < 16; t++ ) { int e = M.S.own[(size_t)(b / 256 * 4 + t / 4) * 1024 + b % 256 * 4 + t % 4]; if( e < 0 ) continue; auto &x = M.S.X[e]; n++; tri = x.tri; for( int c = 0; c < 3; c++ ) { p[c] += x.pos[c]; q[c] -= x.nrm[c]; } su += sun[e]; la += lamp[e]; }
		if( !n ) continue; f32 R[16][3], O[16][3]; M.Decode( b, R ); uint8_t keep[8]; memcpy( keep, &M.ret[(size_t)b * 16 + 8], 8 ); memcpy( &M.ret[(size_t)b * 16 + 8], &o[k * 8], 8 ); M.Decode( b, O ); memcpy( &M.ret[(size_t)b * 16 + 8], keep, 8 );
		int by = 0; for( int c = 0; c < 8; c++ ) by += keep[c] != o[k * 8 + c]; f32 d[3] = { 0 }, m[3] = { 0 }; int nn = 0; for( int t = 0; t < 16; t++ ) { int e = M.S.own[(size_t)(b / 256 * 4 + t / 4) * 1024 + b % 256 * 4 + t % 4]; if( e < 0 ) continue; nn++; for( int c = 0; c < 3; c++ ) { d[c] += R[t][c] - O[t][c]; m[c] += O[t][c]; } }
		fprintf( F, "%d,%d,%d,%d,%.2f,%.2f,%.2f,%.2f,%.2f,%.2f,%d,%.2f,%.2f,%.2f,%.1f,%.1f,%.1f,%.2f,%.2f,%d,%d\n", b / 65536 + 1, b % 256, b % 65536 / 256, n, p.x / n, p.y / n, p.z / n, q.x / n, q.y / n, q.z / n, !by, d[0] / nn, d[1] / nn, d[2] / nn, m[0] / nn, m[1] / nn, m[2] / nn, su / n, la / n, tri, by );
	}
	fclose( F );
}

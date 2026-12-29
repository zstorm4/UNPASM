// model.h - a world's bake held in pieces (each light's energy per texel, each sky direction's), so a changed light or colour is re-scored in a moment
#pragma once
#include "bake.h"
#include "tga.h"
#include <unistd.h>
struct Sparse { vector<int> i; vector<f32> e; };
static vector<uint8_t> RawBlocks( const char *d, int p ) { char f[500]; snprintf( f, sizeof f, "%s/%d.raw", d, p ); FILE *F = fopen( f, "rb" ); vector<uint8_t> v( 1048704 ); if( !F ) { perror( f ); exit( 1 ); } (void)!fread( v.data(), 1, v.size(), F ); fclose( F ); v.erase( v.begin(), v.begin() + 128 ); return v; }
static void RawSize( const char *d, int p, int *wh ) { char f[500]; snprintf( f, sizeof f, "%s/%d.raw", d, p ); wh[0] = wh[1] = 1024; FILE *F = fopen( f, "rb" ); int h[3]; if( !F ) return; if( fread( h, 4, 3, F ) == 3 && !memcmp( h, "PAGE", 4 ) ) { wh[0] = h[1]; wh[1] = h[2]; } fclose( F ); }		// a page's own width and height
struct Model {
	Scene S; vector<Light> L; Sky K; int amb[3]; vector<Sparse> E; vector<f32> F; vector<uint8_t> ret; vector<std::pair<int, int>> real; int nT; int brightest = -1; vector<f32> Bf; bool bBounce = true;
	void Amb( const Light &l ) { f32 q = (f32)((f64)l.col.x * 0.5 * l.intens); amb[0] = (uint8_t)((f64)q * 255); q = (f32)((f64)l.col.y * 0.5 * l.intens); amb[1] = (uint8_t)((f64)q * 255); q = (f32)((f64)l.col.z * 0.5 * l.intens); amb[2] = (uint8_t)((f64)q * 255); }
	Sparse Energy( const Light &l ) const {
		Sparse s; if( l.type == 3 ) return s; vector<f32> e( nT ); ParFor( nT, 2048, [&]( int i ) { e[i] = Direct( S, l, S.X[i] ); } ); for( int i = 0; i < nT; i++ ) if( e[i] > 0 ) { s.i.push_back( i ); s.e.push_back( e[i] ); } return s;
	}
	// Each light's energies are kept on disk under a hash of the scene's name and what the light's energy depends on...
	string path;
	static string Mark( const char *f ) { FILE *F = fopen( f, "rb" ); uint64_t h = 1469598103934665603ull, w; while( F && fread( &w, 8, 1, F ) == 1 ) h = (h ^ w) * 1099511628211ull; if( F ) fclose( F ); F = fopen( (string( f ) + ".obj").c_str(), "rb" ); while( F && fread( &w, 8, 1, F ) == 1 ) h = (h ^ w) * 1099511628211ull; if( F ) fclose( F ); for( const char *v : { "DOT", "INV", "INS", "PNT", "ORG", "LEN", "VEC", "POS", "MAG", "UUU" } ) { const char *q = getenv( v ); h = (h ^ (uint64_t)(q ? atoi( q ) + 7 : 3)) * 1099511628211ull; } return std::to_string( h ^ 17 ); }		// a scene's contents, so two worlds never share a cached result
	static string Hash( const char *scene, const void *p, size_t n ) { uint64_t h = 1469598103934665603ull; for( const char *c = scene; *c; c++ ) h = (h ^ (uint8_t)*c) * 1099511628211ull; for( size_t k = 0; k < n; k++ ) h = (h ^ ((const uint8_t *)p)[k]) * 1099511628211ull; char b[64]; snprintf( b, sizeof b, "/tmp/lc/%016llx", (unsigned long long)h ); return b; }
	static string Key( const char *scene, const Light &l ) { char b[400]; int n = snprintf( b, sizeof b, "%d %a %a %a %a %a %a %a %a %a %a", l.type, l.pos.x, l.pos.y, l.pos.z, l.dir.x, l.dir.y, l.dir.z, l.radius, l.intens, l.inner, l.outer ); return Hash( scene, b, n ); }
	static bool Get( const string &f, Sparse &s ) { FILE *G = fopen( f.c_str(), "rb" ); if( !G ) return false; int n = 0; bool ok = fread( &n, 4, 1, G ) == 1; s.i.resize( n ); s.e.resize( n ); ok = ok && (int)fread( s.i.data(), 4, n, G ) == n && (int)fread( s.e.data(), 4, n, G ) == n; fclose( G ); if( !ok ) { s.i.clear(); s.e.clear(); } return ok; }
	static void Put( const string &f, const Sparse &s ) { string t = f + "_" + std::to_string( getpid() ); FILE *G = fopen( t.c_str(), "wb" ); if( !G ) return; int n = s.i.size(); fwrite( &n, 4, 1, G ); fwrite( s.i.data(), 4, n, G ); fwrite( s.e.data(), 4, n, G ); fclose( G ); rename( t.c_str(), f.c_str() ); }
	void Load( const char *scene, const char *lights, const char *aid, const char *retdir ) { scn = scene;
		S.Load( scene ); string mark = Mark( scene ); scene = mark.c_str(); L = ReadLights( lights ); K = ReadSky( aid ); nT = S.X.size(); amb[0] = amb[1] = amb[2] = 0;
		for( auto &l : L ) if( l.type == 3 ) Amb( l );
		E.resize( L.size() ); ParFor( L.size(), 1, [&]( int k ) { if( L[k].type == 3 ) return; string f = Key( scene, L[k] ); if( Get( f, E[k] ) ) return; for( int i = 0; i < nT; i++ ) { f32 e = Direct( S, L[k], S.X[i] ); if( e > 0 ) { E[k].i.push_back( i ); E[k].e.push_back( e ); } } Put( f, E[k] ); } );
		F.assign( (size_t)nT * 26, 0 ); string sf = Hash( scene, "sky", 3 ); FILE *G = fopen( sf.c_str(), "rb" ); bool ok = G && fread( F.data(), 4, F.size(), G ) == F.size(); if( G ) fclose( G ); if( !ok ) { ParFor( nT, 1024, [&]( int i ) { SkyF( S, S.X[i], &F[(size_t)i * 26] ); } ); string t = sf + std::to_string( getpid() ); G = fopen( t.c_str(), "wb" ); fwrite( F.data(), 4, F.size(), G ); fclose( G ); rename( t.c_str(), sf.c_str() ); }
		path = scene;
		for( int p = 0; p < S.nPages; p++ ) if( S.pw[p] ) { auto r = RawBlocks( retdir, p ); r.resize( (size_t)S.ph[p] * 1024 ); ret.insert( ret.end(), r.begin(), r.end() ); int wh[2]; RawSize( retdir, p, wh ); real.push_back( { wh[0], wh[1] } ); } else real.push_back( { 0, 0 } );
	}
	static void Add( Rgb &o, f32 e, const V3 &c ) { o.r = (f32)((f64)o.r + (f64)e * c.x); o.g = (f32)((f64)o.g + (f64)e * c.y); o.b = (f32)((f64)o.b + (f64)e * c.z); }
	// The material colour (*tint) of the triangle under a texel: pasm's bounce is the hottest texel's light times it. <scene>.tint (from lmscene) has 3 floats a cut triangle; white without the file...
	vector<f32> tint; bool bTint = false; string scn;
	V3 Tint( int i ) { if( !bTint ) { bTint = true; if( FILE *G = fopen( (scn + ".tint").c_str(), "rb" ) ) { tint.resize( S.nCut * 3 ); if( fread( tint.data(), 4, tint.size(), G ) != tint.size() ) tint.clear(); fclose( G ); } else fprintf( stderr, "no %s.tint: the bounce is taken as white\n", scn.c_str() ); } int t = S.X[i].tri; return tint.empty() || t < 0 || t >= S.nCut ? V3{ 1, 1, 1 } : V3{ tint[t * 3], tint[t * 3 + 1], tint[t * 3 + 2] }; }
	// The texels' light before output, bounce included...
	void Light_( vector<Rgb> &I ) {
		vector<Rgb> R( nT, Rgb{ 0, 0, 0 } ); I.assign( nT, Rgb{ 0.01f, 0.01f, 0.01f } );
		for( size_t k = 0; k < L.size(); k++ ) if( L[k].on ) for( size_t j = 0; j < E[k].i.size(); j++ ) { Add( I[E[k].i[j]], E[k].e[j], L[k].vcol ); Add( R[E[k].i[j]], E[k].e[j], L[k].vcol ); }
		f32 col[27][3]; for( int k = 0; k < 27; k++ ) SkyColor( K, k, col[k] );
		ParFor( nT, 8192, [&]( int i ) { AddSky( K, &F[(size_t)i * 26], I[i], col ); AddSky( K, &F[(size_t)i * 26], R[i], col ); } );
		if( !bBounce ) return;
		int b = -1; f32 m = 0; for( int i = 0; i < nT; i++ ) { f32 v = (f32)((f64)R[i].r + R[i].g + R[i].b); if( v > m ) { m = v; b = i; } }
		if( b != brightest ) { string f = Hash( path.c_str(), &b, 4 ) + "b"; Sparse q; Bf.resize( nT ); if( Get( f, q ) && (int)q.e.size() == nT ) Bf = q.e; else { vector<Rgb> T( nT ); Bounce( S, T, R, &Bf, b ); q.e = Bf; q.i.assign( nT, 0 ); Put( f, q ); } brightest = b; }
		V3 tb = b < 0 ? V3{ 1, 1, 1 } : Tint( b ); for( int i = 0; i < nT; i++ ) if( Bf[i] > 0 ) Add( I[i], Bf[i], V3{ (f32)(R[b].r * tb.x), (f32)(R[b].g * tb.y), (f32)(R[b].b * tb.z) } );
	}
	void Pages( const vector<Rgb> &I, vector<uint8_t> &P ) {
		P.assign( (size_t)S.poff[S.nPages] * 4, 0 ); ParFor( nT, 8192, [&]( int i ) { const Texel &x = S.X[i]; Bytes( I[i], &P[(size_t)(S.poff[x.page] + x.y * S.pw[x.page] + x.x) * 4] ); } );
		ParFor( S.nPages, 1, [&]( int p ) { if( !S.pw[p] ) return; int w = real[p].first, h = std::min( real[p].second, S.ph[p] ); vector<uint8_t> q( (size_t)w * h * 4 ); for( int y = 0; y < h; y++ ) memcpy( &q[(size_t)y * w * 4], &P[((size_t)S.poff[p] + y * 1024) * 4], w * 4 ); Finish( q, w, h, amb ); for( int y = 0; y < h; y++ ) memcpy( &P[((size_t)S.poff[p] + y * 1024) * 4], &q[(size_t)y * w * 4], w * 4 ); } );
	}
	// pasm's compressor on some blocks (numbered over all pages, 1024 wide): 8 colour bytes each...
	void Encode( const vector<uint8_t> &P, const vector<int> &blk, vector<uint8_t> &out ) {
		int n = blk.size(), nJob = std::min( 4, std::max( 1, n / 256 ) ), per = (n + nJob - 1) / nJob, H = std::max( 1, (per + 255) / 256 ); int hh = 16; while( hh < H * 4 ) hh *= 2; string cmd = "./dxt32 /home/user/pasm/bin/pasm.exe 1024 " + std::to_string( hh ); int pid = getpid(); vector<string> fo;
		for( int j = 0; j < nJob; j++ ) {
			vector<uint8_t> q( 1024 * hh * 4, 0 ); for( int k = 0; k < per && j * per + k < n; k++ ) { int b = blk[j * per + k]; int bx = b % 256, by = b / 256; for( int r = 0; r < 4; r++ ) memcpy( &q[((k / 256 * 4 + r) * 1024 + k % 256 * 4) * 4], &P[((size_t)(by * 4 + r) * 1024 + bx * 4) * 4], 16 ); }
			string a = "/dev/shm/m" + std::to_string( pid ) + "_" + std::to_string( j ) + ".i", o = "/dev/shm/m" + std::to_string( pid ) + "_" + std::to_string( j ) + ".o"; FILE *G = fopen( a.c_str(), "wb" ); fwrite( q.data(), 1, q.size(), G ); fclose( G ); cmd += " " + a + " " + o; fo.push_back( a ); fo.push_back( o );
		}
		if( system( cmd.c_str() ) ) { fprintf( stderr, "encoder failed\n" ); exit( 1 ); }
		out.resize( (size_t)n * 8 ); for( int j = 0; j < nJob; j++ ) { vector<uint8_t> q( 1024 * hh ); FILE *G = fopen( fo[j * 2 + 1].c_str(), "rb" ); (void)!fread( q.data(), 1, q.size(), G ); fclose( G ); for( int k = 0; k < per && j * per + k < n; k++ ) memcpy( &out[(size_t)(j * per + k) * 8], &q[(size_t)k * 16 + 8], 8 ); }
		for( auto &s : fo ) unlink( s.c_str() );
	}
	struct Score { int blocks, equal; long bytes; vector<char> eq; };
	Score Test( const vector<uint8_t> &P, const vector<int> &blk ) {
		vector<uint8_t> o; Encode( P, blk, o ); Score s{ (int)blk.size(), 0, 0, vector<char>( blk.size() ) };
		for( size_t k = 0; k < blk.size(); k++ ) { int d = 0; for( int b = 0; b < 8; b++ ) d += o[k * 8 + b] != ret[(size_t)blk[k] * 16 + 8 + b]; s.bytes += d; s.equal += !d; s.eq[k] = !d; } return s;
	}
	vector<int> AllBlocks() const { vector<int> b; vector<char> h( S.poff[S.nPages] / 16, 0 ); for( auto &x : S.X ) { int y = (S.poff[x.page] / 1024 + x.y); for( int dy = -10; dy <= 10; dy += 5 ) for( int dx = -10; dx <= 10; dx += 5 ) { int X = x.x + dx, Y = x.y + dy; if( X < 0 || Y < 0 || X >= real[x.page].first || Y >= real[x.page].second ) continue; h[(S.poff[x.page] / 1024 + Y) / 4 * 256 + X / 4] = 1; } (void)y; } for( size_t k = 0; k < h.size(); k++ ) if( h[k] ) b.push_back( k ); return b; }
	// The mean of a retail block's texels, decoded...
	void Decode( int b, f32 t[16][3] ) const {
		const uint8_t *q = &ret[(size_t)b * 16 + 8]; int c0 = q[0] | q[1] << 8, c1 = q[2] | q[3] << 8; uint32_t ix; memcpy( &ix, q + 4, 4 ); f32 p[4][3];
		auto ex = []( int c, f32 *o ) { int r = c >> 11, g = c >> 5 & 63, b = c & 31; o[0] = r << 3 | r >> 2; o[1] = g << 2 | g >> 4; o[2] = b << 3 | b >> 2; }; ex( c0, p[0] ); ex( c1, p[1] ); for( int k = 0; k < 3; k++ ) { p[2][k] = (2 * p[0][k] + p[1][k]) / 3; p[3][k] = (p[0][k] + 2 * p[1][k]) / 3; }
		for( int k = 0; k < 16; k++ ) memcpy( t[k], p[ix >> 2 * k & 3], 12 );
	}
};

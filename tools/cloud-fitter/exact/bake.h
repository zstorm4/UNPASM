// bake.h - an exact model of pasm's lightmap bake (quality 2: direct light, sky, one bounce shot) on a scene written by lmscene.
#pragma once
#include <cstdio>
#include <cstdlib>
#include <cstdint>
#include <cstring>
#include <cmath>
#include <vector>
#include <string>
#include <algorithm>
#include <thread>
#include <atomic>
#include <array>
#include <functional>
#include <unordered_map>
#include <xmmintrin.h>
using std::vector; using std::string;
typedef float f32; typedef double f64;
static inline f32 Rcp( f32 f ) { return _mm_cvtss_f32( _mm_rcp_ss( _mm_set_ss( f ) ) ); }
static inline f32 Rsq( f32 f ) { return _mm_cvtss_f32( _mm_rsqrt_ss( _mm_set_ss( f ) ) ); }
struct V3 { f32 x, y, z; f32 &operator[]( int i ) { return (&x)[i]; } f32 operator[]( int i ) const { return (&x)[i]; } };
static inline f64 Dot( const V3 &a, const V3 &b ) { return (f64)a.x * b.x + (f64)a.y * b.y + (f64)a.z * b.z; }
static inline V3 Sub( const V3 &a, const V3 &b ) { return { (f32)((f64)a.x - b.x), (f32)((f64)a.y - b.y), (f32)((f64)a.z - b.z) }; }
static inline V3 Cross( const V3 &a, const V3 &b ) { return { (f32)((f64)a.y * b.z - (f64)a.z * b.y), (f32)((f64)a.z * b.x - (f64)a.x * b.z), (f32)((f64)a.x * b.y - (f64)a.y * b.x) }; }
struct Tri { V3 p[3], n[3]; int e[3], vol, chart, ray; f32 thru; int obj; V3 N; f32 D, mag, rad; V3 cen; int ax; V3 org, vec[2], vmin; f32 m[2]; };
struct Chart { int page, w, h; f32 lumel; int U, V, W, H; f32 su, sv; int au, av; V3 min; };
struct Light { string name; int type; V3 pos, dir; f32 radius; V3 col; f32 intens, inner, outer; unsigned flags; int motif; f32 I, oor2, ca, cs; V3 vcol; bool on = true; };
struct Texel { int page, x, y, tri; V3 pos, nrm; };
struct Node { f32 lo[3], hi[3]; int l, r, first, n; };		// a box tree (conservative: only which triangles get tried differs from pasm's kDOPs)
template <class F> static void ParFor( int n, int nChunk, F f ) {
	std::atomic<int> k( 0 ); vector<std::thread> T; int nT = std::max( 1u, std::thread::hardware_concurrency() );
	if( const char *s = getenv( "THREADS" ) ) nT = atoi( s );
	for( int t = 0; t < nT; t++ ) T.emplace_back( [&] { for( ;; ) { int a = k.fetch_add( nChunk ); if( a >= n ) return; for( int i = a; i < std::min( n, a + nChunk ); i++ ) f( i ); } } );
	for( auto &t : T ) t.join();
}
static inline int Opt( const char *k, int d ) { const char *q = getenv( k ); return q ? atoi( q ) : d; }
struct Scene {
	vector<Tri> T; vector<Chart> C; int nCut; vector<Texel> X; vector<int> pw, ph, poff; vector<Node> nodes; vector<int> order; int nPages;
	vector<int> own; vector<std::pair<int,int>> cov; bool bCov = false;		// page texel -> index into X, or -1
	static void Prep( Tri &t, const vector<Chart> &C ) {
			V3 a = Sub( t.p[1], t.p[0] ), b = Sub( t.p[2], t.p[0] ); t.N = Cross( a, b ); f32 m2 = (f32)Dot( t.N, t.N );
			if( m2 ) { f32 m = Opt( "MAG", 0 ) == 1 ? 1.0f / sqrtf( m2 ) : Opt( "MAG", 0 ) == 2 ? (f32)(1.0 / sqrt( Dot( t.N, t.N ) )) : (f32)(1.0 / sqrt( (f64)m2 )); t.mag = m; for( int k = 0; k < 3; k++ ) t.N[k] = t.N[k] * m; } else t.mag = 1;
			t.D = (f32)-Dot( t.N, t.p[0] );
			f32 ax = fabsf( t.N.x ), ay = fabsf( t.N.y ), az = fabsf( t.N.z );
			t.ax = ax >= ay && ax >= az ? 0 : ay >= ax && ay >= az ? 1 : 2;
			V3 lo = t.p[0], hi = t.p[0]; for( int k = 1; k < 3; k++ ) for( int c = 0; c < 3; c++ ) { lo[c] = std::min( lo[c], t.p[k][c] ); hi[c] = std::max( hi[c], t.p[k][c] ); }
			for( int c = 0; c < 3; c++ ) t.cen[c] = (f32)(((f64)lo[c] + hi[c]) * 0.5);
			V3 o = Sub( hi, t.cen ); f32 r2 = (f32)Dot( o, o ); t.rad = r2 > 0 ? Rcp( Rsq( r2 ) ) : 0;
			if( t.chart >= 0 ) {
				const Chart &c = C[t.chart]; t.vmin = c.min; f32 oos = (f32)(1.0 / c.lumel);
				V3 v[2] = { { 0, 0, 0 }, { 0, 0, 0 } }; v[0][c.au] = oos * c.su; v[1][c.av] = oos * c.sv; int axis = 3 - c.au - c.av;
				t.m[0] = c.su / c.lumel; t.m[1] = c.sv / c.lumel;
				if( fabsf( t.N[axis] ) < 0.000001f ) { t.org = c.min; t.vec[0] = { 1, 0, 0 }; t.vec[1] = { 0, 1, 0 }; }
				else {
					static const int oV = Opt( "ORG", 0 ), lV = Opt( "LEN", 0 ), vV = Opt( "VEC", 0 ); f32 fD = (f32)(Dot( c.min, t.N ) + t.D); fD = fD / t.N[axis]; t.org = c.min; if( oV == 0 ) t.org[axis] = (f32)((f64)t.org[axis] - fD); else if( oV == 1 ) t.org[axis] = (f32)((f64)t.org[axis] - (Dot( c.min, t.N ) + t.D) / t.N[axis]); else if( oV == 2 ) t.org[axis] = (f32)((f64)t.org[axis] - (f64)(f32)(Dot( c.min, t.N ) + t.D) / t.N[axis]); else t.org[axis] = (f32)((f64)t.org[axis] - ((f64)(f32)Dot( c.min, t.N ) + t.D) / t.N[axis]);
					for( int j = 0; j < 2; j++ ) {
						f32 len = (f32)(1.0 / Dot( v[j], v[j] )); for( int k = 0; k < 3; k++ ) v[j][k] = v[j][k] * len;
						fD = (f32)Dot( v[j], t.N ); fD = fD / t.N[axis]; if( vV == 0 ) v[j][axis] = (f32)((f64)v[j][axis] - fD); else if( vV == 1 ) v[j][axis] = (f32)((f64)v[j][axis] - Dot( v[j], t.N ) / t.N[axis]); else v[j][axis] = (f32)((f64)v[j][axis] - (f64)(f32)Dot( v[j], t.N ) / t.N[axis]); t.vec[j] = v[j];
					}
				}
			}
	}
	void Derive( Tri &t ) { Prep( t, C ); }		// (again, after its corners were changed)
	void Load( const char *f ) {
		FILE *F = fopen( f, "rb" ); if( !F ) { perror( f ); exit( 1 ); } int h[3]; if( fread( h, 4, 3, F ) != 3 ) exit( 1 ); T.resize( h[0] ); nCut = h[1]; C.resize( h[2] );
		nPages = 0;
		for( auto &c : C ) { int a[3]; (void)!fread( a, 4, 3, F ); c.page = a[0]; c.w = a[1]; c.h = a[2]; (void)!fread( &c.lumel, 4, 1, F ); (void)!fread( &c.U, 4, 4, F ); (void)!fread( &c.su, 4, 2, F ); (void)!fread( &c.au, 4, 2, F ); (void)!fread( &c.min, 4, 3, F ); c.w = c.h = 1024; nPages = std::max( nPages, c.page + 1 ); }		// (every page is laid out 1024 x 1024 here, whatever its size)
		for( auto &t : T ) { (void)!fread( t.p, 4, 9, F ); (void)!fread( t.n, 4, 9, F ); (void)!fread( t.e, 4, 3, F ); (void)!fread( &t.vol, 4, 2, F ); (void)!fread( &t.ray, 4, 1, F ); (void)!fread( &t.thru, 4, 1, F ); (void)!fread( &t.obj, 4, 1, F ); }
		fclose( F );
		pw.assign( nPages, 0 ); ph.assign( nPages, 0 ); poff.assign( nPages + 1, 0 );
		for( auto &c : C ) { pw[c.page] = c.w; ph[c.page] = c.h; }
		for( int i = 0; i < nPages; i++ ) poff[i + 1] = poff[i] + pw[i] * ph[i];
		for( auto &t : T ) Prep( t, C );
		LoadObj( f ); BuildTree(); Raster();
	}
	// Placed objects' own pages (<scene>.obj, from the lab lmtools' lmobjpages): laid out on the unmoved mesh, 2 units a lumel. pasm lights them like the volumes' pages, and its one bounce may start from one of them.
	struct ObjTri { Tri t; int c, at; V3 M[4]; }; vector<ObjTri> O; vector<Chart> OC; vector<int> objPage;
	static V3 MulPt( const V3 *M, const V3 &p ) { V3 o; for( int k = 0; k < 3; k++ ) o[k] = (f32)((f64)M[0][k] * p.x + (f64)M[1][k] * p.y + (f64)M[2][k] * p.z + M[3][k]); return o; }
	void LoadObj( const char *f ) {
		FILE *F = fopen( (string( f ) + ".obj").c_str(), "rb" ); if( !F ) return; int nS = 0; (void)!fread( &nS, 4, 1, F );
		auto key = []( const V3 &c ) { return ((int64_t)floor( c.x * 20 + .5 ) * 73856093) ^ ((int64_t)floor( c.y * 20 + .5 ) * 19349663) ^ ((int64_t)floor( c.z * 20 + .5 ) * 83492791); }; std::unordered_multimap<int64_t, int> at; for( size_t i = nCut; i < T.size(); i++ ) at.insert( { key( { (T[i].p[0].x + T[i].p[1].x + T[i].p[2].x) / 3, (T[i].p[0].y + T[i].p[1].y + T[i].p[2].y) / 3, (T[i].p[0].z + T[i].p[1].z + T[i].p[2].z) / 3 } ), (int)i } );
		int nMiss = 0, nAll = 0;
		for( int k = 0; k < nS; k++ ) {
			int h[3], n[2]; f32 lum; V3 M[4]; (void)!fread( h, 4, 3, F ); (void)!fread( &lum, 4, 1, F ); (void)!fread( n, 4, 2, F ); (void)!fread( M, 4, 12, F ); int c0 = OC.size();
			for( int i = 0; i < n[0]; i++ ) { Chart c; c.page = h[0]; c.w = 1024; c.h = h[2]; c.lumel = lum; (void)!fread( &c.U, 4, 4, F ); (void)!fread( &c.su, 4, 2, F ); (void)!fread( &c.au, 4, 2, F ); (void)!fread( &c.min, 4, 3, F ); OC.push_back( c ); }
			if( (int)pw.size() <= h[0] ) { pw.resize( h[0] + 1, 0 ); ph.resize( h[0] + 1, 0 ); nPages = h[0] + 1; } pw[h[0]] = 1024; ph[h[0]] = h[2]; objPage.push_back( h[0] );
			for( int i = 0; i < n[1]; i++ ) {
				ObjTri o; (void)!fread( &o.c, 4, 1, F ); (void)!fread( o.t.p, 4, 9, F ); (void)!fread( o.t.n, 4, 9, F ); if( o.c < 0 ) continue; nAll++; o.c += c0; for( int q = 0; q < 4; q++ ) o.M[q] = M[q]; o.t.chart = o.c;
				V3 w[3]; for( int q = 0; q < 3; q++ ) w[q] = MulPt( M, o.t.p[q] ); V3 N = Cross( Sub( w[1], w[0] ), Sub( w[2], w[0] ) ); V3 c = { (w[0].x + w[1].x + w[2].x) / 3, (w[0].y + w[1].y + w[2].y) / 3, (w[0].z + w[1].z + w[2].z) / 3 }; o.at = -1; f64 bd = 0.05;
				for( int dx = -1; dx <= 1; dx++ ) for( int dy = -1; dy <= 1; dy++ ) for( int dz = -1; dz <= 1; dz++ ) { auto r = at.equal_range( key( { c.x + dx * .05f, c.y + dy * .05f, c.z + dz * .05f } ) ); for( auto it = r.first; it != r.second; ++it ) { const Tri &q = T[it->second]; if( Dot( q.N, N ) <= 0 ) continue; V3 e = { (q.p[0].x + q.p[1].x + q.p[2].x) / 3 - c.x, (q.p[0].y + q.p[1].y + q.p[2].y) / 3 - c.y, (q.p[0].z + q.p[1].z + q.p[2].z) / 3 - c.z }; f64 d = sqrt( Dot( e, e ) ); if( d < bd ) { bd = d; o.at = it->second; } } }
				if( o.at < 0 ) { nMiss++; continue; }
				for( int q = 0; q < 3; q++ ) { V3 m = o.t.n[q]; for( int z = 0; z < 3; z++ ) o.t.n[q][z] = (f32)((f64)M[0][z] * m.x + (f64)M[1][z] * m.y + (f64)M[2][z] * m.z); } Prep( o.t, OC ); O.push_back( o );
			}
		}
		fclose( F ); if( nMiss ) fprintf( stderr, "%d of %d object triangles without a caster\n", nMiss, nAll ); poff.assign( nPages + 1, 0 ); for( int i = 0; i < nPages; i++ ) poff[i + 1] = poff[i] + pw[i] * ph[i];
	}
	// pasm's own ray tree: 14-sided boxes over every triangle in its order, cut at the mean of the middles along the longest axis; its test of a ray against a box
	// lets some rays through that pass exactly along an edge, so it is copied to the last bit...
	struct KNode { f32 lo[7], hi[7]; int l = -1, r = -1; vector<int> t; };
	vector<KNode> kd;
	static f32 Axis( const V3 &p, int i ) { const f32 q = 0.577350269f; if( i < 3 ) return p[i]; f32 b = i == 3 || i == 4 ? q : -q, c = i == 3 || i == 6 ? q : -q; return (f32)((f64)p.x * q + (f64)p.y * b + (f64)p.z * c); }
	static f32 AxisS( const V3 &p, int i ) { static const int m = getenv( "DOT" ) ? atoi( getenv( "DOT" ) ) : 0; if( i < 3 ) return p[i]; if( m == 0 ) return Axis( p, i ); const f32 q = 0.577350269f; f32 b = i == 3 || i == 4 ? q : -q, c = i == 3 || i == 6 ? q : -q; volatile f32 X = p.x * q, Y = p.y * b, Z = p.z * c; if( m == 1 ) { volatile f32 t = X + Y; return t + Z; } if( m == 2 ) { volatile f32 t = Y + Z; return t + X; } volatile f32 t = X + Z; return t + Y; }
	void BuildTree() {
		kd.clear(); kd.reserve( T.size() * 2 + 2 ); kd.push_back( {} ); vector<std::array<f32, 21>> iv( T.size() ); for( size_t i = 0; i < T.size(); i++ ) for( int k = 0; k < 3; k++ ) for( int j = 0; j < 7; j++ ) iv[i][k * 7 + j] = Axis( T[i].p[k], j );
		vector<int> all( T.size() ); for( size_t i = 0; i < T.size(); i++ ) all[i] = i; Grow( 0, all, iv );
	}
	void Grow( int n, vector<int> &t, const vector<std::array<f32, 21>> &iv ) {
		f32 av[3] = { 0, 0, 0 }, cl[3] = { 1e30f, 1e30f, 1e30f }, ch[3] = { -1e30f, -1e30f, -1e30f };
		for( int i = 0; i < 7; i++ ) { f32 lo = 1e30f, hi = -1e30f; for( int q : t ) { if( i < 3 ) { f32 c = T[q].cen[i]; av[i] = (f32)((f64)av[i] + c); cl[i] = std::min( cl[i], c ); ch[i] = std::max( ch[i], c ); } for( int k = 0; k < 3; k++ ) { lo = std::min( lo, iv[q][k * 7 + i] ); hi = std::max( hi, iv[q][k * 7 + i] ); } } if( lo == hi ) { lo = lo - 0.005f; hi = hi + 0.005f; } kd[n].lo[i] = lo; kd[n].hi[i] = hi; if( i < 3 ) av[i] = av[i] / (f32)t.size(); }
		if( t.size() < 12 ) { kd[n].t = t; return; }
		f32 v[3]; for( int c = 0; c < 3; c++ ) v[c] = ch[c] - cl[c]; int ax = v[0] > v[1] && v[0] > v[2] ? 0 : v[1] > v[0] && v[1] > v[2] ? 1 : 2; vector<int> A, B; for( int q : t ) (T[q].cen[ax] < av[ax] ? A : B).push_back( q ); if( A.empty() || B.empty() ) { kd[n].t = t; return; }
		int l = kd.size(); kd.push_back( {} ); kd.push_back( {} ); kd[n].l = l; kd[n].r = l + 1; t.clear(); t.shrink_to_fit(); Grow( l, A, iv ); Grow( l + 1, B, iv );
	}
	static bool RayBox( const f32 *s, const f32 *e, const KNode &N ) {
		f32 mx = 1, mn = 0;
		for( int i = 0; i < 7; i++ ) {
			f32 S = s[i], E = e[i], lo = N.lo[i], hi = N.hi[i];
			if( E < S ) {
				if( E > hi || S < lo ) return false; f32 d = S - E; if( fabsf( d ) < 0.0001f ) continue; f32 inv = Inv( d );
				if( E < lo ) { f32 w = (f32)(((f64)S - lo) * inv); if( w < mx ) mx = w; } if( S > hi ) { f32 w = (f32)(((f64)S - hi) * inv); if( w > mn ) mn = w; }
			} else {
				if( E < lo || S > hi ) return false; f32 d = E - S; if( fabsf( d ) < 0.0001f ) continue; f32 inv = Inv( d );
				if( E > hi ) { f32 w = (f32)(((f64)hi - S) * inv); if( w < mx ) mx = w; } if( S < lo ) { f32 w = (f32)(((f64)lo - S) * inv); if( w > mn ) mn = w; }
			}
			if( mn > mx ) return false;
		}
		return true;
	}
	static f32 Inv( f32 d ) { static const int m = getenv( "INV" ) ? atoi( getenv( "INV" ) ) : 1; return m ? Rcp( d ) : 1.0f / d; }
	// The light that gets from s to e: pasm's RayTrace (nKind 0 point/spot, 1 directional, 2 sky, 3 bounce, 4 the vertices' own bounce)...
	f32 Ray( int nOrig, const V3 &s, const V3 &e, int nKind ) const {
		V3 d = Sub( e, s ); f32 eps = nKind == 1 ? 0.5f : nKind == 2 ? 0.0001f : 0.001f, mx = nKind >= 3 ? 0.99f : 1.0f; bool bDir = nKind == 1; f32 ret = 1;
		const Tri &O = T[nOrig]; f32 iS[7], iE[7]; V3 E2 = e; if( bDir ) for( int c = 0; c < 3; c++ ) { f32 m = d[c] * 100000000.f; E2[c] = m + s[c]; } for( int c = 0; c < 7; c++ ) { iS[c] = AxisS( s, c ); iE[c] = AxisS( E2, c ); }
		int st[256], sp = 0; st[sp++] = 0;
		while( sp ) {
			const KNode &N = kd[st[--sp]]; if( !RayBox( iS, iE, N ) ) continue;
			if( N.l >= 0 ) { st[sp++] = N.l; st[sp++] = N.r; continue; }
			for( int i : N.t ) {
				const Tri &t = T[i]; if( !t.ray || (t.thru >= 1 && !(t.thru == 2 && nKind == 2) && nKind != 4) ) continue;
				f64 den = Dot( t.N, d ); f32 fden = (f32)den; if( !fden ) continue;
				f32 dist = (f32)((f64)t.D + (f64)t.N.x * s.x + (f64)t.N.y * s.y + (f64)t.N.z * s.z); f32 u = (f32)(-(f64)dist / fden); static const int uV = Opt( "UUU", 2 ); if( uV == 1 ) u = (f32)(-((f64)t.D + (f64)t.N.x * s.x + (f64)t.N.y * s.y + (f64)t.N.z * s.z) / fden); else if( uV == 2 ) u = (f32)(-((f64)t.D + (f64)t.N.x * s.x + (f64)t.N.y * s.y + (f64)t.N.z * s.z) / den); else if( uV == 3 ) u = (f32)(-(f64)dist / den);
				if( !(u >= eps && fabsf( dist ) > 0.1f && (u < mx || bDir)) ) continue;
				if( t.e[0] == nOrig || t.e[1] == nOrig || t.e[2] == nOrig ) { if( Dot( O.N, O.N ) > 0.7071f ) continue; }
				int k = 0; for( ; k < 3; k++ ) { V3 v = Sub( t.p[k], O.p[0] ); if( fabs( Dot( v, O.N ) ) > 0.001f ) break; } if( k == 3 ) continue;
				static const int pm = getenv( "PNT" ) ? atoi( getenv( "PNT" ) ) : 1; V3 p; for( int c = 0; c < 3; c++ ) p[c] = pm == 1 ? d[c] * u + s[c] : (f32)((f64)d[c] * u + s[c]);		// (SSE: single precision, twice rounded)
				V3 o = Sub( t.cen, p ); if( Dot( o, o ) > (f64)t.rad * t.rad ) continue;
				if( !Inside( t, p ) ) continue;
				if( nKind == 4 ) return 0;		// (the vertices' own bounce asks for no mask: any triangle stops it)
				if( t.thru == 2 ) return 0;		// (a mask whose file pasm can't find: its colour is what the stack held, which lets lamps, the sun and the bounce through whole and stops the sky)
				if( t.thru > 0 ) { ret *= t.thru; continue; }
				return 0;
			}
		}
		return ret;
	}
	static bool Inside( const Tri &t, const V3 &p ) {
		int a = t.ax == 0 ? 1 : 0, b = t.ax == 2 ? 1 : 2; f32 d[3]; static const int m = getenv( "INS" ) ? atoi( getenv( "INS" ) ) : 1;
		for( int k = 0; k < 3; k++ ) { const V3 &A = t.p[k], &B = t.p[(k + 1) % 3]; if( m == 0 ) { volatile f32 u = p[a] - A[a], v = A[b] - B[b], w = p[b] - A[b], x = B[a] - A[a]; volatile f32 q = u * v, r = w * x; d[k] = q + r; } else if( m == 2 ) d[k] = (f32)(((long double)p[a] - A[a]) * ((long double)A[b] - B[b]) + ((long double)p[b] - A[b]) * ((long double)B[a] - A[a])); else d[k] = (f32)(((f64)p[a] - A[a]) * ((f64)A[b] - B[b]) + ((f64)p[b] - A[b]) * ((f64)B[a] - A[a])); }
		if( d[0] < 0.00001f && d[1] < 0.00001f && d[2] < 0.00001f ) return true;
		return d[0] > -0.00001f && d[1] > -0.00001f && d[2] > -0.00001f;
	}
	int rOnly = -1;		// (one triangle by itself, whoever owns its texels: X alone is filled)
	void Raster() {
		X.clear(); if( rOnly < 0 ) own.assign( poff[nPages], -1 ); int dm = -1;
		static int mnx[2100], mxx[2100];
		for( int i = std::max( 0, rOnly ); i < (rOnly < 0 ? nCut + (int)O.size() : rOnly + 1); i++ ) {
			const ObjTri *ob = i >= nCut ? &O[i - nCut] : nullptr; const Tri &t = ob ? ob->t : T[i]; if( t.chart < 0 ) continue; const Chart &c = ob ? OC[t.chart] : C[t.chart]; int W = c.w, H = c.h; f32 co[4][2];
			f32 LX = (f32)c.U, LY = (f32)c.V;
			for( int k = 0; k < 3; k++ ) {
				V3 d = Sub( t.p[k], t.vmin ); f32 s = (f32)((f64)d[c.au] * t.m[0] + LX + 0.5), q = (f32)((f64)d[c.av] * t.m[1] + LY + 0.5);
				if( s > W ) s = W - 0.5f; if( s < 0 ) s = 0; if( q > H ) q = H - 0.5f; if( q < 0 ) q = 0; co[k][0] = s; co[k][1] = q;
			}
			co[3][0] = co[0][0]; co[3][1] = co[0][1]; int miny = H, maxy = 0; for( int k = 0; k <= H; k++ ) { mnx[k] = W; mxx[k] = 0; }
			for( int k = 0; k < 3; k++ ) {
				f32 xf = co[k][0], yf = co[k][1], dx = (f32)((f64)co[k + 1][0] - xf), dy = (f32)((f64)co[k + 1][1] - yf); const f32 tiny = 1e-7f; if( std::max( fabsf( dx ), fabsf( dy ) ) < tiny ) continue;
				int x = (int)xf, y = (int)yf; miny = std::min( miny, y ); maxy = std::max( maxy, y );
				auto put = [&] { if( x < mnx[y] ) mnx[y] = x; if( x > mxx[y] ) mxx[y] = x; };
				if( fabsf( dx ) > fabsf( dy ) ) {
					f64 fr; int inc; if( dx > 0 ) { fr = (yf + ((f64)(f32)floor( xf ) - xf) * dy / dx); inc = 1; } else { fr = (yf + ((f64)(f32)floor( xf ) + 1 - xf) * dy / dx); inc = -1; }
					f32 st = (f32)((f64)dy / fabsf( dx ));
					for( ;; ) { put(); if( x == (int)co[k + 1][0] || x < 0 || x > W ) break; fr = fr + st;
						if( dy > 0 ) { if( fr > (f64)y + 1.0 ) { y++; put(); } } else if( fr < y ) { y--; put(); } x += inc; }
				} else {
					f64 fr; int inc; if( dy > 0 ) { fr = (xf + ((f64)(f32)floor( yf ) - yf) * dx / dy); inc = 1; } else if( dy < 0 ) { fr = (xf + ((f64)(f32)floor( yf ) + 1 - yf) * dx / dy); inc = -1; } else { fr = xf; inc = 0; }
					f32 st = dy ? (f32)((f64)dx / fabsf( dy )) : 0;
					for( ;; ) { put(); if( y == (int)co[k + 1][1] || y < 0 || y > H ) break; fr = fr + st;
						if( dx > 0 ) { if( fr > (f64)x + 1.0 ) { x++; put(); } } else if( fr < x ) { x--; put(); } y += inc; }
				}
			}
			int y0 = std::max( 0, miny ), y1 = std::min( maxy, H - 1 );
			V3 wp0 = t.p[0], wp1 = t.p[1], wp2 = t.p[2]; if( ob ) { wp0 = MulPt( ob->M, wp0 ); wp1 = MulPt( ob->M, wp1 ); wp2 = MulPt( ob->M, wp2 ); } V3 e2 = Sub( wp2, wp0 ), e1 = Sub( wp1, wp0 ); const V3 &wN = ob ? T[ob->at].N : t.N; f32 wmag = ob ? T[ob->at].mag : t.mag;
			for( int y = y0; y <= y1; y++ ) for( int x = std::max( 0, mnx[y] ); x <= std::min( mxx[y], W - 1 ); x++ ) {
				dm = -1; int &o = rOnly < 0 ? own[poff[c.page] + y * W + x] : dm; if( bCov ) cov.push_back( { poff[c.page] + y * W + x, i } ); if( o >= 0 ) continue; o = (int)X.size();
				Texel q; q.page = c.page; q.x = x; q.y = y; q.tri = ob ? ob->at : i;
				f32 s = (f32)((f64)x - LX); for( int k = 0; k < 3; k++ ) q.pos[k] = (f32)((f64)t.org[k] + (f64)s * t.vec[0][k]);
				f32 s1 = s; s = (f32)((f64)y - LY); for( int k = 0; k < 3; k++ ) q.pos[k] = (f32)((f64)q.pos[k] + (f64)s * t.vec[1][k]); static const int pV = Opt( "POS", 0 ); if( pV ) for( int k = 0; k < 3; k++ ) q.pos[k] = (f32)((f64)t.org[k] + (f64)s1 * t.vec[0][k] + (f64)s * t.vec[1][k]);
				if( ob ) { q.pos = MulPt( ob->M, q.pos ); }
				V3 v0 = Sub( q.pos, wp0 ), u = Cross( v0, e2 ); for( int k = 0; k < 3; k++ ) u[k] = u[k] * wmag; f32 fS = (f32)Dot( u, wN ); fS = fS < 0 ? 0 : fS > 1 ? 1 : fS;
				u = Cross( e1, v0 ); for( int k = 0; k < 3; k++ ) u[k] = u[k] * wmag; f32 fT = (f32)Dot( u, wN ); fT = fT < 0 ? 0 : fT > 1 ? 1 : fT;
				f32 fR = (f32)(1.0 - ((f64)fS + fT)); fR = fR < 0 ? 0 : fR > 1 ? 1 : fR;
				V3 n; for( int k = 0; k < 3; k++ ) n[k] = (f32)((f64)t.n[0][k] * fR + (f64)t.n[1][k] * fS + (f64)t.n[2][k] * fT);
				n = { -n.x, -n.y, -n.z }; f32 m2 = (f32)Dot( n, n );
				if( m2 > 0.0001f ) { f32 m = (f32)(1.0 / (f32)sqrt( (f64)m2 )); for( int k = 0; k < 3; k++ ) n[k] = n[k] * m; } else n = { 0, 1, 0 };
				q.nrm = n; X.push_back( q );
			}
		}
	}
};
// A light's numbers as pasm holds them...
static inline void Setup( Light &l ) {
	l.vcol = { l.col.x * l.intens, l.col.y * l.intens, l.col.z * l.intens };
	if( l.type == 2 ) { l.I = 1; l.oor2 = 1e7f; return; }
	l.oor2 = Rcp( l.radius * l.radius ); f32 r = l.oor2 > 0.00001f ? Rsq( l.oor2 ) : 500.0f; l.I = 2.85f * r;
	if( l.type == 0 ) { l.I = (f32)((f64)l.I * 20.0); l.ca = (f32)cos( (f64)l.outer * 0.5 ); l.cs = (f32)(1.0 / (cos( (f64)l.inner * 0.5 ) - cos( (f64)l.outer * 0.5 ))); }
}
static inline bool InRange( const Light &l, const Texel &x ) { if( l.type == 2 ) return true; f32 E = l.I * 2; return fabsf( l.pos.x - x.pos.x ) < E && fabsf( l.pos.y - x.pos.y ) < E && fabsf( l.pos.z - x.pos.z ) < E; }
// Its energy at a texel, before its colour (pasm's E; 0 outside its box or in shadow)...
static inline f32 Direct( const Scene &S, const Light &l, const Texel &x ) {
	const f64 PI = 3.14159265358979323846f; f32 F, H;
	if( l.type == 2 ) {
		f32 a1 = (f32)Dot( l.dir, x.nrm ); if( a1 <= 0 ) return 0;
		V3 e = Sub( x.pos, l.dir ); H = S.Ray( x.tri, x.pos, e, 1 ); if( !H ) return 0; F = a1 * H;
	} else {
		if( !InRange( l, x ) ) return 0;
		V3 V = Sub( l.pos, x.pos ); f32 R = (f32)sqrt( Dot( V, V ) ); if( R ) { V.x = V.x / R; V.y = V.y / R; V.z = V.z / R; }
		f32 a1 = (f32)-Dot( V, x.nrm ); if( R && a1 <= 0 ) return 0;
		f32 Sp = 1; if( l.type == 0 ) { f32 as = (f32)-Dot( V, l.dir ); if( as <= 0 ) return 0; Sp = (f32)(((f64)as - l.ca) * l.cs); Sp = Sp > 0 ? Sp < 1 ? Sp : 1 : 0; if( Sp <= 0 ) return 0; }
		H = S.Ray( x.tri, x.pos, l.pos, 0 ); if( !H ) return 0;
		F = R ? (f32)(((f64)a1 * H) / (PI * R * R)) : 1; if( l.type == 0 ) F = F * Sp;
	}
	F = F > 0 ? F : 0; return l.I * F;
}
static const f32 ICO[27][3] = {
	{ 0.0000f, 0.0000f, 1.0000f }, { 0.5257f, 0.0000f, 0.8507f }, { 0.1625f, 0.5000f, 0.8507f }, { -0.4253f, 0.3090f, 0.8507f },
	{ -0.4253f, -0.3090f, 0.8507f }, { 0.1625f, -0.5000f, 0.8507f }, { 0.8944f, 0.0000f, 0.4472f }, { 0.2764f, 0.8507f, 0.4472f },
	{ -0.7236f, 0.5257f, 0.4472f }, { -0.7236f, -0.5257f, 0.4472f }, { 0.2764f, -0.8507f, 0.4472f }, { 0.6882f, 0.5000f, 0.5257f },
	{ -0.2629f, 0.8090f, 0.5257f }, { -0.8507f, -0.0000f, 0.5257f }, { -0.2629f, -0.8090f, 0.5257f }, { 0.6882f, -0.5000f, 0.5257f },
	{ 0.9511f, 0.3090f, 0.0000f }, { 0.5878f, 0.8090f, 0.0000f }, { -0.0000f, 1.0000f, 0.0000f }, { -0.5878f, 0.8090f, 0.0000f },
	{ -0.9511f, 0.3090f, 0.0000f }, { -0.9511f, -0.3090f, 0.0000f }, { -0.5878f, -0.8090f, 0.0000f }, { 0.0000f, -1.0000f, 0.0000f },
	{ 0.5878f, -0.8090f, 0.0000f }, { 0.9511f, -0.3090f, 0.0000f }, { 0.0000f, 0.0000f, 0.0000f } };
// What each sky direction gives a texel (cosine x light through)...
static inline void SkyF( const Scene &S, const Texel &x, f32 *F ) {
	for( int k = 0; k < 26; k++ ) {
		V3 V = { ICO[k][0], ICO[k][2], ICO[k][1] }; f32 a = (f32)-Dot( V, x.nrm ); F[k] = 0; if( a <= 0 ) continue;
		V3 e; for( int c = 0; c < 3; c++ ) { e[c] = V[c] * 10000.0f; e[c] = (f32)((f64)e[c] + x.pos[c]); }
		f32 H = S.Ray( x.tri, x.pos, e, 2 ); if( H ) F[k] = a * H;
	}
}
struct Sky { f32 h[3], z[3], intens; };
struct Rgb { f32 r, g, b; };
static inline void SkyColor( const Sky &s, int k, f32 *c ) { f32 y = ICO[k][2]; for( int i = 0; i < 3; i++ ) { f32 d = (f32)((f64)s.z[i] - s.h[i]); d = d * y; d = (f32)((f64)d + s.h[i]); c[i] = d < 0 ? 0 : d > 1 ? 1 : d; } }
static inline void AddSky( const Sky &s, const f32 *F, Rgb &o, f32 col[27][3] ) {
	f32 mul = (f32)((f64)s.intens * (1.0f / 26.0f));
	for( int k = 0; k < 26; k++ ) if( F[k] > 0 ) { f32 E = mul * F[k]; o.r = (f32)((f64)o.r + (f64)E * col[k][0]); o.g = (f32)((f64)o.g + (f64)E * col[k][1]); o.b = (f32)((f64)o.b + (f64)E * col[k][2]); }
}
static inline vector<Light> ReadLights( const char *f ) {
	vector<Light> L; FILE *F = fopen( f, "r" ); if( !F ) { perror( f ); exit( 1 ); } char b[1024], nm[256];
	while( fgets( b, sizeof b, F ) ) { Light l; if( sscanf( b, "%255s %d %f %f %f %f %f %f %f %f %f %f %f %f %f %x %d", nm, &l.type, &l.pos.x, &l.pos.y, &l.pos.z, &l.dir.x, &l.dir.y, &l.dir.z, &l.radius, &l.col.x, &l.col.y, &l.col.z, &l.intens, &l.inner, &l.outer, &l.flags, &l.motif ) != 17 ) continue; l.name = nm; Setup( l ); L.push_back( l ); }
	fclose( F ); return L;
}
// The bounce shot: the brightest texel (first in raster order), out to every other...
static inline int Bounce( const Scene &S, vector<Rgb> &I, const vector<Rgb> &Rad, vector<f32> *pE = nullptr, int nForce = -1 ) {
	const f64 PI = 3.14159265358979323846f; int b = -1; f32 m = 0;
	for( int i = 0; i < (int)Rad.size(); i++ ) { f32 v = (f32)((f64)Rad[i].r + Rad[i].g + Rad[i].b); if( v > m ) { m = v; b = i; } }
	if( nForce >= 0 ) b = nForce; if( b < 0 ) return -1;
	const Texel &B = S.X[b]; Rgb R = Rad[b]; if( pE ) pE->assign( I.size(), 0 );
	ParFor( (int)I.size(), 4096, [&]( int i ) {
		const Texel &x = S.X[i]; if( i == b ) return; V3 V = Sub( B.pos, x.pos ); if( V.x == 0 && V.y == 0 && V.z == 0 ) return;
		f32 m2 = (f32)Dot( V, V ); f32 r = Rcp( Rsq( m2 ) ), inv = Rcp( r );		// (the rough reciprocal and root, as pasm)
		V3 U = { V.x * inv, V.y * inv, V.z * inv }; f32 a1 = (f32)-Dot( U, B.nrm ), a2 = (f32)Dot( U, x.nrm ); (void)a2;
		f32 q = (f32)((f64)a1 * a2); if( q <= 0 ) return;
		f32 H = S.Ray( B.tri, B.pos, x.pos, 3 ); if( !H ) return;
		f32 F = (f32)(((f64)a1 * a2 * H) * Rcp( (f32)(PI * r * r) )); F = F > 0 ? F : 0; F = F < 1 ? F : 1;
		if( pE ) (*pE)[i] = F;
		I[i].r = (f32)((f64)I[i].r + (f64)F * R.r); I[i].g = (f32)((f64)I[i].g + (f64)F * R.g); I[i].b = (f32)((f64)I[i].b + (f64)F * R.b);
	} );
	return b;
}
static inline void Bytes( const Rgb &c, uint8_t *o ) {		// blue, green, red, as in the TGA
	f32 v[3] = { c.b, c.g, c.r }; f32 m = (f32)sqrt( (f64)v[0] * v[0] + (f64)v[1] * v[1] + (f64)v[2] * v[2] ); if( m > 2.0f ) { m = 2.0f / m; for( f32 &q : v ) q = q * m; }
	for( int k = 0; k < 3; k++ ) { f32 q = v[k] < 0 ? 0 : v[k] > 1 ? 1 : v[k]; o[k] = (uint8_t)((f64)q * 255.0); }
}
static inline void Finish( vector<uint8_t> &P, int W, int H, const int *amb ) {		// GrowData, BlurFilter, ApplyMinRGB on a page of BGR0
	auto lit = []( const uint8_t *p ) { return p[0] || p[1] || p[2]; };
	vector<uint8_t> O = P; vector<int> todo; for( int i = 0; i < W * H; i++ ) if( !lit( &O[i * 4] ) ) todo.push_back( i );
	for( int it = 0; it < 9; it++ ) {
		vector<int> next; vector<std::pair<int, int>> set;
		for( int i : todo ) { int x = i % W, y = i / W, s = -1; if( x > 0 && lit( &O[(i - 1) * 4] ) ) s = i - 1; else if( x < W - 1 && lit( &O[(i + 1) * 4] ) ) s = i + 1; else if( y > 0 && lit( &O[(i - W) * 4] ) ) s = i - W; else if( y < H - 1 && lit( &O[(i + W) * 4] ) ) s = i + W; if( s >= 0 ) set.push_back( { i, s } ); else next.push_back( i ); }
		vector<uint32_t> v( set.size() ); for( size_t k = 0; k < set.size(); k++ ) memcpy( &v[k], &O[set[k].second * 4], 4 ); for( size_t k = 0; k < set.size(); k++ ) memcpy( &O[set[k].first * 4], &v[k], 4 ); todo.swap( next );
	}
	for( int y = 0; y < H; y++ ) for( int x = 0; x < W; x++ ) {
		int i = y * W + x; uint8_t *p = &P[i * 4]; memcpy( p, &O[i * 4], 4 ); if( !lit( p ) ) { for( int k = 0; k < 3; k++ ) p[k] = std::max<int>( p[k], amb[2 - k] ); continue; }
		int s[3] = { 0, 0, 0 }, n = 0; for( int dy = -1; dy <= 1; dy++ ) for( int dx = -1; dx <= 1; dx++ ) { int X = std::min( std::max( x + dx, 0 ), W - 1 ), Y = std::min( std::max( y + dy, 0 ), H - 1 ); const uint8_t *q = &O[(Y * W + X) * 4]; if( lit( q ) ) { n++; for( int k = 0; k < 3; k++ ) s[k] += q[k]; } }
		f32 m = 1.0f / n; for( int k = 0; k < 3; k++ ) { p[k] = (uint8_t)(f32)((f64)s[k] * m); p[k] = std::max<int>( p[k], amb[2 - k] ); }
	}
}

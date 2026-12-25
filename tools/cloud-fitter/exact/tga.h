#pragma once
#include "bake.h"
static vector<uint8_t> ReadTga( const char *f, int &w, int &h ) { FILE *F = fopen( f, "rb" ); w = h = 0; vector<uint8_t> d; if( !F ) return d; uint8_t b[18]; (void)!fread( b, 1, 18, F ); w = b[12] | b[13] << 8; h = b[14] | b[15] << 8; d.resize( w * h * 4 ); (void)!fread( d.data(), 1, d.size(), F ); fclose( F ); return d; }
static Sky ReadSky( const char *f ) {
	Sky s; memset( &s, 0, sizeof s ); FILE *F = fopen( f, "r" ); char b[1024]; const char *n[6] = { "horiz_red", "horiz_green", "horiz_blue", "zenith_red", "zenith_green", "zenith_blue" };
	while( fgets( b, sizeof b, F ) ) { if( b[0] == '#' ) continue; char *e = strchr( b, '=' ); if( !e ) continue; f32 x = (f32)atof( e + 1 ); for( int k = 0; k < 6; k++ ) if( strstr( b, n[k] ) ) (k < 3 ? s.h[k] : s.z[k - 3]) = x / 255.0f; if( strstr( b, "skylight_intens" ) ) s.intens = x; }
	fclose( F ); return s;
}

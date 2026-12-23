//////////////////////////////////////////////////////////////////////////////////////
// LightData.cs - a world's lightmap data that the master file doesn't hold, taken from
//   a source .wld, as the stored answer worlds --recover reads (Recovered\<world>.txt).
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// lmdata <retail mst> <world> <source .wld> <out .txt> [-note <text>] [-tris "<apetris arguments>"]...
//        [-samples n] [-artblack [-artfrom <another source .wld>]...] [-turns]
//   What the source has for the bake that a decompile of the master alone lacks:
//   - its lightmap-only lights (pasm strips them), a line each, in the source's order;
//   - "#! light ..." for a light the compiled world keeps whose lightmap flags it lost;
//   - "#! clear ..." for each world material / placed object the source keeps from
//     blocking (LightBlock.SourceOff: *nolmblock, *nolmuse);
//   - "#! area ..." for each world material's area light;
//   - "#! vertrad ..." / "#! novertrad ..." for each unlit world material that is / is not
//     vertex radiosity lit in the source where the decompiler, going by its colours, has
//     it the other way;
//   - "#! colors <segment> <first vertex> <rrggbb>[*count] ..." for the art's colours of
//     the vertex radiosity vertices (the compiled world holds the baked ones instead),
//     found in the source by place;
//   - "#! aid ..." for each line of the source's .aid the measured .aid doesn't have;
//   - "#! apetris ..." for each -tris given (a triangle edit made to the source by hand);
//   - with -turns, "#! turnfold" and "#! apetris -turn ..." for each two-sided lightmapped triangle
//     the decompile keeps by its back face where the source has the front (TurnLines);
//   - "#! order ..." the source's triangle order as the compiled triangles, and "#! mtlorder
//     <volume>.<material>=<place> ..." each compiled material's kind place in it (where the
//     source's walk first met its material kind: pasm's material order in every volume).
//   -artblack: the source is a decompiled world, whose vertex radiosity vertices hold
//   retail's baked colours where the art's were: they are taken as black, which is what
//   the designers gave such surfaces (99.2% of them in the campaign sources), or with
//   -artfrom as that source has them at the same place and texture (a campaign level
//   sharing the geometry), black where it has nothing.
//   The source is a designer's export (the campaign worlds) or a recovered world with
//   fitted lights (the multiplayer worlds): the same rules serve both.
// lmdata <retail mst> <world> <source .wld> -against <other .wld>
//   The same comparison with another .wld (and its .aid) in the master-only decompile's
//   place, nothing written: all zeros when the other holds the source's bake inputs.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/18/26 3DS port    Created.
// 11/28/26 3DS port    "#! mtlorder": materials of a volume in their kinds' order (ApplyOrder).
// 11/28/26 3DS port    -turns, turnlines: two-sided faces kept by their fronts (fix4, worker 4).
// 11/29/26 3DS port    "#! order": faces and backs matched by winding, cut pieces by the facing source triangle (worker 1).
// 11/29/26 3DS port    "#! order": a piece's parent holds all its corners; a parent's pieces in pasm's fan order (fix7, worker 1).
// 12/01/26 unpasm      The shipping build: only what applies a data file is kept.
// 12/10/26 unpasm      From the development unpasm (12/09): "#! u1tag" (TagUnlitSlot), "#! backs" (WriteBacks), "#! orderwind".
// 12/11/26 unpasm      One source for unpasm and lmtools: lmdata and the commands beside it behind LMTOOLS; unpasm keeps what
//                      applies a data file.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Unpasm {

	static class LmData {
		static readonly CultureInfo IC = CultureInfo.InvariantCulture;

		// The light flags the bake reads (LIGHTMAP_ONLY, LIGHTMAP, UNIQUE_LIGHTMAP)...
		const uint LM_FLAGS = 0x70;

#if LMTOOLS
		static string _F( float f ) { return f.ToString( "R", IC ); }

#endif
		static double _Dist( Vec3 a, Vec3 b ) {
			double dx = a.X - b.X, dy = a.Y - b.Y, dz = a.Z - b.Z;
			return Math.Sqrt( dx * dx + dy * dy + dz * dz );
#if LMTOOLS
		}

		// A light as a lights-file line (LightsFile.ParseLights reads it back)...
		public static string Line( ApeLight l, uint nFlags ) {
			string sName = string.IsNullOrEmpty( l.Name ) ? "\\e" : l.Name.Replace( " ", "\\s" );
			if( sName.StartsWith( "#" ) ) sName = "\\h" + sName.Substring( 1 );
			StringBuilder s = new StringBuilder();
			s.AppendFormat( IC, "{0} {1} {2} {3} {4} {5} {6} {7} {8} {9} {10} {11} {12}", sName, l.Type, _F( l.Sphere.Pos.X ), _F( l.Sphere.Pos.Y ), _F( l.Sphere.Pos.Z ),
				_F( l.Dir.X ), _F( l.Dir.Y ), _F( l.Dir.Z ), _F( l.Sphere.Radius ), _F( l.Color.X ), _F( l.Color.Y ), _F( l.Color.Z ), _F( l.Intensity ) );
			if( l.Type == 0 ) s.AppendFormat( IC, " {0} {1}", _F( l.SpotInner ), _F( l.SpotOuter ) );
			if( nFlags != 0x30 ) s.AppendFormat( IC, " flags=0x{0:x}", nFlags );
			if( l.LightID != 0xffff ) s.AppendFormat( IC, " id={0}", l.LightID );
			if( l.MotifID != 0 ) s.AppendFormat( IC, " motif={0}", l.MotifID );
			return s.ToString();
		}

		// The light of b that a is: its type, at its place (a sun: along its direction; an ambient: any); -1 if none...
		static int _Match( ApeLight a, List<ApeLight> b, bool[] abUsed ) {
			int nBest = -1; double fBest = 1e9;
			for( int i = 0; i < b.Count; i++ ) {
				if( abUsed[i] || b[i].Type != a.Type || (b[i].Flags & 0x10) != 0 ) continue;
				double d = a.Type == 3 ? _Dist( a.Color, b[i].Color ) : a.Type == 2 ? _Dist( a.Dir, b[i].Dir ) * 50 : _Dist( a.Sphere.Pos, b[i].Sphere.Pos );
				if( d < 0.05 && d < fBest ) { fBest = d; nBest = i; }
			}
			return nBest;
		}

		static bool _SameValues( ApeLight a, ApeLight b ) {
			return Math.Abs( a.Sphere.Radius - b.Sphere.Radius ) < 0.05 && _Dist( a.Color, b.Color ) < 0.01 && Math.Abs( a.Intensity - b.Intensity ) < 0.01
				&& (a.Type != 0 || (Math.Abs( a.SpotInner - b.SpotInner ) < 0.002 && Math.Abs( a.SpotOuter - b.SpotOuter ) < 0.002 && _Dist( a.Dir, b.Dir ) < 0.002));
		}

		static Dictionary<string, string> _AidKeys( string sText ) {
			var D = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );
			foreach( string sRaw in sText.Split( '\n' ) ) {
				string s = sRaw.Trim();
				int n = s.IndexOf( '=' );
				if( s.Length == 0 || s.StartsWith( "#" ) || n <= 0 ) continue;
				D[s.Substring( 0, n ).Trim()] = s.Substring( n + 1 ).Trim();
			}
			return D;
#endif
		}

		// The .aid text with the stored lines in: a key the text has is given the stored value, others are added...
		public static string ApplyAid( string sText, List<string> Stored ) {
			if( Stored == null || Stored.Count == 0 ) return sText;
			List<string> Lines = sText.Replace( "\r\n", "\n" ).TrimEnd( '\n' ).Split( '\n' ).ToList();
			bool bNoted = false;
			foreach( string s in Stored ) {
				int n = s.IndexOf( '=' );
				if( n <= 0 ) continue;
				string sKey = s.Substring( 0, n ).Trim();
				int i = Lines.FindIndex( x => !x.TrimStart().StartsWith( "#" ) && x.Contains( "=" ) && x.Substring( 0, x.IndexOf( '=' ) ).Trim().Equals( sKey, StringComparison.OrdinalIgnoreCase ) );
				if( i >= 0 ) { Lines[i] = s; continue; }
				if( !bNoted ) { Lines.Add( "# From the world's stored answer (unpasm lmdata):" ); bNoted = true; }
				Lines.Add( s );
			}
			return string.Join( "\r\n", Lines ) + "\r\n";
		}

		// The stored changes to lights the compiled world keeps: "<type> <x> <y> <z> or=0x.. | clear=0x.. | remove"...
		public static void ApplyLightFixes( ApeFile f, List<string> Fixes ) {
			if( Fixes == null ) return;
			foreach( string s in Fixes ) {
				string[] a = s.Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries );
				if( a.Length < 5 ) continue;
				uint nType = uint.Parse( a[0] );
				Vec3 p = new Vec3( float.Parse( a[1], IC ), float.Parse( a[2], IC ), float.Parse( a[3], IC ) );
				// (a sun is found by its direction, an ambient by its colour: the three numbers are those then)
				ApeLight Best = null; double fBest = 0.05;
				foreach( ApeLight l in f.Lights.Where( x => x.Type == nType && (x.Flags & 0x10) == 0 ) ) {
					double d = nType == 3 ? _Dist( p, l.Color ) : nType == 2 ? _Dist( p, l.Dir ) * 50 : _Dist( p, l.Sphere.Pos );
					if( d < fBest ) { fBest = d; Best = l; }
				}
				if( Best == null ) continue;
				if( a[4] == "remove" ) f.Lights.Remove( Best );
				else if( a[4].StartsWith( "or=" ) ) Best.Flags |= Convert.ToUInt32( a[4].Substring( 3 ), 16 );
				else if( a[4].StartsWith( "clear=" ) ) Best.Flags &= ~Convert.ToUInt32( a[4].Substring( 6 ), 16 );
				else if( a[4].StartsWith( "dir=" ) ) { float[] d = a[4].Substring( 4 ).Split( ',' ).Select( x => float.Parse( x, IC ) ).ToArray(); Best.Dir = new Vec3( d[0], d[1], d[2] ); }
			}
		}

#if LMTOOLS
		static string _FixKey( ApeLight l ) {
			Vec3 p = l.Type == 3 ? l.Color : l.Type == 2 ? l.Dir : l.Sphere.Pos;
			return string.Format( IC, "{0} {1} {2} {3}", l.Type, _F( p.X ), _F( p.Y ), _F( p.Z ) );
		}

		// Whether each compiled world material (a scene group) is vertex radiosity lit in a file: by where its triangles
		// lie among the file's triangles of its texture.  Out: 2 lit by vertex radiosity, 1 unlit, 0 lightmapped; a
		// group under half of whose triangles are found isn't in it...
		static Dictionary<int, int> _LitKinds( XbWorld w, ApeFile g, Func<uint, int> KindOf = null ) {
			// (KindOf: another reading of a material's flags, 0-2, under 0 to leave it out)
			if( KindOf == null ) KindOf = n => (n & 0x01) != 0 ? -1 : (n & 0x80) != 0 ? 2 : (n & 0x24) != 0 ? 1 : 0;
			var At = new Dictionary<string, int>();
			Func<string, double, double, double, string> Key = ( t, x, y, z ) => string.Format( IC, "{0}|{1:F1},{2:F1},{3:F1}", string.IsNullOrEmpty( t ) ? "-" : t.ToLowerInvariant(), x, y, z );
			foreach( ApeSegment sg in g.Segments ) foreach( ApeMaterial m in sg.Materials ) {
				uint n = m.Flags | m.Commands.Flags;
				int nKind = KindOf( n );
				if( nKind < 0 ) continue;
				string sTex = m.Layers.Count > 0 ? m.Layers[0].Texnames[ApeLayer.TEXTURE_DIFFUSE] : "";
				for( int k = (int)m.FirstIndex; k + 2 < m.FirstIndex + m.NumIndices; k += 3 ) {
					ApeVert a = sg.Verts[(int)sg.Indices[k]], b = sg.Verts[(int)sg.Indices[k + 1]], c = sg.Verts[(int)sg.Indices[k + 2]];
					string sKey = Key( sTex, (a.Pos.X + b.Pos.X + c.Pos.X) / 3, (a.Pos.Y + b.Pos.Y + c.Pos.Y) / 3, (a.Pos.Z + b.Pos.Z + c.Pos.Z) / 3 );
					int nWas;
					At[sKey] = At.TryGetValue( sKey, out nWas ) && nWas != nKind ? -1 : nKind;
					if( _bDebug ) _AnyTex.Add( sKey.Substring( sKey.IndexOf( '|' ) ) );
				}
			}
			// (each compiled material's own triangles: the scene holds only what casts.  One that is no triangle of the file,
			// cut by pasm at a volume's edge, takes the file's triangle of its texture that its centre lies on)
			_Art Kinds = new _Art( g, m => KindOf( m.Flags | m.Commands.Flags ) );
			var R = new Dictionary<int, int>();
			for( int nVol = 0; nVol < w.Meshes.Count; nVol++ ) {
				XbMesh Mesh = w.Meshes[nVol];
				for( int nMtl = 0; nMtl < Mesh.Materials.Count; nMtl++ ) {
					XbMaterial x = Mesh.Materials[nMtl];
					string sTex = x.Layers[0] != null ? x.Layers[0].Name : "";
					int[] v = new int[4];
					foreach( XbCluster c in x.Clusters ) {
						foreach( int[] t in Mesh.Triangles( c ) ) {
							Vec3 a = Mesh.GetVertex( c.VB, t[0] ).Pos, b = Mesh.GetVertex( c.VB, t[1] ).Pos, d = Mesh.GetVertex( c.VB, t[2] ).Pos;
							v[3]++;
							int nKind;
							Vec3 ce = new Vec3( (float)(((double)a.X + b.X + d.X) / 3), (float)(((double)a.Y + b.Y + d.Y) / 3), (float)(((double)a.Z + b.Z + d.Z) / 3) );
							uint nOn;
							if( At.TryGetValue( Key( sTex, ((double)a.X + b.X + d.X) / 3, ((double)a.Y + b.Y + d.Y) / 3, ((double)a.Z + b.Z + d.Z) / 3 ), out nKind ) ) { if( nKind >= 0 ) v[nKind]++; }
							else if( Kinds.Find( ce, new Vec3( 0, 0, 0 ), sTex, 99, true, out nOn ) && nOn <= 2 ) v[nOn]++;
						}
					}
					int nFound = v[0] + v[1] + v[2];
					if( _bDebug && (nFound == 0 || nFound * 2 <= v[3]) && x.LightMaps.Count == 0 ) {
						int nAny = 0, nAmb = 0;
						foreach( XbCluster c in x.Clusters ) foreach( int[] t in Mesh.Triangles( c ) ) {
							Vec3 a = Mesh.GetVertex( c.VB, t[0] ).Pos, b = Mesh.GetVertex( c.VB, t[1] ).Pos, d = Mesh.GetVertex( c.VB, t[2] ).Pos;
							string sK = Key( sTex, ((double)a.X + b.X + d.X) / 3, ((double)a.Y + b.Y + d.Y) / 3, ((double)a.Z + b.Z + d.Z) / 3 );
							if( _AnyTex.Contains( sK.Substring( sK.IndexOf( '|' ) ) ) ) nAny++;
							int nK; if( At.TryGetValue( sK, out nK ) && nK < 0 ) nAmb++;
						}
						Console.WriteLine( "    unfound vol{0:00}:{1:000} {2} shader {3}: {4} triangles, {5} found, {6} at a source triangle of any texture, {7} where the source has it both ways", nVol, nMtl, sTex, Shaders.Surface[x.SurfaceShader].Name, v[3], nFound, nAny, nAmb );
					}
					if( nFound == 0 || nFound * 2 <= v[3] ) continue;
					R[nVol * 100000 + nMtl] = v[2] * 2 > nFound ? 2 : (v[1] + v[2]) * 2 > nFound ? 1 : 0;
				}
			}
			return R;
		}

		static readonly bool _bDebug = Environment.GetEnvironmentVariable( "UNPASM_LMDATA_DEBUG" ) != null;
#endif
		static HashSet<string> _AnyTex = new HashSet<string>();
#if LMTOOLS

		static uint _Rgb( ApeVert v ) {
			Func<float, uint> B = x => (uint)Math.Max( 0, Math.Min( 255, (int)Math.Round( x * 255 ) ) );
			return (B( v.R ) << 16) | (B( v.G ) << 8) | B( v.B );
		}

		static bool _RgbNear( uint a, uint b, int nLevels ) {
			return Math.Abs( (int)((a >> 16) & 255) - (int)((b >> 16) & 255) ) <= nLevels && Math.Abs( (int)((a >> 8) & 255) - (int)((b >> 8) & 255) ) <= nLevels && Math.Abs( (int)(a & 255) - (int)(b & 255) ) <= nLevels;
		}

		// The art's colours of a source's vertex radiosity surfaces, looked up by place: a vertex of the source there
		// (of the same texture when there is one; of several colours, the one asked for if it is among them, else the
		// one facing most the same way), else the source triangle the place lies on, its corners' colours mixed...
		class _Art {
			const float CELL = 0.25f, TCELL = 8.0f;
			List<Vec3> P = new List<Vec3>(), N = new List<Vec3>();
			List<uint> C = new List<uint>();
			List<string> Tex = new List<string>();
			Dictionary<long, List<int>> ByCell = new Dictionary<long, List<int>>(), TriCells = new Dictionary<long, List<int>>();
			List<int[]> Tris = new List<int[]>();
			List<int> Big = new List<int>();
			public int Count { get { return P.Count; } }

			static long _Cell( double x, double y, double z, double s ) {
				return (((long)Math.Floor( x / s ) & 0x1fffff) << 42) | (((long)Math.Floor( y / s ) & 0x1fffff) << 21) | ((long)Math.Floor( z / s ) & 0x1fffff);
			}

			// (Kind: instead of colours, a number for each material of the file, under 0 to leave one out)
			public _Art( ApeFile f, Func<ApeMaterial, int> Kind ) {
				foreach( ApeSegment sg in f.Segments ) foreach( ApeMaterial m in sg.Materials ) {
					int nKind = Kind != null ? Kind( m ) : ((m.Flags | m.Commands.Flags) & 0x80) != 0 ? 0 : -1;
					if( nKind < 0 ) continue;
					string sTex = (m.Layers.Count > 0 ? m.Layers[0].Texnames[ApeLayer.TEXTURE_DIFFUSE] ?? "" : "").ToLowerInvariant();
					var Map = new Dictionary<int, int>();
					for( int k = (int)m.FirstIndex; k + 2 < m.FirstIndex + m.NumIndices; k += 3 ) {
						int[] t = new int[3];
						for( int j = 0; j < 3; j++ ) {
							int v = (int)sg.Indices[k + j], n;
							if( !Map.TryGetValue( v, out n ) ) {
								ApeVert x = sg.Verts[v];
								Map[v] = n = P.Count;
								P.Add( x.Pos ); N.Add( x.Norm ); C.Add( Kind != null ? (uint)nKind : _Rgb( x ) ); Tex.Add( sTex );
								long c = _Cell( x.Pos.X, x.Pos.Y, x.Pos.Z, CELL );
								List<int> l; if( !ByCell.TryGetValue( c, out l ) ) ByCell[c] = l = new List<int>();
								l.Add( n );
							}
							t[j] = n;
						}
						int nTri = Tris.Count;
						Tris.Add( t );
						double x0 = Math.Min( P[t[0]].X, Math.Min( P[t[1]].X, P[t[2]].X ) ), x1 = Math.Max( P[t[0]].X, Math.Max( P[t[1]].X, P[t[2]].X ) );
						double y0 = Math.Min( P[t[0]].Y, Math.Min( P[t[1]].Y, P[t[2]].Y ) ), y1 = Math.Max( P[t[0]].Y, Math.Max( P[t[1]].Y, P[t[2]].Y ) );
						double z0 = Math.Min( P[t[0]].Z, Math.Min( P[t[1]].Z, P[t[2]].Z ) ), z1 = Math.Max( P[t[0]].Z, Math.Max( P[t[1]].Z, P[t[2]].Z ) );
						long ax = (long)Math.Floor( x0 / TCELL ), bx = (long)Math.Floor( x1 / TCELL ), ay = (long)Math.Floor( y0 / TCELL ), by = (long)Math.Floor( y1 / TCELL ), az = (long)Math.Floor( z0 / TCELL ), bz = (long)Math.Floor( z1 / TCELL );
						if( (bx - ax + 1) * (by - ay + 1) * (bz - az + 1) > 512 ) { Big.Add( nTri ); continue; }
						for( long ix = ax; ix <= bx; ix++ ) for( long iy = ay; iy <= by; iy++ ) for( long iz = az; iz <= bz; iz++ ) {
							long c = ((ix & 0x1fffff) << 42) | ((iy & 0x1fffff) << 21) | (iz & 0x1fffff);
							List<int> l; if( !TriCells.TryGetValue( c, out l ) ) TriCells[c] = l = new List<int>();
							l.Add( nTri );
						}
					}
				}
			}

			public bool Find( Vec3 p, Vec3 n, string sTex, uint nPrefer, bool bSameTexOnly, out uint nRgb ) {
				nRgb = 0;
				sTex = (sTex ?? "").ToLowerInvariant();
				List<int> Near = new List<int>();
				for( int dx = -1; dx <= 1; dx++ ) for( int dy = -1; dy <= 1; dy++ ) for( int dz = -1; dz <= 1; dz++ ) {
					List<int> l;
					if( !ByCell.TryGetValue( _Cell( p.X + dx * CELL, p.Y + dy * CELL, p.Z + dz * CELL, CELL ), out l ) ) continue;
					foreach( int i in l ) if( _Dist( P[i], p ) < 0.01 ) Near.Add( i );
				}
				if( bSameTexOnly ) Near = Near.Where( i => Tex[i] == sTex ).ToList();
				if( Near.Count > 0 ) {
					if( Near.Any( i => Tex[i] == sTex ) ) Near = Near.Where( i => Tex[i] == sTex ).ToList();
					if( Near.Any( i => C[i] == nPrefer ) ) { nRgb = nPrefer; return true; }
					int nBest = Near[0]; double fBest = -9;
					foreach( int i in Near ) { double d = (double)N[i].X * n.X + (double)N[i].Y * n.Y + (double)N[i].Z * n.Z; if( d > fBest ) { fBest = d; nBest = i; } }
					nRgb = C[nBest];
					return true;
				}
				// On a triangle: within 0.05 of its plane and inside it...
				List<int> Cand;
				IEnumerable<int> All = TriCells.TryGetValue( _Cell( p.X, p.Y, p.Z, TCELL ), out Cand ) ? Cand.Concat( Big ) : Big;
				double fNear = 0.05; bool bFound = false, bSameTex = false;
				foreach( int nTri in All ) {
					int[] t = Tris[nTri];
					bool bTex = Tex[t[0]] == sTex;
					if( (bSameTex || bSameTexOnly) && !bTex ) continue;
					Vec3 a = P[t[0]], b = P[t[1]], c = P[t[2]];
					double e1x = b.X - a.X, e1y = b.Y - a.Y, e1z = b.Z - a.Z, e2x = c.X - a.X, e2y = c.Y - a.Y, e2z = c.Z - a.Z;
					double nx = e1y * e2z - e1z * e2y, ny = e1z * e2x - e1x * e2z, nz = e1x * e2y - e1y * e2x, nn = nx * nx + ny * ny + nz * nz;
					if( nn < 1e-12 ) continue;
					double px = p.X - a.X, py = p.Y - a.Y, pz = p.Z - a.Z;
					double fOff = Math.Abs( (px * nx + py * ny + pz * nz) / Math.Sqrt( nn ) );
					if( fOff > 0.05 ) continue;
					// (barycentric: u on e1, v on e2)
					double u = ((py * e2z - pz * e2y) * nx + (pz * e2x - px * e2z) * ny + (px * e2y - py * e2x) * nz) / nn;
					double v = ((e1y * pz - e1z * py) * nx + (e1z * px - e1x * pz) * ny + (e1x * py - e1y * px) * nz) / nn;
					if( u < -0.02 || v < -0.02 || u + v > 1.02 ) continue;
					if( bFound && !(bTex && !bSameTex) && fOff >= fNear ) continue;
					fNear = fOff; bFound = true; bSameTex = bSameTex || bTex;
					double wa = 1 - u - v;
					uint nOut = 0;
					for( int sh = 16; sh >= 0; sh -= 8 ) {
						double f = wa * ((C[t[0]] >> sh) & 255) + u * ((C[t[1]] >> sh) & 255) + v * ((C[t[2]] >> sh) & 255);
						nOut |= (uint)Math.Max( 0, Math.Min( 255, (int)Math.Round( f ) ) ) << sh;
					}
					nRgb = nOut;
				}
				return bFound;
			}
		}

		// A file's vertex radiosity vertices (segment, vertex) with their material...
		static List<Tuple<ApeSegment, int, ApeMaterial>> _VertRadVerts( ApeFile f ) {
			var L = new List<Tuple<ApeSegment, int, ApeMaterial>>();
			foreach( ApeSegment sg in f.Segments ) {
				HashSet<int> Done = new HashSet<int>();
				foreach( ApeMaterial m in sg.Materials.Where( x => ((x.Flags | x.Commands.Flags) & 0x80) != 0 ) ) {
					for( uint i = m.FirstIndex; i < m.FirstIndex + m.NumIndices; i++ ) {
						int v = (int)sg.Indices[(int)i];
						if( Done.Add( v ) ) L.Add( Tuple.Create( sg, v, m ) );
					}
				}
			}
			return L;
		}
#endif

		// The stored colours put on: "<segment> <first vertex> <rrggbb>[*count] ..."; how many vertices...
		public static int ApplyColors( ApeFile f, List<string> Lines ) {
			int nSet = 0;
			foreach( string s in Lines ) {
				string[] a = s.Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries );
				if( a.Length < 3 ) continue;
				ApeSegment sg = f.Segments.FirstOrDefault( x => x.Name == a[0] );
				if( sg == null ) continue;
				int n = int.Parse( a[1] );
				for( int k = 2; k < a.Length; k++ ) {
					int nStar = a[k].IndexOf( '*' );
					uint c = Convert.ToUInt32( nStar < 0 ? a[k] : a[k].Substring( 0, nStar ), 16 );
					int nCount = nStar < 0 ? 1 : int.Parse( a[k].Substring( nStar + 1 ) );
					for( int j = 0; j < nCount && n < sg.Verts.Count; j++, n++ ) {
						ApeVert v = sg.Verts[n];
						v.R = ((c >> 16) & 255) / 255f; v.G = ((c >> 8) & 255) / 255f; v.B = (c & 255) / 255f;
						nSet++;
					}
				}
			}
			return nSet;
		}

#if LMTOOLS
		// vrcolors <retail mst> <rebuilt mst> <world>[=<copy>]...: the vertex colours of each world's unlit materials (the
		// vertex radiosity bake, or the art's colours where there is none) in both, vertex for vertex by place and
		// texture coordinate: how many, their mean level in each, the mean difference.  Split by whether retail's
		// colours vary over the material (baked) or not...
		// (-csv <file>: every matched vertex, world, texture, place, retail's and the rebuild's colour)...
		public static int VrDiff( string[] asArgs ) {
			int nCsv = Array.IndexOf( asArgs, "-csv" );
			StreamWriter Csv = nCsv > 0 && nCsv + 1 < asArgs.Length ? new StreamWriter( asArgs[nCsv + 1] ) : null;
			if( Csv != null ) Csv.WriteLine( "world,texture,x,y,z,aR,aG,aB,bR,bG,bB" );
			List<string> Worlds = asArgs.Skip( 3 ).Where( ( x, k ) => !x.StartsWith( "-" ) && (nCsv < 0 || k + 3 != nCsv + 1) ).ToList();
			using( Mst A = new Mst( asArgs[1] ) )
			using( Mst B = new Mst( asArgs[2] ) ) {
				foreach( string sArg in Worlds ) {
					string sA = sArg.Split( '=' )[0], sB = sArg.Contains( "=" ) ? sArg.Split( '=' )[1] : sA;
					MstEntry ea = A.Entries.FirstOrDefault( x => x.Ext == "wld" && string.Equals( x.Base, sA, StringComparison.OrdinalIgnoreCase ) );
					MstEntry eb = B.Entries.FirstOrDefault( x => x.Ext == "wld" && string.Equals( x.Base, sB, StringComparison.OrdinalIgnoreCase ) );
					if( ea == null || eb == null ) { Console.WriteLine( "{0}: not in both", sArg ); continue; }
					XbWorld wa = XbWorld.Read( A, ea ), wb = XbWorld.Read( B, eb );
					Func<XbMesh.Vertex, string, string> Key = ( v, t ) => string.Format( IC, "{0}|{1:F2},{2:F2},{3:F2}|{4:F3},{5:F3}", t, v.Pos.X, v.Pos.Y, v.Pos.Z, v.U[0], v.V[0] );
					var InB = new Dictionary<string, Queue<uint>>();
					foreach( XbMesh m in wb.Meshes ) foreach( XbMaterial x in m.Materials ) {
						if( x.LightMaps.Count > 0 ) continue;
						string sTex = x.Layers[0] != null ? x.Layers[0].Name.ToLowerInvariant() : "-";
						HashSet<long> Done = new HashSet<long>();
						foreach( XbCluster c in x.Clusters ) foreach( int[] t in m.Triangles( c ) ) foreach( int i in t ) {
							if( !Done.Add( ((long)c.VB << 32) | (uint)i ) ) continue;
							XbMesh.Vertex v = m.GetVertex( c.VB, i );
							Queue<uint> q; string k = Key( v, sTex );
							if( !InB.TryGetValue( k, out q ) ) InB[k] = q = new Queue<uint>();
							q.Enqueue( v.ARGB );
						}
					}
					// [varied?][0 count, 1 sum of retail, 2 sum of rebuilt, 3 sum of |difference|, 4 not found]
					double[][] St = { new double[5], new double[5] };
					foreach( XbMesh m in wa.Meshes ) foreach( XbMaterial x in m.Materials ) {
						if( x.LightMaps.Count > 0 || Shaders.Surface[x.SurfaceShader].Name.StartsWith( "ADD_" ) ) continue;
						string sTex = x.Layers[0] != null ? x.Layers[0].Name.ToLowerInvariant() : "-";
						HashSet<long> Done = new HashSet<long>();
						List<XbMesh.Vertex> Vs = new List<XbMesh.Vertex>();
						foreach( XbCluster c in x.Clusters ) foreach( int[] t in m.Triangles( c ) ) foreach( int i in t ) if( Done.Add( ((long)c.VB << 32) | (uint)i ) ) Vs.Add( m.GetVertex( c.VB, i ) );
						double[] s = St[Vs.Select( v => v.ARGB & 0xffffff ).Distinct().Count() > 4 ? 1 : 0];
						foreach( XbMesh.Vertex v in Vs ) {
							Queue<uint> q;
							if( !InB.TryGetValue( Key( v, sTex ), out q ) || q.Count == 0 ) { s[4]++; continue; }
							uint b = q.Dequeue(), a = v.ARGB;
							if( Csv != null ) Csv.WriteLine( string.Format( IC, "{0},{1},{2:0.##},{3:0.##},{4:0.##},{5},{6},{7},{8},{9},{10}", sA, sTex, v.Pos.X, v.Pos.Y, v.Pos.Z,
								(a >> 16) & 255, (a >> 8) & 255, a & 255, (b >> 16) & 255, (b >> 8) & 255, b & 255 ) );
							for( int sh = 16; sh >= 0; sh -= 8 ) {
								int ca = (int)((a >> sh) & 255), cb = (int)((b >> sh) & 255);
								s[1] += ca / 3.0; s[2] += cb / 3.0; s[3] += Math.Abs( ca - cb ) / 3.0;
							}
							s[0]++;
						}
					}
					foreach( int k in new[] { 1, 0 } ) {
						double[] s = St[k];
						Console.WriteLine( string.Format( IC, "{0,-14} {1}: {2,6} vertices, retail {3,5:0.0}, rebuilt {4,5:0.0}, apart {5,5:0.0} levels on average; {6} not found", sA,
							k == 1 ? "colours vary in retail (baked)" : "colours flat in retail         ", s[0], s[0] > 0 ? s[1] / s[0] : 0, s[0] > 0 ? s[2] / s[0] : 0, s[0] > 0 ? s[3] / s[0] : 0, s[4] ) );
					}
#else
		// pasm's lit area metric of a source (CLightingSolution::CalcSampleSize()): over the triangles it lightmaps, in the
		// order their corners are written, |v1 - v0| * |v2 - v0| in floats; a two-sided material's back face (v1, v0, v2,
		// ApeToKongFormat.cpp) too...
		public static double SourceAreaMetric( ApeFile f, out int nTris ) {
			float fArea = 0;
			nTris = 0;
			Func<ApeVert, ApeVert, ApeVert, float> Term = ( a, b, c ) => {
				float sx = b.Pos.X - a.Pos.X, sy = b.Pos.Y - a.Pos.Y, sz = b.Pos.Z - a.Pos.Z, tx = c.Pos.X - a.Pos.X, ty = c.Pos.Y - a.Pos.Y, tz = c.Pos.Z - a.Pos.Z;
				return (float)Math.Sqrt( sx * sx + sy * sy + sz * sz ) * (float)Math.Sqrt( tx * tx + ty * ty + tz * tz );
			};
			foreach( ApeSegment sg in f.Segments ) foreach( ApeMaterial m in sg.Materials ) {
				uint n = m.Flags | m.Commands.Flags;
				if( (n & 0xa5) != 0 ) continue;
				int nShader = m.Commands.ShaderNum;
				if( nShader == 18 || nShader == 31 ) continue;
				bool bTwo = m.Layers.Count > 0 && m.Layers[0].TwoSided != 0;
				for( uint i = m.FirstIndex; i + 2 < m.FirstIndex + m.NumIndices; i += 3 ) {
					ApeVert a = sg.Verts[(int)sg.Indices[(int)i]], b = sg.Verts[(int)sg.Indices[(int)i + 1]], c = sg.Verts[(int)sg.Indices[(int)i + 2]];
					fArea += Term( a, b, c ); nTris++;
					if( bTwo ) { fArea += Term( b, a, c ); nTris++; }
#endif
				}
			}
#if LMTOOLS
			if( Csv != null ) Csv.Close();
			return 0;
		}

		// meshcolors <retail mst> <rebuilt mst> <out .txt> [-worlds]: the vertex colours each object mesh (.ape) carries
		// itself (what the game draws an object with where a level baked it no colours of its own), retail against
		// rebuilt, vertex for vertex by texture, place and texture coordinate; alpha apart from the colour.
		// -worlds: every world's own geometry instead, lightmapped materials apart from the others.  (Vertices that share
		// a key are paired by nearest colour, so a mesh's figures are a lower bound where it has such vertices)...
		public static int MeshColors( string[] asArgs ) {
			bool bWorlds = asArgs.Contains( "-worlds" );
			System.Text.StringBuilder Rep = new System.Text.StringBuilder();
			// [0 vertices, 1 not found, 2 sum |rgb|, 3 sum |alpha|, 4 off by more than 4, 5 alpha off by more than 4, 6 worst,
			// 7 retail vertices that are not opaque white, 8 whose colour is not white]
			Func<XbMesh, XbMesh, Func<XbMaterial, bool>, double[]> Cmp = ( ma, mb, Want ) => {
				Func<XbMesh.Vertex, string, string> Key = ( v, t ) => string.Format( IC, "{0}|{1:F2},{2:F2},{3:F2}|{4:F3},{5:F3}", t, v.Pos.X, v.Pos.Y, v.Pos.Z, v.U[0], v.V[0] );
				var InB = new Dictionary<string, List<uint>>();
				foreach( XbMaterial x in mb.Materials ) {
					string sTex = x.Layers[0] != null ? x.Layers[0].Name.ToLowerInvariant() : "-";
					HashSet<long> Done = new HashSet<long>();
					foreach( XbCluster c in x.Clusters ) foreach( int[] t in mb.Triangles( c ) ) foreach( int i in t ) {
						if( !Done.Add( ((long)c.VB << 32) | (uint)i ) ) continue;
						XbMesh.Vertex v = mb.GetVertex( c.VB, i );
						List<uint> q; string k = Key( v, sTex );
						if( !InB.TryGetValue( k, out q ) ) InB[k] = q = new List<uint>();
						q.Add( v.ARGB );
					}
				}
				double[] s = new double[9];
				foreach( XbMaterial x in ma.Materials ) {
					if( Want != null && !Want( x ) ) continue;
					string sTex = x.Layers[0] != null ? x.Layers[0].Name.ToLowerInvariant() : "-";
					HashSet<long> Done = new HashSet<long>();
					foreach( XbCluster c in x.Clusters ) foreach( int[] t in ma.Triangles( c ) ) foreach( int i in t ) {
						if( !Done.Add( ((long)c.VB << 32) | (uint)i ) ) continue;
						XbMesh.Vertex v = ma.GetVertex( c.VB, i );
						List<uint> q;
						if( !InB.TryGetValue( Key( v, sTex ), out q ) || q.Count == 0 ) { s[1]++; continue; }
						uint a = v.ARGB;
						if( a != 0xffffffff ) s[7]++;
						if( (a & 0xffffff) != 0xffffff ) s[8]++;
						int nBest = 0, nBestD = int.MaxValue;
						for( int j = 0; j < q.Count; j++ ) {
							int d = 0;
							for( int sh = 24; sh >= 0; sh -= 8 ) d += Math.Abs( (int)((a >> sh) & 255) - (int)((q[j] >> sh) & 255) );
							if( d < nBestD ) { nBestD = d; nBest = j; }
						}
						uint b = q[nBest];
						q.RemoveAt( nBest );
						int nMax = 0;
						for( int sh = 16; sh >= 0; sh -= 8 ) {
							int d = Math.Abs( (int)((a >> sh) & 255) - (int)((b >> sh) & 255) );
							s[2] += d / 3.0; nMax = Math.Max( nMax, d );
						}
						int nA = Math.Abs( (int)(a >> 24) - (int)(b >> 24) );
						s[0]++; s[3] += nA;
						if( nMax > 4 ) s[4]++;
						if( nA > 4 ) s[5]++;
						s[6] = Math.Max( s[6], Math.Max( nMax, nA ) );
					}
				}
				return s;
			};
			Func<string, double[], string> Line = ( sName, s ) => string.Format( IC, "{0,-28} {1,7} vertices, {2,5} not found, colour apart {3,6:0.00} on average, alpha {4,6:0.00}; off by over 4: colour {5}, alpha {6}; worst {7}; {8} of retail's not opaque white ({9} coloured)",
				sName, s[0], s[1], s[0] > 0 ? s[2] / s[0] : 0, s[0] > 0 ? s[3] / s[0] : 0, s[4], s[5], s[6], s[7], s[8] );
			double[] All = new double[9];
			int nMeshes = 0, nExact = 0, nClose = 0, nOff = 0, nFailed = 0, nMissing = 0;
			Action<string, double[]> Add = ( sName, s ) => {
				nMeshes++;
				for( int k = 0; k < 9; k++ ) if( k != 6 ) All[k] += s[k];
				All[6] = Math.Max( All[6], s[6] );
				if( s[1] == 0 && s[6] == 0 ) { nExact++; return; }
				if( s[4] == 0 && s[5] == 0 && s[1] == 0 ) nClose++; else nOff++;
				Rep.AppendLine( Line( sName, s ) );
			};
			using( Mst A = new Mst( asArgs[1] ) )
			using( Mst B = new Mst( asArgs[2] ) ) {
				if( !bWorlds ) {
					foreach( MstEntry e in A.Entries.Where( x => x.Ext == "ape" ).OrderBy( x => x.Name ) ) {
						MstEntry o = B.Find( e.Name );
						if( o == null ) { nMissing++; Rep.AppendLine( e.Base + ": not in the rebuilt master" ); continue; }
						XbMesh ma, mb;
						try { ma = XbMesh.Read( A, e ); mb = XbMesh.Read( B, o ); } catch( Exception x ) { nFailed++; Rep.AppendLine( e.Base + ": couldn't read: " + x.Message ); continue; }
						Add( e.Base, Cmp( ma, mb, null ) );
					}
				} else {
					foreach( MstEntry e in A.Entries.Where( x => x.Ext == "wld" ).OrderBy( x => x.Name ) ) {
						MstEntry o = B.Find( e.Name );
						if( o == null ) { nMissing++; continue; }
						XbWorld wa = XbWorld.Read( A, e ), wb = XbWorld.Read( B, o );
						// (a world's volumes are cut alike in both, but pair the vertices over the whole world to be safe: one mesh of all...)
						foreach( bool bLM in new[] { true, false } ) {
							double[] s = new double[9];
							foreach( XbMesh ma in wa.Meshes ) {
								double[] sBest = null;
								foreach( XbMesh mb in wb.Meshes ) {
									if( _Dist( ma.BoundSphere.Pos, mb.BoundSphere.Pos ) > 0.5 ) continue;
									double[] t = Cmp( ma, mb, x => (x.LightMaps.Count > 0) == bLM );
									if( sBest == null || t[1] < sBest[1] ) sBest = t;
								}
								if( sBest == null ) { foreach( XbMaterial x in ma.Materials ) if( (x.LightMaps.Count > 0) == bLM ) s[1] += x.Clusters.Count; continue; }
								for( int k = 0; k < 9; k++ ) if( k != 6 ) s[k] += sBest[k];
								s[6] = Math.Max( s[6], sBest[6] );
							}
							Add( e.Base + (bLM ? " lightmapped" : " not lightmapped"), s );
						}
					}
				}
			}
			Rep.AppendLine();
			Rep.AppendLine( Line( "ALL", All ) );
			File.WriteAllText( asArgs[3], Rep.ToString() );
			Console.WriteLine( "{0} {1}: {2} exactly the same colours, {3} within 4 levels everywhere, {4} with vertices off by more or not found, {5} unreadable, {6} not in the rebuilt", nMeshes, bWorlds ? "world parts" : "meshes", nExact, nClose, nOff, nFailed, nMissing );
			Console.WriteLine( Line( "ALL", All ) );
			return 0;
		}

		// lmlevels <mst> [<mst> ...]: the static lighting quality each world was baked at, which pasm keeps in bits 12-15 of the
		// world's master file entry flags (CompileDlg.cpp: nEntryFlags = m_nStaticLightingQualityLevel << 12): pasm's "lighting
		// quality" or the .aid's light_map_detail, which sets the number of indirect shots (Radiosity.cpp _anIterations: 1, 1, 10,
		// 50, 100, 1000...) and their strength (_fMul: 1, 1, 1, 50, 50, 5).  One line a world, a column a master...
		public static int LmLevels( string[] asArgs ) {
			List<Mst> Ms = asArgs.Skip( 1 ).Select( x => new Mst( x ) ).ToList();
			Console.WriteLine( "{0,-14} {1}", "world", string.Join( "  ", asArgs.Skip( 1 ).Select( x => Path.GetFileNameWithoutExtension( x ).PadLeft( 16 ).Substring( 0, 16 ) ) ) );
			foreach( MstEntry e in Ms[0].Entries.Where( x => x.Ext == "wld" ).OrderBy( x => x.Name ) ) {
				List<string> Cols = new List<string>();
				foreach( Mst M in Ms ) {
					MstEntry o = M == Ms[0] ? e : M.Find( e.Name );
					Cols.Add( (o == null ? "-" : string.Format( "{0} (0x{1:x})", (o.Flags >> 12) & 0xf, o.Flags )).PadLeft( 16 ) );
				}
				Console.WriteLine( "{0,-14} {1}", e.Base, string.Join( "  ", Cols ) );
			}
			foreach( Mst M in Ms ) M.Dispose();
			return 0;
		}

		// instkinds <retail mst> <rebuilt mst> [-v] [<world>[=<copy>]...]: how the bake lit each placed object in both: with
		// lightmaps (L), with vertex colours of its own (V), or not at all (-), placements paired by mesh and place.
		// A mesh whose .ape source has the wrong lightmap flags shows as a pair that differs.  All worlds when none
		// is named; -v lists the placements that differ...
		public static int InstKinds( string[] asArgs ) {
			bool bVerbose = asArgs.Contains( "-v" );
			List<string> Names = asArgs.Skip( 3 ).Where( x => !x.StartsWith( "-" ) ).ToList();
			var Total = new SortedDictionary<string, int>();
			var ByMesh = new SortedDictionary<string, int>();
			using( Mst A = new Mst( asArgs[1] ) )
			using( Mst B = new Mst( asArgs[2] ) ) {
				if( Names.Count == 0 ) Names = A.Entries.Where( x => x.Ext == "wld" ).Select( x => x.Base ).ToList();
				foreach( string sArg in Names ) {
					string sA = sArg.Split( '=' )[0], sB = sArg.Contains( "=" ) ? sArg.Split( '=' )[1] : sA;
					MstEntry ea = A.Entries.FirstOrDefault( x => x.Ext == "wld" && string.Equals( x.Base, sA, StringComparison.OrdinalIgnoreCase ) );
					MstEntry eb = B.Entries.FirstOrDefault( x => x.Ext == "wld" && string.Equals( x.Base, sB, StringComparison.OrdinalIgnoreCase ) );
					if( ea == null || eb == null ) { Console.WriteLine( "{0}: not in both", sArg ); continue; }
					XbWorld wa = XbWorld.Read( A, ea ), wb = XbWorld.Read( B, eb );
					Func<XbShapeInit, string> Kind = p => p.LightMaps.Any( x => !string.IsNullOrEmpty( x ) ) ? "L" : p.ColorStreams.Count > 0 ? "V" : "-";
					List<XbShapeInit> Pa = wa.Shapes.Where( p => p.Type == XbWorld.SHAPE_MESH && !string.IsNullOrEmpty( p.MeshName ) ).ToList();
					List<XbShapeInit> Pb = wb.Shapes.Where( p => p.Type == XbWorld.SHAPE_MESH && !string.IsNullOrEmpty( p.MeshName ) ).ToList();
					bool[] abUsed = new bool[Pb.Count];
					var Here = new SortedDictionary<string, int>();
					int nAlone = 0;
					foreach( XbShapeInit p in Pa ) {
						int nBest = -1; double fBest = 0.1;
						for( int i = 0; i < Pb.Count; i++ ) {
							if( abUsed[i] || !string.Equals( Pb[i].MeshName, p.MeshName, StringComparison.OrdinalIgnoreCase ) ) continue;
							double d = _Dist( Pb[i].Mtx.Pos, p.Mtx.Pos );
							if( d < fBest ) { fBest = d; nBest = i; }
						}
						if( nBest < 0 ) { nAlone++; continue; }
						abUsed[nBest] = true;
						string k = Kind( p ) + Kind( Pb[nBest] );
						int n; Here[k] = (Here.TryGetValue( k, out n ) ? n : 0) + 1; Total[k] = (Total.TryGetValue( k, out n ) ? n : 0) + 1;
						if( k[0] != k[1] ) {
							string m = p.MeshName.ToLowerInvariant() + " " + k[0] + " -> " + k[1];
							ByMesh[m] = (ByMesh.TryGetValue( m, out n ) ? n : 0) + 1;
							if( bVerbose ) Console.WriteLine( string.Format( IC, "    {0} {1} at ({2:0.#}, {3:0.#}, {4:0.#}): retail {5}, rebuilt {6}; inst flags 0x{7:x} / 0x{8:x}", sA, p.MeshName, p.Mtx.Pos.X, p.Mtx.Pos.Y, p.Mtx.Pos.Z, k[0], k[1], p.MeshInstFlags, Pb[nBest].MeshInstFlags ) );
						}
					}
					Console.WriteLine( "{0,-14} {1,4} placements in both ({2} only in retail, {3} only in the rebuilt): {4}{5}", sA, Here.Values.Sum(), nAlone, abUsed.Count( x => !x ),
						string.Join( ", ", Here.Select( kv => kv.Key[0] + ">" + kv.Key[1] + " " + kv.Value ) ), Here.Keys.Any( k => k[0] != k[1] ) ? "   <-- differ" : "" );
				}
				// The object meshes themselves: pasm keeps with each whether it made lightmap UVs for it (a level lightmaps an
				// instance only if its mesh has them: the .aid's generate_lightmap_uvs) and whether it was built for vertex radiosity...
				int[] anLm = new int[4], anVr = new int[4];
				List<string> Off = new List<string>();
				foreach( MstEntry e in A.Entries.Where( x => x.Ext == "ape" ) ) {
					MstEntry o = B.Find( e.Name );
					if( o == null ) continue;
					anLm[((e.Flags & 0x2) != 0 ? 2 : 0) + ((o.Flags & 0x2) != 0 ? 1 : 0)]++;
					anVr[((e.Flags & 0x1) != 0 ? 2 : 0) + ((o.Flags & 0x1) != 0 ? 1 : 0)]++;
					if( (e.Flags & 0x3) != (o.Flags & 0x3) ) Off.Add( string.Format( "{0} 0x{1:x}>0x{2:x}", e.Base, e.Flags & 0x3, o.Flags & 0x3 ) );
				}
				Console.WriteLine( "object meshes, lightmap UVs: in both {0}, only retail {1}, only rebuilt {2}, neither {3}; built for vertex radiosity: in both {4}, only retail {5}, only rebuilt {6}, neither {7}",
					anLm[3], anLm[2], anLm[1], anLm[0], anVr[3], anVr[2], anVr[1], anVr[0] );
				if( Off.Count > 0 ) Console.WriteLine( "  differ: " + string.Join( ", ", Off.Take( 40 ) ) );
			}
			Console.WriteLine( "all: " + string.Join( ", ", Total.Select( kv => kv.Key[0] + ">" + kv.Key[1] + " " + kv.Value ) ) + "   (retail > rebuilt; L lightmaps, V vertex colours, - neither)" );
			foreach( var kv in ByMesh.OrderByDescending( x => x.Value ) ) Console.WriteLine( "  {0,4} x {1}", kv.Value, kv.Key );
			return 0;
		}

		// apemtlflags <in .wld> <out .wld> <texture>[,<texture>...] <set hex> <clear hex> [-from <flags hex>]: each material
		// whose layer 0 texture is one of those (and whose flags are -from's, the material's and its star commands' OR'd)
		// gets its flags, its star commands' flags and its layers' star flags cleared of <clear> and set to <set>...
		public static int MtlFlags( string[] asArgs ) {
			byte[] a = File.ReadAllBytes( asArgs[1] );
			ApeFile f = ApeFile.Read( a );
			if( !a.SequenceEqual( f.Write() ) ) { Console.WriteLine( "{0}: doesn't rewrite byte for byte; left alone", asArgs[1] ); return 1; }
			HashSet<string> Tex = new HashSet<string>( asArgs[3].Split( ',' ), StringComparer.OrdinalIgnoreCase );
			uint nSet = Convert.ToUInt32( asArgs[4], 16 ), nClear = Convert.ToUInt32( asArgs[5], 16 );
			int nFrom = Array.IndexOf( asArgs, "-from" );
			int nWant = nFrom > 0 ? (int)Convert.ToUInt32( asArgs[nFrom + 1], 16 ) : -1;
			int nMtls = 0, nTris = 0;
			foreach( ApeSegment sg in f.Segments ) foreach( ApeMaterial m in sg.Materials ) {
				if( m.Layers.Count == 0 || !Tex.Contains( m.Layers[0].Texnames[ApeLayer.TEXTURE_DIFFUSE] ?? "" ) ) continue;
				if( nWant >= 0 && ((m.Flags | m.Commands.Flags) & 0xff) != nWant ) continue;
				m.Flags = (m.Flags & ~nClear) | nSet;
				m.Commands.Flags = (byte)((m.Commands.Flags & ~nClear) | nSet);
				foreach( ApeLayer l in m.Layers ) l.Commands.Flags = (byte)((l.Commands.Flags & ~nClear) | nSet);
				nMtls++; nTris += (int)m.NumIndices / 3;
			}
			File.WriteAllBytes( asArgs[2], f.Write() );
			Console.WriteLine( "{0}: {1} materials ({2} triangles) changed, written", Path.GetFileName( asArgs[2] ), nMtls, nTris );
			return 0;
		}

		// apewinding <reference .wld> <in .wld> <out .wld> [-texture <name>]...: each triangle of <in> that the reference has
		// only the other way round (same three corners to 1 mm, same texture) gets two of its corners swapped: its winding,
		// so its face normal, as the reference's; vertex normals are left as they are...
		public static int Winding( string[] asArgs ) {
			ApeFile Ref = ApeFile.Read( File.ReadAllBytes( asArgs[1] ) );
			byte[] a = File.ReadAllBytes( asArgs[2] );
			ApeFile f = ApeFile.Read( a );
			if( !a.SequenceEqual( f.Write() ) ) { Console.WriteLine( "{0}: doesn't rewrite byte for byte; left alone", asArgs[2] ); return 1; }
			HashSet<string> Only = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
			for( int i = 3; i + 1 < asArgs.Length; i++ ) if( asArgs[i] == "-texture" ) Only.Add( asArgs[i + 1] );
			Func<Vec3, string> P = v => Math.Round( v.X * 1000.0 ) + "," + Math.Round( v.Y * 1000.0 ) + "," + Math.Round( v.Z * 1000.0 );
			Func<string, string, string, string, string> Key = ( t, p0, p1, p2 ) => {
				string[] k = { p0, p1, p2 };
				int n = 0;
				for( int i = 1; i < 3; i++ ) if( string.CompareOrdinal( k[i], k[n] ) < 0 ) n = i;
				return t + "|" + k[n] + "|" + k[(n + 1) % 3] + "|" + k[(n + 2) % 3];
			};
			var Have = new Dictionary<string, int>();
			foreach( ApeSegment sg in Ref.Segments ) foreach( ApeMaterial m in sg.Materials ) {
				string sTex = (m.Layers.Count > 0 ? m.Layers[0].Texnames[0] ?? "" : "").ToLowerInvariant();
				for( uint i = m.FirstIndex; i + 2 < m.FirstIndex + m.NumIndices; i += 3 ) {
					string k = Key( sTex, P( sg.Verts[(int)sg.Indices[(int)i]].Pos ), P( sg.Verts[(int)sg.Indices[(int)i + 1]].Pos ), P( sg.Verts[(int)sg.Indices[(int)i + 2]].Pos ) );
					int n; Have[k] = (Have.TryGetValue( k, out n ) ? n : 0) + 1;
				}
			}
			int nSame = 0, nTurned = 0, nNone = 0;
			var ByTex = new Dictionary<string, int>();
			foreach( ApeSegment sg in f.Segments ) foreach( ApeMaterial m in sg.Materials ) {
				string sTex = (m.Layers.Count > 0 ? m.Layers[0].Texnames[0] ?? "" : "").ToLowerInvariant();
				if( Only.Count > 0 && !Only.Contains( sTex ) ) continue;
				for( uint i = m.FirstIndex; i + 2 < m.FirstIndex + m.NumIndices; i += 3 ) {
					string p0 = P( sg.Verts[(int)sg.Indices[(int)i]].Pos ), p1 = P( sg.Verts[(int)sg.Indices[(int)i + 1]].Pos ), p2 = P( sg.Verts[(int)sg.Indices[(int)i + 2]].Pos );
					string k = Key( sTex, p0, p1, p2 ), kf = Key( sTex, p0, p2, p1 );
					int n;
					if( Have.TryGetValue( k, out n ) && n > 0 ) { Have[k] = n - 1; nSame++; continue; }
					if( Have.TryGetValue( kf, out n ) && n > 0 ) {
						Have[kf] = n - 1;
						uint s = sg.Indices[(int)i + 1]; sg.Indices[(int)i + 1] = sg.Indices[(int)i + 2]; sg.Indices[(int)i + 2] = s;
						nTurned++;
						int c; ByTex[sTex] = (ByTex.TryGetValue( sTex, out c ) ? c : 0) + 1;
						continue;
					}
					nNone++;
				}
			}
			File.WriteAllBytes( asArgs[3], f.Write() );
			Console.WriteLine( "{0}: {1} triangles wound as the reference, {2} turned, {3} not in it; turned by texture: {4}", Path.GetFileName( asArgs[3] ), nSame, nTurned, nNone,
				string.Join( ", ", ByTex.OrderByDescending( x => x.Value ).Take( 12 ).Select( x => x.Key + " " + x.Value ) ) );
			return 0;
		}

		// apeorder <in .wld> <out .wld> (-segments | -tris | -materials): the same source in another order: its segments
		// reversed, each material's triangles reversed, or each segment's materials reversed.  Nothing else changes: for
		// telling whether the order pasm meets things in moves its bake...
		public static int Order( string[] asArgs ) {
			byte[] a = File.ReadAllBytes( asArgs[1] );
			ApeFile f = ApeFile.Read( a );
			if( !a.SequenceEqual( f.Write() ) ) { Console.WriteLine( "{0}: doesn't rewrite byte for byte; left alone", asArgs[1] ); return 1; }
			if( asArgs.Contains( "-segments" ) ) f.Segments.Reverse();
			if( asArgs.Contains( "-tris" ) ) {
				foreach( ApeSegment sg in f.Segments ) foreach( ApeMaterial m in sg.Materials ) {
					List<uint[]> Tris = new List<uint[]>();
					for( int i = (int)m.FirstIndex; i + 2 < m.FirstIndex + m.NumIndices; i += 3 ) Tris.Add( new[] { sg.Indices[i], sg.Indices[i + 1], sg.Indices[i + 2] } );
					Tris.Reverse();
					for( int k = 0; k < Tris.Count; k++ ) for( int c = 0; c < 3; c++ ) sg.Indices[(int)m.FirstIndex + k * 3 + c] = Tris[k][c];
				}
			}
			if( asArgs.Contains( "-materials" ) ) {
				foreach( ApeSegment sg in f.Segments ) {
					List<ApeMaterial> Ms = sg.Materials.ToList();
					List<uint> Idx = new List<uint>();
					Ms.Reverse();
					foreach( ApeMaterial m in Ms ) {
						List<uint> Mine = sg.Indices.GetRange( (int)m.FirstIndex, (int)m.NumIndices );
						m.FirstIndex = (uint)Idx.Count;
						Idx.AddRange( Mine );
					}
					sg.Indices = Idx; sg.Materials = Ms;
				}
			}
			File.WriteAllBytes( asArgs[2], f.Write() );
			Console.WriteLine( "{0}: written", Path.GetFileName( asArgs[2] ) );
			return 0;
		}

		// apematchorder <reference .wld> <in .wld> <out .wld>: <in>'s triangles in the reference's order: each triangle found in
		// the reference by its three corners (to 1 mm, either winding, same texture) takes that triangle's place in the
		// reference's walk (segments, their materials, their triangles); within each material of <in> its triangles are
		// sorted by that place, and each segment's materials by their first triangle's place.  A triangle not found keeps
		// the place of the one before it.  Nothing else changes...
		public static int MatchOrder( string[] asArgs ) {
			ApeFile Ref = ApeFile.Read( File.ReadAllBytes( asArgs[1] ) );
			byte[] a = File.ReadAllBytes( asArgs[2] );
			ApeFile f = ApeFile.Read( a );
			if( !a.SequenceEqual( f.Write() ) ) { Console.WriteLine( "{0}: doesn't rewrite byte for byte; left alone", asArgs[2] ); return 1; }
			Func<Vec3, string> P = v => Math.Round( v.X * 1000.0 ) + "," + Math.Round( v.Y * 1000.0 ) + "," + Math.Round( v.Z * 1000.0 );
			Func<string, string[], string> Key = ( t, k ) => { string[] s = k.OrderBy( x => x, StringComparer.Ordinal ).ToArray(); return t + "|" + s[0] + "|" + s[1] + "|" + s[2]; };
			var Place = new Dictionary<string, Queue<int>>();
			int nPlace = 0;
			foreach( ApeSegment sg in Ref.Segments ) foreach( ApeMaterial m in sg.Materials ) {
				string sTex = (m.Layers.Count > 0 ? m.Layers[0].Texnames[0] ?? "" : "").ToLowerInvariant();
				for( uint i = m.FirstIndex; i + 2 < m.FirstIndex + m.NumIndices; i += 3 ) {
					string k = Key( sTex, new[] { P( sg.Verts[(int)sg.Indices[(int)i]].Pos ), P( sg.Verts[(int)sg.Indices[(int)i + 1]].Pos ), P( sg.Verts[(int)sg.Indices[(int)i + 2]].Pos ) } );
					Queue<int> q; if( !Place.TryGetValue( k, out q ) ) Place[k] = q = new Queue<int>();
					q.Enqueue( nPlace++ );
				}
			}
			int nFound = 0, nNot = 0;
			foreach( ApeSegment sg in f.Segments ) {
				var Groups = new List<Tuple<double, ApeMaterial, List<uint>>>();
				foreach( ApeMaterial m in sg.Materials ) {
					string sTex = (m.Layers.Count > 0 ? m.Layers[0].Texnames[0] ?? "" : "").ToLowerInvariant();
					var Tris = new List<Tuple<double, uint[]>>();
					double fLast = -1;
					for( uint i = m.FirstIndex; i + 2 < m.FirstIndex + m.NumIndices; i += 3 ) {
						uint[] t = { sg.Indices[(int)i], sg.Indices[(int)i + 1], sg.Indices[(int)i + 2] };
						string k = Key( sTex, t.Select( x => P( sg.Verts[(int)x].Pos ) ).ToArray() );
						Queue<int> q;
						double fAt;
						if( Place.TryGetValue( k, out q ) && q.Count > 0 ) { fAt = q.Dequeue(); nFound++; } else { fAt = fLast + 0.001; nNot++; }
						fLast = fAt;
						Tris.Add( Tuple.Create( fAt, t ) );
					}
					var Sorted = Tris.OrderBy( x => x.Item1 ).ToList();
					Groups.Add( Tuple.Create( Sorted.Count > 0 ? Sorted[0].Item1 : double.MaxValue, m, Sorted.SelectMany( x => x.Item2 ).ToList() ) );
				}
				var Idx = new List<uint>();
				var Ms = new List<ApeMaterial>();
				foreach( var g in Groups.OrderBy( x => x.Item1 ) ) {
					g.Item2.FirstIndex = (uint)Idx.Count;
					Idx.AddRange( g.Item3 );
					Ms.Add( g.Item2 );
				}
				sg.Indices = Idx; sg.Materials = Ms;
			}
			File.WriteAllBytes( asArgs[3], f.Write() );
			Console.WriteLine( "{0}: {1} triangles placed as the reference has them, {2} not found there", Path.GetFileName( asArgs[3] ), nFound, nNot );
			return 0;
#else
			return fArea;
#endif
		}

		// Each material whose base layer has no name in LIGHTMAP_SLOT gets its segment's tag there: the lightmap name its
		// lightmapped materials carry, else "u1" and the segment's name; returns how many were tagged...
		public static int TagUnlitSlot( ApeFile f ) {
			int nTagged = 0;
			foreach( ApeSegment sg in f.Segments ) {
				string sTag = sg.Materials.Where( m => m.Layers.Count > 0 && !string.IsNullOrEmpty( m.Layers[0].Texnames[Decompile.LIGHTMAP_SLOT] ) )
					.Select( m => m.Layers[0].Texnames[Decompile.LIGHTMAP_SLOT] ).FirstOrDefault() ?? "u1" + sg.Name;
				if( sTag.Length > 15 ) sTag = sTag.Substring( 0, 15 );
				foreach( ApeMaterial m in sg.Materials ) {
					if( m.Layers.Count == 0 || !string.IsNullOrEmpty( m.Layers[0].Texnames[Decompile.LIGHTMAP_SLOT] ) ) continue;
					m.Layers[0].Texnames[Decompile.LIGHTMAP_SLOT] = sTag; nTagged++;
				}
			}
			return nTagged;
		}

		// "#! backs <segment> <material> <t>[.<r>],...": a two-sided material made one-sided, its back faces written out as triangles of
		// its own after its fronts, in the order the line gives: back i = front t's corners (v1, v0, v2) as pasm makes them
		// (ApeToKongFormat.cpp 757-765: the front's vertex, normal negated), turned r corners on (r = 1: (v0, v2, v1)).  pasm cuts a back
		// on its own at the vis cells, so where it cut a designers' triangle the back pieces come out in another order and from other
		// first corners than the front pieces (Station 1's rails, 12/08); every front named once.  Material and triangle numbers as
		// apeinfo -tris gives them after every other edit (this runs after the order lines).  Opt-in per world; returns a report line...
		public static string WriteBacks( ApeFile f, List<string> Lines ) {
			int nTris = 0;
			foreach( string sLine in Lines ) {
				string[] a = sLine.Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries );
				if( a.Length != 3 ) throw new Exception( "#! backs: want <segment> <material> <list>: " + sLine );
				ApeSegment sg = f.Segments.First( s => s.Name.Equals( a[0], StringComparison.OrdinalIgnoreCase ) );
				ApeMaterial m = sg.Materials[int.Parse( a[1] )];
				if( m.Layers.Count == 0 || m.Layers[0].TwoSided == 0 ) throw new Exception( "#! backs: " + a[0] + " material " + a[1] + " is not two-sided" );
				int nFronts = (int)m.NumIndices / 3;
				var Seen = new HashSet<int>();
				var Add = new List<uint>();
				foreach( string sItem in a[2].Split( ',' ) ) {
					string[] tr = sItem.Split( '.' );
					int t = int.Parse( tr[0] ), r = tr.Length > 1 ? int.Parse( tr[1] ) : 0;
					if( t < 0 || t >= nFronts || r < 0 || r > 2 || !Seen.Add( t ) ) throw new Exception( "#! backs: bad or repeated item " + sItem + " in " + a[0] + " material " + a[1] );
					int n = (int)m.FirstIndex + t * 3;
					uint[] Back = { sg.Indices[n + 1], sg.Indices[n], sg.Indices[n + 2] };
					for( int k = 0; k < 3; k++ ) {
						BinWriter Wv = new BinWriter();
						sg.Verts[(int)Back[(k + r) % 3]].Write( Wv );
						ApeVert c = ApeVert.Read( new ApeReader( Wv.ToArray() ) );
						c.Norm = new Vec3( -c.Norm.X, -c.Norm.Y, -c.Norm.Z );
						sg.Verts.Add( c );
						Add.Add( (uint)(sg.Verts.Count - 1) );
					}
				}
				if( Seen.Count != nFronts ) throw new Exception( "#! backs: " + a[0] + " material " + a[1] + " names " + Seen.Count + " of its " + nFronts + " fronts" );
				// (the backs right after the fronts; later materials' indices move on)...
				uint nAt = m.FirstIndex + m.NumIndices;
				foreach( ApeMaterial mm in sg.Materials ) if( mm != m && mm.FirstIndex >= nAt ) mm.FirstIndex += (uint)Add.Count;
				sg.Indices.InsertRange( (int)nAt, Add );
				m.NumIndices += (uint)Add.Count;
				foreach( ApeLayer l in m.Layers ) l.TwoSided = 0;
				nTris += Add.Count / 3;
			}
			return string.Format( "backs: {0} back faces written out in {1} materials", nTris, Lines.Count );
		}

#if LMTOOLS
		// pasm's lit area metric of a source (CLightingSolution::CalcSampleSize()): over the triangles it lightmaps, in the
		// order their corners are written, |v1 - v0| * |v2 - v0| in floats; a two-sided material's back face (v1, v0, v2,
		// ApeToKongFormat.cpp) too...
		public static double SourceAreaMetric( ApeFile f, out int nTris ) {
			float fArea = 0;
			nTris = 0;
			Func<ApeVert, ApeVert, ApeVert, float> Term = ( a, b, c ) => {
				float sx = b.Pos.X - a.Pos.X, sy = b.Pos.Y - a.Pos.Y, sz = b.Pos.Z - a.Pos.Z, tx = c.Pos.X - a.Pos.X, ty = c.Pos.Y - a.Pos.Y, tz = c.Pos.Z - a.Pos.Z;
				return (float)Math.Sqrt( sx * sx + sy * sy + sz * sz ) * (float)Math.Sqrt( tx * tx + ty * ty + tz * tz );
			};
			foreach( ApeSegment sg in f.Segments ) foreach( ApeMaterial m in sg.Materials ) {
				uint n = m.Flags | m.Commands.Flags;
				if( (n & 0xa5) != 0 ) continue;
				int nShader = m.Commands.ShaderNum;
				if( nShader == 18 || nShader == 31 ) continue;
				bool bTwo = m.Layers.Count > 0 && m.Layers[0].TwoSided != 0;
				for( uint i = m.FirstIndex; i + 2 < m.FirstIndex + m.NumIndices; i += 3 ) {
					ApeVert a = sg.Verts[(int)sg.Indices[(int)i]], b = sg.Verts[(int)sg.Indices[(int)i + 1]], c = sg.Verts[(int)sg.Indices[(int)i + 2]];
					fArea += Term( a, b, c ); nTris++;
					if( bTwo ) { fArea += Term( b, a, c ); nTris++; }
				}
			}
			return fArea;
		}

		// lmbudgetsrc <source .wld> [<sample size>]: the source's lit area metric, the sample size each budget gives it, and
		// with a sample size, the budgets that give it...
		public static int BudgetSrc( string[] asArgs ) {
			ApeFile f = ApeFile.Read( File.ReadAllBytes( asArgs[1] ) );
			int nTris;
			double fA = SourceAreaMetric( f, out nTris );
			Console.WriteLine( string.Format( IC, "{0}: {1} lit triangles, area metric {2:0.###}", Path.GetFileName( asArgs[1] ), nTris, fA ) );
			if( asArgs.Length > 2 ) {
				double fSample = double.Parse( asArgs[2], IC ), fMin, fMax;
				LightMapSettings.BudgetRange( fA, fSample, out fMin, out fMax );
				Console.WriteLine( string.Format( IC, "  sample size {0}: budgets {1:0.###} to {2:0.###} MB; {3} chosen", fSample, fMin, fMax, LightMapSettings.RoundIn( fMin, fMax ) ) );
			}
			return 0;
		}

		// apevborder <mst> <world> <in .wld> <out .wld> [-mode n]: <in>'s triangles (a decompile of that world) put in the
		// order the compiled world's vertex buffers imply.  pasm numbers a VB's vertices as its input triangles first use
		// them, so a triangle came no earlier than its newest corner: each triangle is found in the compiled world by its
		// corners (1 mm, same volume mesh) and keyed (volume, VB, newest corner's index); within each material its
		// triangles are sorted by that key (ties keep their order), each segment's materials by their first key.
		// -mode 1: newest corner, then oldest; -mode 2: the sum of the three...
		public static int VBOrder( string[] asArgs ) {
			Func<string, string> Opt = k => { int i = Array.IndexOf( asArgs, k ); return i > 0 && i + 1 < asArgs.Length ? asArgs[i + 1] : null; };
			int nMode = Opt( "-mode" ) != null ? int.Parse( Opt( "-mode" ) ) : 0;
			byte[] a = File.ReadAllBytes( asArgs[3] );
			ApeFile f = ApeFile.Read( a );
			if( !a.SequenceEqual( f.Write() ) ) { Console.WriteLine( "{0}: doesn't rewrite byte for byte; left alone", asArgs[3] ); return 1; }
			Func<Vec3, string> P = v => Math.Round( v.X * 1000.0 ) + "," + Math.Round( v.Y * 1000.0 ) + "," + Math.Round( v.Z * 1000.0 );
			Func<string[], string> Key = k => { string[] s = k.OrderBy( x => x, StringComparer.Ordinal ).ToArray(); return s[0] + "|" + s[1] + "|" + s[2]; };
			var Place = new Dictionary<string, Queue<double>>();
			using( Mst M = new Mst( asArgs[1] ) ) {
				MstEntry e = M.Entries.First( x => x.Ext == "wld" && string.Equals( x.Base, asArgs[2], StringComparison.OrdinalIgnoreCase ) );
				XbWorld w = XbWorld.Read( M, e );
				for( int nVol = 0; nVol < w.Meshes.Count; nVol++ ) {
					XbMesh Mesh = w.Meshes[nVol];
					foreach( XbMaterial x in Mesh.Materials ) foreach( XbCluster c in x.Clusters ) foreach( int[] t in Mesh.Triangles( c ) ) {
						int nMax = Math.Max( t[0], Math.Max( t[1], t[2] ) ), nMin = Math.Min( t[0], Math.Min( t[1], t[2] ) );
						int nMid = t[0] + t[1] + t[2] - nMax - nMin; double fKey = nMode == 1 ? nMax + nMin / 1048576.0 : nMode == 2 ? t[0] + t[1] + t[2] : nMode == 3 ? nMax + nMid / 1048576.0 + nMin / 1099511627776.0 : nMode == 4 ? nMax - nMin / 1048576.0 : nMax;
						fKey += (nVol * 64.0 + c.VB) * 4194304.0;
						string k = Key( t.Select( i => P( Mesh.GetVertex( c.VB, i ).Pos ) ).ToArray() );
						Queue<double> q; if( !Place.TryGetValue( k, out q ) ) Place[k] = q = new Queue<double>();
						q.Enqueue( fKey );
					}
				}
			}
			int nFound = 0, nNot = 0;
			foreach( ApeSegment sg in f.Segments ) {
				var Groups = new List<Tuple<double, ApeMaterial, List<uint>>>();
				foreach( ApeMaterial m in sg.Materials ) {
					var Tris = new List<Tuple<double, int, uint[]>>();
					double fLast = 0;
					int n = 0;
					for( uint i = m.FirstIndex; i + 2 < m.FirstIndex + m.NumIndices; i += 3 ) {
						uint[] t = { sg.Indices[(int)i], sg.Indices[(int)i + 1], sg.Indices[(int)i + 2] };
						string k = Key( t.Select( x => P( sg.Verts[(int)x].Pos ) ).ToArray() );
						Queue<double> q;
						double fAt;
						if( Place.TryGetValue( k, out q ) && q.Count > 0 ) { fAt = q.Dequeue(); nFound++; } else { fAt = fLast; nNot++; }
						fLast = fAt;
						Tris.Add( Tuple.Create( fAt, n++, t ) );
					}
					var Sorted = Tris.OrderBy( x => x.Item1 ).ThenBy( x => x.Item2 ).ToList();
					Groups.Add( Tuple.Create( Sorted.Count > 0 ? Sorted[0].Item1 : double.MaxValue, m, Sorted.SelectMany( x => x.Item3 ).ToList() ) );
				}
				var Idx = new List<uint>();
				var Ms = new List<ApeMaterial>();
				foreach( var g in Groups.OrderBy( x => x.Item1 ) ) {
					g.Item2.FirstIndex = (uint)Idx.Count;
					Idx.AddRange( g.Item3 );
					Ms.Add( g.Item2 );
				}
				sg.Indices = Idx; sg.Materials = Ms;
			}
			File.WriteAllBytes( asArgs[4], f.Write() );
			Console.WriteLine( "{0}: {1} triangles keyed by the compiled VBs, {2} not found there", Path.GetFileName( asArgs[4] ), nFound, nNot );
			return 0;
		}

		// orderdiag <mst> <world> <source .wld>: the source's triangles walked in its own order (segments, materials, triangles,
		// corners), each found in the compiled world by its corners; per compiled VB, the walk's first use of each vertex
		// against the vertex's index there: how often a vertex is first used in index order, the longest such runs, and the
		// order the walk meets the compiled volumes and materials in...
		public static int OrderDiag( string[] asArgs ) {
			ApeFile f = ApeFile.Read( File.ReadAllBytes( asArgs[3] ) );
			Func<Vec3, string> P = v => Math.Round( v.X * 1000.0 ) + "," + Math.Round( v.Y * 1000.0 ) + "," + Math.Round( v.Z * 1000.0 );
			Func<string[], string> Key = k => { string[] s = k.OrderBy( x => x, StringComparer.Ordinal ).ToArray(); return s[0] + "|" + s[1] + "|" + s[2]; };
			var Where = new Dictionary<string, Queue<int[]>>();	// corners -> (volume, material, VB, i0, i1, i2) with i by corner position
			XbWorld w;
			using( Mst M = new Mst( asArgs[1] ) ) {
				MstEntry e = M.Entries.First( x => x.Ext == "wld" && string.Equals( x.Base, asArgs[2], StringComparison.OrdinalIgnoreCase ) );
				w = XbWorld.Read( M, e );
			}
			for( int nVol = 0; nVol < w.Meshes.Count; nVol++ ) {
				XbMesh Mesh = w.Meshes[nVol];
				for( int nMtl = 0; nMtl < Mesh.Materials.Count; nMtl++ ) foreach( XbCluster c in Mesh.Materials[nMtl].Clusters ) foreach( int[] t in Mesh.Triangles( c ) ) {
					string[] p = t.Select( i => P( Mesh.GetVertex( c.VB, i ).Pos ) ).ToArray();
					string k = Key( p );
					Queue<int[]> q; if( !Where.TryGetValue( k, out q ) ) Where[k] = q = new Queue<int[]>();
					q.Enqueue( new[] { nVol, nMtl, c.VB, t[0], t[1], t[2] } );
				}
			}
			var Seen = new Dictionary<long, HashSet<int>>();	// (volume, VB) -> vertices used so far
			var Next = new Dictionary<long, int>();				// (volume, VB) -> the walk's count of new vertices
			int nTris = 0, nFound = 0, nNew = 0, nInOrder = 0;
			var VolOrder = new List<int>(); var MtlOrder = new List<string>();
			var RunLens = new List<int>(); int nRun = 0;
			// (-bymtl: the walk grouped by the compiled volume and material the triangles landed in, in that index order,
			// the source's order kept within each)
			var Walk = new List<Tuple<ApeSegment, uint>>();
			foreach( ApeSegment sg in f.Segments ) foreach( ApeMaterial m in sg.Materials ) for( uint i = m.FirstIndex; i + 2 < m.FirstIndex + m.NumIndices; i += 3 ) Walk.Add( Tuple.Create( sg, i ) );
			if( asArgs.Contains( "-bymtl" ) ) {
				var Peek = new Dictionary<string, Queue<int[]>>( Where.ToDictionary( kv => kv.Key, kv => new Queue<int[]>( kv.Value ) ) );
				Walk = Walk.Select( ( x, n ) => {
					ApeSegment sg = x.Item1; uint i = x.Item2;
					string[] p = { P( sg.Verts[(int)sg.Indices[(int)i]].Pos ), P( sg.Verts[(int)sg.Indices[(int)i + 1]].Pos ), P( sg.Verts[(int)sg.Indices[(int)i + 2]].Pos ) };
					Queue<int[]> q; long k = long.MaxValue;
					if( Peek.TryGetValue( Key( p ), out q ) && q.Count > 0 ) { int[] y = q.Dequeue(); k = y[0] * 100000L + y[1]; }
					return Tuple.Create( k, n, x );
				} ).OrderBy( x => x.Item1 ).ThenBy( x => x.Item2 ).Select( x => x.Item3 ).ToList();
			}
			foreach( var Step in Walk ) {
				ApeSegment sg = Step.Item1;
				{ uint i = Step.Item2;
					nTris++;
					string[] p = { P( sg.Verts[(int)sg.Indices[(int)i]].Pos ), P( sg.Verts[(int)sg.Indices[(int)i + 1]].Pos ), P( sg.Verts[(int)sg.Indices[(int)i + 2]].Pos ) };
					Queue<int[]> q;
					if( !Where.TryGetValue( Key( p ), out q ) || q.Count == 0 ) continue;
					int[] x = q.Dequeue(); nFound++;
					if( VolOrder.Count == 0 || VolOrder[VolOrder.Count - 1] != x[0] ) VolOrder.Add( x[0] );
					string sM = x[0] + ":" + x[1];
					if( MtlOrder.Count == 0 || MtlOrder[MtlOrder.Count - 1] != sM ) MtlOrder.Add( sM );
					long nKey = x[0] * 1000L + x[2];
					HashSet<int> S; if( !Seen.TryGetValue( nKey, out S ) ) { Seen[nKey] = S = new HashSet<int>(); Next[nKey] = 0; }
					foreach( int v in new[] { x[3], x[4], x[5] } ) {
						if( S.Add( v ) ) {
							nNew++;
							if( v == Next[nKey] ) { nInOrder++; nRun++; } else { if( nRun > 0 ) RunLens.Add( nRun ); nRun = 0; }
							Next[nKey] = Math.Max( Next[nKey], v + 1 );
						}
					}
				}
			}
			if( nRun > 0 ) RunLens.Add( nRun );
			Console.WriteLine( "{0} source triangles, {1} found compiled; {2} vertices first used, {3} of them ({4:0.0}%) as the next index of their VB; runs: {5} (longest {6})",
				nTris, nFound, nNew, nInOrder, 100.0 * nInOrder / Math.Max( 1, nNew ), RunLens.Count, RunLens.Count > 0 ? RunLens.Max() : 0 );
			Console.WriteLine( "volumes in walk order: {0} changes; first: {1}", VolOrder.Count, string.Join( " ", VolOrder.Take( 30 ) ) );
			Console.WriteLine( "compiled materials in walk order: {0} changes ({1} materials); first: {2}", MtlOrder.Count, MtlOrder.Distinct().Count(), string.Join( " ", MtlOrder.Take( 30 ) ) );
			return 0;
		}

#endif
		// The compiled world's triangles: id "<volume>.<material>.<cluster>.<triangle>", corners' key, centre, texture...
		class _CTri { public string Id; public int Vol, Mtl, Clu, Tri; public string Key, Tex, Wind; public Vec3 C, PA, PB, PD; public double NX, NY, NZ; public bool InList; }
		static string _PKey( Vec3 v ) { return Math.Round( v.X * 1000.0 ) + "," + Math.Round( v.Y * 1000.0 ) + "," + Math.Round( v.Z * 1000.0 ); }
		static string _Cyc( string a, string b, string c ) {	// (the corners in winding order, from the ordinal least: two triangles of the same corners wind the same way when equal)...
			string[] s = { a, b, c }; int k = 0; for( int i = 1; i < 3; i++ ) if( string.CompareOrdinal( s[i], s[k] ) < 0 ) k = i;
			return s[k] + "|" + s[(k + 1) % 3] + "|" + s[(k + 2) % 3];
		}
		static string _TKey( string a, string b, string c ) { string[] s = { a, b, c }; Array.Sort( s, StringComparer.Ordinal ); return s[0] + "|" + s[1] + "|" + s[2]; }
		static List<_CTri> _CompiledTris( XbWorld w ) {
			var L = new List<_CTri>();
			for( int nVol = 0; nVol < w.Meshes.Count; nVol++ ) {
				XbMesh Mesh = w.Meshes[nVol];
				for( int nMtl = 0; nMtl < Mesh.Materials.Count; nMtl++ ) {
					XbMaterial x = Mesh.Materials[nMtl];
					string sTex = x.Layers[0] != null ? x.Layers[0].Name.ToLowerInvariant() : "-";
					for( int nClu = 0; nClu < x.Clusters.Count; nClu++ ) {
						XbCluster c = x.Clusters[nClu];
						List<int[]> Tris = Mesh.Triangles( c );
						for( int t = 0; t < Tris.Count; t++ ) {
							Vec3 a = Mesh.GetVertex( c.VB, Tris[t][0] ).Pos, b = Mesh.GetVertex( c.VB, Tris[t][1] ).Pos, d = Mesh.GetVertex( c.VB, Tris[t][2] ).Pos;
							L.Add( new _CTri { Id = nVol + "." + nMtl + "." + nClu + "." + t, Vol = nVol, Mtl = nMtl, Clu = nClu, Tri = t, Key = _TKey( _PKey( a ), _PKey( b ), _PKey( d ) ), Tex = sTex,
								C = new Vec3( (a.X + b.X + d.X) / 3, (a.Y + b.Y + d.Y) / 3, (a.Z + b.Z + d.Z) / 3 ), Wind = _Cyc( _PKey( a ), _PKey( b ), _PKey( d ) ),
								NX = ((double)b.Y - a.Y) * ((double)d.Z - a.Z) - ((double)b.Z - a.Z) * ((double)d.Y - a.Y),
								NY = ((double)b.Z - a.Z) * ((double)d.X - a.X) - ((double)b.X - a.X) * ((double)d.Z - a.Z),
								NZ = ((double)b.X - a.X) * ((double)d.Y - a.Y) - ((double)b.Y - a.Y) * ((double)d.X - a.X),
								PA = a, PB = b, PD = d, InList = t < c.ListTriCount } );
						}
					}
				}
			}
			return L;
		}

#if LMTOOLS
		// pasm's emission order of one cut triangle's pieces in one volume (KongTriClipper.cpp): ClipToPlane builds the polygon
		// Sutherland-Hodgman fashion from the parent's corner 0 (the cut points are piece corners on the parent's edges), then
		// _GetBestTriangulation tries every start corner and keeps the fan whose worst triangle (_GetValue, in floats) scores
		// best, first among equals, emitting (s, s+1, s+2), (s, s+2, s+3)...  Null when the pieces are not one such fan...
		static List<_CTri> _FanOrder( Vec3[] P, List<_CTri> Pieces ) {
			var All = new Dictionary<string, Vec3>();
			foreach( _CTri t in Pieces ) foreach( Vec3 q in new Vec3[] { t.PA, t.PB, t.PD } ) All[_PKey3( q )] = q;
			string[] pk = P.Select( _PKey3 ).ToArray();
			bool[] ins = pk.Select( k => All.ContainsKey( k ) ).ToArray();
			if( ins.All( x => x ) || !ins.Any( x => x ) ) return null;
			Func<int, int, Vec3?> Cut = ( a, b ) => {
				Vec3 A = P[a], B = P[b];
				double dx = (double)B.X - A.X, dy = (double)B.Y - A.Y, dz = (double)B.Z - A.Z, L2 = dx * dx + dy * dy + dz * dz;
				double fBest = double.MaxValue; Vec3? r = null;
				foreach( var kv in All ) {
					if( pk.Contains( kv.Key ) ) continue;
					Vec3 c = kv.Value;
					double tt = (((double)c.X - A.X) * dx + ((double)c.Y - A.Y) * dy + ((double)c.Z - A.Z) * dz) / L2;
					if( tt < -1e-4 || tt > 1 + 1e-4 ) continue;
					double ox = (double)c.X - (A.X + tt * dx), oy = (double)c.Y - (A.Y + tt * dy), oz = (double)c.Z - (A.Z + tt * dz);
					double off = Math.Sqrt( ox * ox + oy * oy + oz * oz );
					if( off < 0.002 && off < fBest ) { fBest = off; r = c; }
				}
				return r;
			};
			var Poly = new List<Vec3>();
			for( int i = 0; i < 3; i++ ) {
				int pr = (i + 2) % 3;
				if( ins[i] ) {
					if( !ins[pr] ) { Vec3? c = Cut( pr, i ); if( c == null ) return null; Poly.Add( c.Value ); }
					Poly.Add( P[i] );
				} else if( ins[pr] ) { Vec3? c = Cut( pr, i ); if( c == null ) return null; Poly.Add( c.Value ); }
			}
			if( Poly.Count - 2 != Pieces.Count ) return null;
			double nx = ((double)P[1].Y - P[0].Y) * ((double)P[2].Z - P[0].Z) - ((double)P[1].Z - P[0].Z) * ((double)P[2].Y - P[0].Y);
			double ny = ((double)P[1].Z - P[0].Z) * ((double)P[2].X - P[0].X) - ((double)P[1].X - P[0].X) * ((double)P[2].Z - P[0].Z);
			double nz = ((double)P[1].X - P[0].X) * ((double)P[2].Y - P[0].Y) - ((double)P[1].Y - P[0].Y) * ((double)P[2].X - P[0].X);
			List<int[]> Best = null; float fBestW = 0;
			foreach( int nSign in new int[] { -1, 1 } ) {
				float fnx = (float)(nSign * nx), fny = (float)(nSign * ny), fnz = (float)(nSign * nz);
				for( int st = 0; st < Poly.Count; st++ ) {
					float fW; List<int[]> Tr = _Fan( Poly, st, fnx, fny, fnz, out fW );
					if( Tr != null && (Best == null || fW > fBestW) ) { Best = Tr; fBestW = fW; }
				}
				if( Best != null ) break;
			}
			if( Best == null ) return null;
			var Out = new List<_CTri>(); var Used = new HashSet<_CTri>();
			foreach( int[] tr in Best ) {
				string sK = string.Join( "|", tr.Select( j => _PKey3( Poly[j] ) ).OrderBy( x => x, StringComparer.Ordinal ) );
				_CTri hit = Pieces.FirstOrDefault( x => !Used.Contains( x ) && string.Join( "|", new Vec3[] { x.PA, x.PB, x.PD }.Select( _PKey3 ).OrderBy( y => y, StringComparer.Ordinal ) ) == sK );
				if( hit == null ) return null;
				Used.Add( hit ); Out.Add( hit );
			}
			return Out;
		}
		static string _PKey3( Vec3 v ) { return Math.Round( (double)v.X * 1000 ) + "," + Math.Round( (double)v.Y * 1000 ) + "," + Math.Round( (double)v.Z * 1000 ); }
		// pasm's _GetValue (KongTriClipper.cpp 1826) in floats; NaN when the triangle faces away...
		static float _FanValue( Vec3 v0, Vec3 v1, Vec3 v2, float fnx, float fny, float fnz ) {
			float ax = v0.X - v1.X, ay = v0.Y - v1.Y, az = v0.Z - v1.Z, bx = v0.X - v2.X, by = v0.Y - v2.Y, bz = v0.Z - v2.Z;
			float cx = by * az - bz * ay, cy = bz * ax - bx * az, cz = bx * ay - by * ax;
			float fDot = cx * fnx + cy * fny + cz * fnz;
			if( fDot < 0.001f ) return float.NaN;
			float dx = v1.X - v2.X, dy = v1.Y - v2.Y, dz = v1.Z - v2.Z;
			float f01 = (float)Math.Sqrt( ax * ax + ay * ay + az * az ), f12 = (float)Math.Sqrt( dx * dx + dy * dy + dz * dz ), f02 = (float)Math.Sqrt( bx * bx + by * by + bz * bz );
			if( f01 > f12 && f01 > f02 ) return (f12 + f02) / f01;
			if( f02 > f12 && f02 > f01 ) return (f12 + f01) / f02;
			return f12 > 0 ? (f01 + f02) / f12 : float.NaN;
		}
		// pasm's _Triangulate (1910) from one start: the fan's triangles and its worst value, null when it fails...
		static List<int[]> _Fan( List<Vec3> Poly, int nStart, float fnx, float fny, float fnz, out float fWorst ) {
			int m = Poly.Count; bool[] abRem = new bool[m]; var Tr = new List<int[]>(); fWorst = float.MaxValue;
			int nLeft = m, nSt = nStart, nLastGood = 0, nGuard = 0;
			while( true ) {
				if( ++nGuard > 4 * m * m ) return null;
				int i = nSt, c = 0;
				while( abRem[i] ) { i = (i + 1) % m; if( ++c > m ) return null; }
				int v0 = i, j = v0;
				while( j == v0 || abRem[j] ) j = (j + 1) % m;
				int v1 = j;
				while( j == v1 || j == v0 || abRem[j] ) j = (j + 1) % m;
				int v2 = j;
				float fV = _FanValue( Poly[v0], Poly[v1], Poly[v2], fnx, fny, fnz );
				if( float.IsNaN( fV ) ) { nSt = (nSt + 1) % m; if( nSt == nLastGood ) return null; continue; }
				fWorst = Math.Min( fWorst, fV ); Tr.Add( new int[] { v0, v1, v2 } );
				if( --nLeft < 3 ) break;
				abRem[v1] = true; nLastGood = nSt;
			}
			return Tr;
		}

		// The source's walk (segments, materials, triangles) as the compiled triangles in that order: each found by its
		// corners; a compiled triangle no source triangle is (pasm cut it at a volume's edge) goes right after the source
		// triangle of its texture that its centre lies on, in the compiled order; any left at the end.  Written as runs...
		static List<string> _OrderLines( XbWorld w, ApeFile f, out string sNote ) {
			List<_CTri> C = _CompiledTris( w );
			// (UNPASM_ORDER_PLAIN=1: the order as before 11/29, which does not look at which way a triangle faces...)
			bool bFacing = Environment.GetEnvironmentVariable( "UNPASM_ORDER_PLAIN" ) != "1";
			var ByKey = new Dictionary<string, List<_CTri>>();
			foreach( _CTri t in C ) { List<_CTri> q; if( !ByKey.TryGetValue( t.Key, out q ) ) ByKey[t.Key] = q = new List<_CTri>(); q.Add( t ); }
			var Rank = new Dictionary<_CTri, double>();
			var Parent = new Dictionary<_CTri, int>();	// (a piece's source triangle, as its index in SrcTris)
			int nPlace = 0, nWhole = 0;
			var SrcTris = new List<Tuple<int, Vec3, Vec3, Vec3, string>>();	// (place, corners, texture) of source triangles not found whole
			// (each source place's kind: the place where the walk first met its material's kind, as pasm makes its materials...)
			var KindFirst = new Dictionary<string, int>();
			var SrcKindAt = new List<int>();
			foreach( ApeSegment sg in f.Segments ) foreach( ApeMaterial m in sg.Materials ) {
				string sTex = (m.Layers.Count > 0 ? m.Layers[0].Texnames[0] ?? "" : "").ToLowerInvariant();
				string sKind = _KindKey( m );
				int nKindAt;
				if( !KindFirst.TryGetValue( sKind, out nKindAt ) ) KindFirst[sKind] = nKindAt = nPlace;
				for( uint i = m.FirstIndex; i + 2 < m.FirstIndex + m.NumIndices; i += 3 ) {
					Vec3 a = sg.Verts[(int)sg.Indices[(int)i]].Pos, b = sg.Verts[(int)sg.Indices[(int)i + 1]].Pos, d = sg.Verts[(int)sg.Indices[(int)i + 2]].Pos;
					int nAt = nPlace++;
					SrcKindAt.Add( nKindAt );
					List<_CTri> q;
					if( ByKey.TryGetValue( _TKey( _PKey( a ), _PKey( b ), _PKey( d ) ), out q ) && q.Count > 0 ) {
						// (of the compiled triangles with these corners, the first that winds as this one does: a face and its back
						// share the corners, and pasm's walk meets them in the source's order...)
						int nAt2 = 0;
						if( bFacing ) { string sW = _Cyc( _PKey( a ), _PKey( b ), _PKey( d ) ); int n = q.FindIndex( x => x.Wind == sW ); if( n >= 0 ) nAt2 = n; }
						Rank[q[nAt2]] = nAt; q.RemoveAt( nAt2 ); nWhole++;
					}
					else SrcTris.Add( Tuple.Create( nAt, a, b, d, sTex ) );
				}
			}
			// (pieces: the source triangle of the same texture whose plane is within 0.05 and that holds the centre)
			int nPieces = 0, nLost = 0;
			var Grid = new Dictionary<long, List<int>>();
			const double G = 16.0;
			Func<double, double, double, long> Cell = ( x, y, z ) => (((long)Math.Floor( x / G ) & 0x1fffff) << 42) | (((long)Math.Floor( y / G ) & 0x1fffff) << 21) | ((long)Math.Floor( z / G ) & 0x1fffff);
			for( int k = 0; k < SrcTris.Count; k++ ) {
				var s = SrcTris[k];
				double x0 = Math.Min( s.Item2.X, Math.Min( s.Item3.X, s.Item4.X ) ), x1 = Math.Max( s.Item2.X, Math.Max( s.Item3.X, s.Item4.X ) );
				double y0 = Math.Min( s.Item2.Y, Math.Min( s.Item3.Y, s.Item4.Y ) ), y1 = Math.Max( s.Item2.Y, Math.Max( s.Item3.Y, s.Item4.Y ) );
				double z0 = Math.Min( s.Item2.Z, Math.Min( s.Item3.Z, s.Item4.Z ) ), z1 = Math.Max( s.Item2.Z, Math.Max( s.Item3.Z, s.Item4.Z ) );
				if( (x1 - x0) * (y1 - y0) * (z1 - z0) / (G * G * G) > 4096 ) continue;
				for( double gx = Math.Floor( x0 / G ); gx <= Math.Floor( x1 / G ); gx++ ) for( double gy = Math.Floor( y0 / G ); gy <= Math.Floor( y1 / G ); gy++ ) for( double gz = Math.Floor( z0 / G ); gz <= Math.Floor( z1 / G ); gz++ ) {
					long c = Cell( gx * G, gy * G, gz * G );
					List<int> l; if( !Grid.TryGetValue( c, out l ) ) Grid[c] = l = new List<int>();
					l.Add( k );
				}
			}
			// (UNPASM_ORDER_FIX6=1: fix6's piece rule, without the corner test and pasm's emission order...)
			bool bCorners = bFacing && Environment.GetEnvironmentVariable( "UNPASM_ORDER_FIX6" ) != "1";
			var Left = C.Where( t => !Rank.ContainsKey( t ) ).ToList();
			foreach( _CTri t in Left ) {
				List<int> l;
				double fBest = double.MaxValue, fBestOut = double.MaxValue; int nBest = -1; bool bBestAgrees = false;
				if( Grid.TryGetValue( Cell( t.C.X, t.C.Y, t.C.Z ), out l ) ) {
					foreach( int k in l ) {
						var s = SrcTris[k];
						if( s.Item5 != t.Tex ) continue;
						double e1x = s.Item3.X - s.Item2.X, e1y = s.Item3.Y - s.Item2.Y, e1z = s.Item3.Z - s.Item2.Z, e2x = s.Item4.X - s.Item2.X, e2y = s.Item4.Y - s.Item2.Y, e2z = s.Item4.Z - s.Item2.Z;
						double nx = e1y * e2z - e1z * e2y, ny = e1z * e2x - e1x * e2z, nz = e1x * e2y - e1y * e2x, nn = nx * nx + ny * ny + nz * nz;
						if( nn < 1e-12 ) continue;
						double px = t.C.X - s.Item2.X, py = t.C.Y - s.Item2.Y, pz = t.C.Z - s.Item2.Z;
						double fOff = Math.Abs( (px * nx + py * ny + pz * nz) / Math.Sqrt( nn ) );
						if( fOff > 0.05 ) continue;
						double u = ((py * e2z - pz * e2y) * nx + (pz * e2x - px * e2z) * ny + (px * e2y - py * e2x) * nz) / nn;
						double v = ((e1y * pz - e1z * py) * nx + (e1z * px - e1x * pz) * ny + (e1x * py - e1y * px) * nz) / nn;
						if( u < -0.01 || v < -0.01 || u + v > 1.01 ) continue;
						// (a face and its back share the plane: the source triangle that faces the piece's way first, as pasm cut that
						// one's pieces in place (KongTriClipper.cpp 495); then the nearest plane...)
						bool bAgrees = !bFacing || nx * t.NX + ny * t.NY + nz * t.NZ > 0;
						// (then the source triangle that holds all three of the piece's corners: pasm's pieces lie inside their parent,
						// and a neighbour in the same plane holds the centre of a sliver along their shared edge too; the worst corner's
						// distance outside, in the triangle's own measure, rounded to 1e-4; then the nearest plane...)
						double fOut = 0;
						if( bCorners ) {
							foreach( Vec3 q in new Vec3[] { t.PA, t.PB, t.PD } ) {
								double qx = (double)q.X - s.Item2.X, qy = (double)q.Y - s.Item2.Y, qz = (double)q.Z - s.Item2.Z;
								double uu = ((qy * e2z - qz * e2y) * nx + (qz * e2x - qx * e2z) * ny + (qx * e2y - qy * e2x) * nz) / nn;
								double vv = ((e1y * qz - e1z * qy) * nx + (e1z * qx - e1x * qz) * ny + (e1x * qy - e1y * qx) * nz) / nn;
								fOut = Math.Max( fOut, Math.Max( -uu, Math.Max( -vv, uu + vv - 1 ) ) );
							}
							fOut = Math.Round( fOut, 4 );
						}
						bool bBetter = bAgrees != bBestAgrees ? bAgrees : (fOut != fBestOut ? fOut < fBestOut : fOff < fBest);
						if( nBest < 0 || bBetter ) { fBest = fOff; fBestOut = fOut; nBest = k; bBestAgrees = bAgrees; }
					}
				}
				if( nBest >= 0 ) { Rank[t] = SrcTris[nBest].Item1 + 0.5; nPieces++; Parent[t] = nBest; }
				else { Rank[t] = nPlace + 1; nLost++; }
			}
			// (the pieces of one cut triangle in one compiled material in the order pasm emitted them, KongTriClipper.cpp AddPoly:
			// a fan from one corner of the clipped polygon (_GetBestTriangulation).  Where the pieces are in their cluster's list
			// part the compiled corners keep pasm's own order (apex first, then the fan's next two), so the fan is chained from
			// them: a piece's third corner is the next piece's second; elsewhere pasm's triangulation of the polygon is worked out
			// (_FanOrder); else the compiled order stays...)
			int nChained = 0, nWorked = 0, nKept = 0;
			if( bCorners ) {
				var Groups = new Dictionary<string, List<_CTri>>();
				foreach( _CTri t in C ) {
					int nPar;
					if( !Parent.TryGetValue( t, out nPar ) ) continue;
					string sG = t.Vol + "." + t.Mtl + "/" + nPar;
					List<_CTri> g; if( !Groups.TryGetValue( sG, out g ) ) Groups[sG] = g = new List<_CTri>();
					g.Add( t );
				}
				foreach( var kv in Groups ) {
					List<_CTri> g = kv.Value;
					if( g.Count < 2 ) continue;
					var s = SrcTris[Parent[g[0]]];
					List<_CTri> Seq = null;
					if( g.All( x => x.InList ) && g.Select( x => _PKey3( x.PA ) ).Distinct().Count() == 1 ) {
						var Next = new Dictionary<_CTri, _CTri>(); var Prev = new HashSet<_CTri>();
						foreach( _CTri a in g ) foreach( _CTri b in g ) if( a != b && _PKey3( a.PD ) == _PKey3( b.PB ) ) { Next[a] = b; Prev.Add( b ); }
						var Starts = g.Where( x => !Prev.Contains( x ) ).ToList();
						if( Starts.Count == 1 ) {
							var L = new List<_CTri> { Starts[0] };
							_CTri nx;
							while( L.Count <= g.Count && Next.TryGetValue( L[L.Count - 1], out nx ) ) L.Add( nx );
							if( L.Count == g.Count ) { Seq = L; nChained++; }
						}
					}
					if( Seq == null ) { Seq = _FanOrder( new Vec3[] { s.Item2, s.Item3, s.Item4 }, g ); if( Seq != null ) nWorked++; }
					if( Seq == null ) { nKept++; continue; }
					for( int k = 0; k < Seq.Count; k++ ) Rank[Seq[k]] = s.Item1 + 0.5 + k * 1e-4;
				}
			}
			// (pieces of one source triangle in the compiled order; the stable sort keeps it)
			var Ordered = C.Select( ( t, n ) => Tuple.Create( Rank[t], n, t ) ).OrderBy( x => x.Item1 ).ThenBy( x => x.Item2 ).Select( x => x.Item3 ).ToList();
			var Lines = new List<string>();
			var sb = new StringBuilder();
			for( int i = 0; i < Ordered.Count; ) {
				_CTri a = Ordered[i];
				int n = 1;
				while( i + n < Ordered.Count && Ordered[i + n].Vol == a.Vol && Ordered[i + n].Mtl == a.Mtl && Ordered[i + n].Clu == a.Clu && Ordered[i + n].Tri == a.Tri + n ) n++;
				string sTok = n > 1 ? a.Id + "+" + n : a.Id;
				if( sb.Length + sTok.Length > 4000 ) { Lines.Add( "#! order" + sb.ToString() ); sb.Clear(); }
				sb.Append( ' ' ).Append( sTok );
				i += n;
			}
			if( sb.Length > 0 ) Lines.Add( "#! order" + sb.ToString() );
			int nOrderLines = Lines.Count;
			// (each compiled material's kind place: the kind most of its triangles' source triangles are of, the place where the
			// walk first met that kind, as its place in the walk (source triangles before it; it only orders the kinds):
			// "#! mtlorder <volume>.<material>=<place>"; ApplyOrder sorts each segment's materials by it...)
			var Votes = new Dictionary<string, Dictionary<int, int>>();
			foreach( _CTri t in Ordered ) {
				double r = Rank[t];
				if( r >= nPlace ) continue;
				int nKind = SrcKindAt[(int)Math.Floor( r )];
				string sM = t.Vol + "." + t.Mtl;
				Dictionary<int, int> V; if( !Votes.TryGetValue( sM, out V ) ) Votes[sM] = V = new Dictionary<int, int>();
				int nHave; V.TryGetValue( nKind, out nHave ); V[nKind] = nHave + 1;
			}
			sb.Clear();
			int nMixed = 0;
			foreach( var v in Votes.OrderBy( x => int.Parse( x.Key.Split( '.' )[0] ) ).ThenBy( x => int.Parse( x.Key.Split( '.' )[1] ) ) ) {
				int nKind = v.Value.OrderByDescending( x => x.Value ).ThenBy( x => x.Key ).First().Key;
				if( v.Value.Count > 1 ) nMixed++;
				string sTok = v.Key + "=" + nKind;
				if( sb.Length + sTok.Length > 4000 ) { Lines.Add( "#! mtlorder" + sb.ToString() ); sb.Clear(); }
				sb.Append( ' ' ).Append( sTok );
			}
			if( sb.Length > 0 ) Lines.Add( "#! mtlorder" + sb.ToString() );
			sNote = string.Format( "order: {0} compiled triangles, {1} as source triangles, {2} pieces placed in the source triangle they lie in, {3} at the end; {4} runs on {5} lines; kinds: {6} in the source, {7} compiled materials' kind places ({8} of them with triangles of more than one kind) on {9} lines",
				C.Count, nWhole, nPieces, nLost, Lines.Take( nOrderLines ).Sum( x => x.Split( ' ' ).Length - 2 ), nOrderLines, KindFirst.Count, Votes.Count, nMixed, Lines.Count - nOrderLines );
			return Lines;
		}

		// pasm's triangle normal, as its lightmapper computes it in floats: (v1 - v0) x (v2 - v0), Radiosity.cpp...
		static void _PasmNormal( Vec3 p0, Vec3 p1, Vec3 p2, out float ax, out float ay, out float az ) {
			float e0x = p1.X - p0.X, e0y = p1.Y - p0.Y, e0z = p1.Z - p0.Z, e1x = p2.X - p0.X, e1y = p2.Y - p0.Y, e1z = p2.Z - p0.Z;
			ax = Math.Abs( e0y * e1z - e0z * e1y ); ay = Math.Abs( e0z * e1x - e0x * e1z ); az = Math.Abs( e0x * e1y - e0y * e1x );
		}

		// The axis pasm's chart grouping gives a normal (FindST: ties go to x, then y) and the one its chart layout projects
		// along (AllocateLightMapForVolume: strict tests, so anything else is z)...
		static int _GroupAxis( float ax, float ay, float az ) { return ax >= ay && ax >= az ? 0 : (ay >= ax && ay >= az ? 1 : 2); }
		static int _LayoutAxis( float ax, float ay, float az ) { return ax > ay && ax > az ? 0 : (ay > ax && ay > az ? 1 : 2); }

		// pasm lays a lightmap chart out along the axis its first triangle's normal leans to most, by strict tests: a face at
		// 45 degrees between x and y (|x| = |y| > |z| exactly in pasm's floats: chamfers, Station 1's lamp housings) falls to
		// z, along its own plane, and the whole chart collapses to a line that reads one texel (black where the light comes
		// from the side; retail's compile had none: 204 triangles in 17 worlds on 11/20, Mines 1 3658 square units).  Each
		// such triangle has one corner moved 0.001 along x, y or z (with every vertex at that point, so nothing comes apart),
		// the first move that leaves it and every triangle at that corner neither tied nor on another axis...
		public static string BreakChartTies( ApeFile f ) {
			const float MOVE = 0.001f;
			var Tris = new List<ApeVert[]>();
			foreach( ApeSegment Seg in f.Segments ) foreach( ApeMaterial Mtl in Seg.Materials )
				for( uint i = 0; i + 2 < Mtl.NumIndices; i += 3 )
					Tris.Add( new[] { Seg.Verts[(int)Seg.Indices[(int)(Mtl.FirstIndex + i)]], Seg.Verts[(int)Seg.Indices[(int)(Mtl.FirstIndex + i + 1)]], Seg.Verts[(int)Seg.Indices[(int)(Mtl.FirstIndex + i + 2)]] } );
			Func<Vec3, Tuple<float, float, float>> Key = p => Tuple.Create( p.X, p.Y, p.Z );
			var AtPos = new Dictionary<Tuple<float, float, float>, List<int>>();
			var VertsAt = new Dictionary<Tuple<float, float, float>, List<ApeVert>>();
			for( int t = 0; t < Tris.Count; t++ ) foreach( ApeVert v in Tris[t] ) {
				var k = Key( v.Pos );
				List<int> L; if( !AtPos.TryGetValue( k, out L ) ) AtPos[k] = L = new List<int>();
				if( !L.Contains( t ) ) L.Add( t );
			}
			foreach( ApeSegment Seg in f.Segments ) foreach( ApeVert v in Seg.Verts ) {
				var k = Key( v.Pos );
				List<ApeVert> L; if( !VertsAt.TryGetValue( k, out L ) ) VertsAt[k] = L = new List<ApeVert>();
				L.Add( v );
			}
			// (a triangle's normal with one point taken somewhere else...)
			Func<int, Tuple<float, float, float>, Vec3, float[]> NormalWith = ( t, kFrom, pTo ) => {
				Vec3[] P = Tris[t].Select( v => Key( v.Pos ).Equals( kFrom ) ? pTo : v.Pos ).ToArray();
				float ax, ay, az; _PasmNormal( P[0], P[1], P[2], out ax, out ay, out az );
				return new[] { ax, ay, az };
			};
			Func<float[], bool> Tied = n => n[0] == n[1] && n[0] > n[2];
			int nTied = 0, nBroken = 0, nMoved = 0;
			Vec3[] Dirs = { new Vec3( MOVE, 0, 0 ), new Vec3( -MOVE, 0, 0 ), new Vec3( 0, MOVE, 0 ), new Vec3( 0, -MOVE, 0 ), new Vec3( 0, 0, MOVE ), new Vec3( 0, 0, -MOVE ) };
			for( int t = 0; t < Tris.Count; t++ ) {
				float ax, ay, az; _PasmNormal( Tris[t][0].Pos, Tris[t][1].Pos, Tris[t][2].Pos, out ax, out ay, out az );
				if( !(ax == ay && ax > az) ) continue;
				nTied++;
				bool bDone = false;
				foreach( ApeVert c in Tris[t] ) {
					var kFrom = Key( c.Pos );
					foreach( Vec3 d in Dirs ) {
						Vec3 pTo = new Vec3( c.Pos.X + d.X, c.Pos.Y + d.Y, c.Pos.Z + d.Z );
						if( AtPos.ContainsKey( Key( pTo ) ) ) continue;
						bool bOk = true;
						foreach( int u in AtPos[kFrom] ) {
							float[] nNew = NormalWith( u, kFrom, pTo );
							if( Tied( nNew ) ) { bOk = false; break; }
							float bx, by, bz; _PasmNormal( Tris[u][0].Pos, Tris[u][1].Pos, Tris[u][2].Pos, out bx, out by, out bz );
							bool bWasTied = bx == by && bx > bz;
							if( !bWasTied && _GroupAxis( nNew[0], nNew[1], nNew[2] ) != _GroupAxis( bx, by, bz ) ) { bOk = false; break; }
							if( _LayoutAxis( nNew[0], nNew[1], nNew[2] ) != _GroupAxis( nNew[0], nNew[1], nNew[2] ) ) { bOk = false; break; }
						}
						if( !bOk ) continue;
						// (every vertex at that point moves, in every segment, so the triangles there stay joined)
						var kTo = Key( pTo );
						foreach( ApeVert v in VertsAt[kFrom] ) v.Pos = pTo;
						VertsAt[kTo] = VertsAt[kFrom]; VertsAt.Remove( kFrom );
						AtPos[kTo] = AtPos[kFrom]; AtPos.Remove( kFrom );
						nMoved++; bDone = true;
						break;
					}
					if( bDone ) break;
				}
				if( bDone ) nBroken++;
			}
			if( nTied == 0 ) return null;
			return string.Format( "lightmap chart ties: {0} triangles at 45 degrees between x and y in pasm's floats, {1} broken by moving {2} points 0.001{3}",
				nTied, nBroken, nMoved, nTied > nBroken ? string.Format( " ({0} left)", nTied - nBroken ) : "" );
		}

#endif
		// The decompiled world's triangles in the stored order: each found in the compiled world by its corners and given
		// that triangle's place; within each material sorted by place, each segment's materials by their first...
		// (bKinds: each segment's materials by their KIND's first place, then their own.  pasm makes a world ONE segment whose
		// materials are created where its walk over the source (segments, then materials) first meets each kind
		// (ApeToKongFormat.cpp 517-560, KongMatProperties_t::Equals), every volume clones that list in that order
		// (KongToChimp.cpp 185-200), and a volume's lightmap charts are placed in its materials' order (LightingSolution.cpp
		// 2296-2545).  A kind is the record without its index range and without the lightmap name in LIGHTMAP_SLOT, which
		// the designers' source never had and which keeps our lit materials from merging across volumes; its place is the
		// earliest stored place of any found triangle of that kind in any segment (never the fallback place of a triangle
		// not found).  Night Sneak 2, worker 3's build n04: by triangle 5.93 -> 5.00 with the designers' kinds...)
		// (MtlOrder: lmdata's stored kind places, "<volume>.<material>" -> place; with them each material's kind place is the
		// stored place of the compiled material most of its found triangles are in, and bKinds is not needed...)
		// ("#! orderwind": set from the answer before ApplyOrder; the first place of a key whose compiled triangle winds as the
		// source triangle does, else the first place, the other places keeping their order...)
		public static bool OrderWind;
		static int _TakeWind( Queue<int> q, List<_CTri> PlaceTri, string sWind ) {
			int n = q.Count, nGot = -1;
			for( int i = 0; i < n; i++ ) {
				int x = q.Dequeue();
				if( nGot < 0 && PlaceTri[x].Wind == sWind ) { nGot = x; continue; }
				q.Enqueue( x );
			}
			return nGot >= 0 ? nGot : q.Dequeue();
		}
#if LMTOOLS
		public static string ApplyOrder( ApeFile f, XbWorld w, List<string> Order ) { return ApplyOrder( f, w, Order, false, null ); }
		public static string ApplyOrder( ApeFile f, XbWorld w, List<string> Order, bool bKinds, Dictionary<string, int> MtlOrder ) { return ApplyOrder( f, w, Order, bKinds, MtlOrder, null ); }
#endif
		// (BeforeEdits: the keys of the triangles the source had before its "#! apetris" edits, where one of them cuts triangles
		// (-nolmblockcut).  A triangle not found in the stored order that is not one of those is a cut piece: it takes the place
		// of the stored triangle it lies in (the one it was cut from), else its material's first found place.  Without this a
		// material made of pieces only had place -0.999 and went to the front of its segment: we01's grate columns `cBASE
		// te01pnl_32` compiled first in volumes 1 and 19 since X10, where retail has them at places 15 and 12...)
		public static string ApplyOrder( ApeFile f, XbWorld w, List<string> Order, bool bKinds, Dictionary<string, int> MtlOrder, HashSet<string> BeforeEdits ) {
			bool bStored = MtlOrder != null && MtlOrder.Count > 0;
			if( bStored ) bKinds = true;
			List<_CTri> C = _CompiledTris( w );
			var ById = C.ToDictionary( t => t.Id );
			var Place = new Dictionary<string, Queue<int>>();
			var PlaceTri = new List<_CTri>();
			int nPlace = 0;
			foreach( string sTok in Order ) {
				int nPlus = sTok.IndexOf( '+' );
				string sId = nPlus < 0 ? sTok : sTok.Substring( 0, nPlus );
				int n = nPlus < 0 ? 1 : int.Parse( sTok.Substring( nPlus + 1 ) );
				string[] a = sId.Split( '.' );
				for( int k = 0; k < n; k++ ) {
					_CTri t;
					if( !ById.TryGetValue( a[0] + "." + a[1] + "." + a[2] + "." + (int.Parse( a[3] ) + k), out t ) ) { PlaceTri.Add( null ); nPlace++; continue; }
					Queue<int> q; if( !Place.TryGetValue( t.Key, out q ) ) Place[t.Key] = q = new Queue<int>();
					PlaceTri.Add( t );
					q.Enqueue( nPlace++ );
				}
			}
			int nFound = 0, nNot = 0, nStepKeys = 0, nStepTris = 0;
			// (each material's triangles in place order, its first place (as before) and its first FOUND place...)
			var All = new List<Tuple<ApeSegment, List<Tuple<double, ApeMaterial, List<uint>>>>>();
			var Found = new Dictionary<ApeMaterial, double>();
			var StoredAt = new Dictionary<ApeMaterial, double>();
			var MtlTris = new Dictionary<ApeMaterial, List<Tuple<double, int, uint[]>>>();
			var MtlVotes = new Dictionary<ApeMaterial, Dictionary<int, int>>();
			var Pieces = new List<Tuple<ApeSegment, ApeMaterial, int>>();	// (segment, material, index in the material's list)
			foreach( ApeSegment sg in f.Segments ) {
				foreach( ApeMaterial m in sg.Materials ) {
					var Tris = new List<Tuple<double, int, uint[]>>();
					double fLast = -1, fFound = double.MaxValue;
					int n = 0;
					var Votes = new Dictionary<int, int>();
					for( uint i = m.FirstIndex; i + 2 < m.FirstIndex + m.NumIndices; i += 3 ) {
						uint[] t = { sg.Indices[(int)i], sg.Indices[(int)i + 1], sg.Indices[(int)i + 2] };
						Vec3 p0 = sg.Verts[(int)t[0]].Pos, p1 = sg.Verts[(int)t[1]].Pos, p2 = sg.Verts[(int)t[2]].Pos;
						string k = _TKey( _PKey( p0 ), _PKey( p1 ), _PKey( p2 ) );
						Queue<int> q;
						double fAt;
						// (a triangle with a corner "#! apetris -step" moved: by its corners before the steps, which are the compiled
						// triangle's; a float at Trace's 9,900 is 0.001, so the moved corner has another key and the triangle, and every
						// triangle sharing the vertex, had no place: Trace vol 36's needles, 12/23.  Its key as it stands where the
						// stored order has no place left for the one before)...
						if( ApeTris.SteppedFrom.Count > 0 ) {
							Vec3 b0 = ApeTris.BeforeSteps( sg.Name, p0 ), b1 = ApeTris.BeforeSteps( sg.Name, p1 ), b2 = ApeTris.BeforeSteps( sg.Name, p2 );
							string kWas = _TKey( _PKey( b0 ), _PKey( b1 ), _PKey( b2 ) );
							if( kWas != k ) nStepTris++;
							if( kWas != k && Place.TryGetValue( kWas, out q ) && q.Count > 0 ) { k = kWas; p0 = b0; p1 = b1; p2 = b2; nStepKeys++; }
						}
						if( Place.TryGetValue( k, out q ) && q.Count > 0 ) {
							fAt = OrderWind ? _TakeWind( q, PlaceTri, _Cyc( _PKey( p0 ), _PKey( p1 ), _PKey( p2 ) ) ) : q.Dequeue(); nFound++; fFound = Math.Min( fFound, fAt );
							int nStored;
							if( bStored && MtlOrder.TryGetValue( PlaceTri[(int)fAt].Vol + "." + PlaceTri[(int)fAt].Mtl, out nStored ) ) { int nHave; Votes.TryGetValue( nStored, out nHave ); Votes[nStored] = nHave + 1; }
						} else {
							fAt = fLast + 0.001; nNot++;
							if( BeforeEdits != null && !BeforeEdits.Contains( k ) ) Pieces.Add( Tuple.Create( sg, m, Tris.Count ) );
						}
						fLast = fAt;
						Tris.Add( Tuple.Create( fAt, n++, t ) );
					}
					MtlTris[m] = Tris; MtlVotes[m] = Votes;
					Found[m] = fFound;
				}
			}
			// (the cut pieces: each in the first stored triangle no decompiled triangle took that holds its three corners...)
			int nPieces = 0, nPiecesByMtl = 0;
			if( Pieces.Count > 0 ) {
				var Free = new List<Tuple<int, double[]>>();
				foreach( var p in Place ) foreach( int nAt in p.Value ) {
					double[] ad = PlaceTri[nAt].Key.Split( '|' ).SelectMany( s => s.Split( ',' ) ).Select( s => double.Parse( s, CultureInfo.InvariantCulture ) / 1000.0 ).ToArray();
					Free.Add( Tuple.Create( nAt, ad ) );
				}
				Free = Free.OrderBy( x => x.Item1 ).ToList();
				var Late = new List<Tuple<ApeSegment, ApeMaterial, int>>();
				foreach( var pc in Pieces ) {
					var Tris = MtlTris[pc.Item2];
					uint[] t = Tris[pc.Item3].Item3;
					int nIn = -1;
					foreach( var fr in Free ) {
						if( _InTri( fr.Item2, pc.Item1.Verts[(int)t[0]].Pos ) && _InTri( fr.Item2, pc.Item1.Verts[(int)t[1]].Pos ) && _InTri( fr.Item2, pc.Item1.Verts[(int)t[2]].Pos ) ) { nIn = fr.Item1; break; }
					}
					if( nIn < 0 ) { Late.Add( pc ); continue; }
					Tris[pc.Item3] = Tuple.Create( (double)nIn, Tris[pc.Item3].Item2, t );
					Found[pc.Item2] = Math.Min( Found[pc.Item2], nIn );
					int nStored;
					if( bStored && MtlOrder.TryGetValue( PlaceTri[nIn].Vol + "." + PlaceTri[nIn].Mtl, out nStored ) ) { int nHave; MtlVotes[pc.Item2].TryGetValue( nStored, out nHave ); MtlVotes[pc.Item2][nStored] = nHave + 1; }
					nPieces++; nNot--; nFound++;
				}
				// (a piece in no stored triangle: its material's first found place)
				foreach( var pc in Late ) {
					if( Found[pc.Item2] == double.MaxValue ) continue;
					var Tris = MtlTris[pc.Item2];
					Tris[pc.Item3] = Tuple.Create( Found[pc.Item2], Tris[pc.Item3].Item2, Tris[pc.Item3].Item3 );
					nPiecesByMtl++;
				}
			}
			foreach( ApeSegment sg in f.Segments ) {
				var Groups = new List<Tuple<double, ApeMaterial, List<uint>>>();
				foreach( ApeMaterial m in sg.Materials ) {
					var Sorted = MtlTris[m].OrderBy( x => x.Item1 ).ThenBy( x => x.Item2 ).ToList();
					Groups.Add( Tuple.Create( Sorted.Count > 0 ? Sorted[0].Item1 : double.MaxValue, m, Sorted.SelectMany( x => x.Item3 ).ToList() ) );
					var Votes = MtlVotes[m];
					if( Votes.Count > 0 ) StoredAt[m] = Votes.OrderByDescending( x => x.Value ).ThenBy( x => x.Key ).First().Key;
				}
				All.Add( Tuple.Create( sg, Groups ) );
			}
			// (the kinds told from our own materials: the earliest found place of each over every segment, or with stored kind
			// places the earliest stored one, for a material whose triangles all lie in compiled materials lmdata had no
			// source triangle for: pasm's pieces at a volume's edge, Trace's 68...)
			var KindOf = new Dictionary<ApeMaterial, string>();
			var KindAt = new Dictionary<string, double>();
			if( bKinds ) {
				foreach( var a in All ) foreach( var g in a.Item2 ) {
					string sKind = _KindKey( g.Item2 );
					KindOf[g.Item2] = sKind;
					double fAt, fHere;
					if( !KindAt.TryGetValue( sKind, out fAt ) ) fAt = double.MaxValue;
					if( !bStored ) fHere = Found[g.Item2];
					else if( !StoredAt.TryGetValue( g.Item2, out fHere ) ) fHere = double.MaxValue;
					KindAt[sKind] = Math.Min( fAt, fHere );
				}
			}
			int nByKind = 0, nLast = 0, nLastLit = 0;
			int nMoved = 0;
			foreach( var a in All ) {
				ApeSegment sg = a.Item1;
				var Groups = a.Item2;
				var Before = Groups.OrderBy( x => x.Item1 ).ToList();
				List<Tuple<double, ApeMaterial, List<uint>>> Order2 = Before;
				if( bKinds ) {
					// (own place: the first found one; a material with no stored kind place, or with no found triangle in our own
					// kinds, goes after the others (the fallback place of a triangle not found would pull it to the front)...)
					Func<Tuple<double, ApeMaterial, List<uint>>, double> Own = g => Found[g.Item2];
					Func<Tuple<double, ApeMaterial, List<uint>>, double> Kind = g => {
						double fAt;
						if( bStored && StoredAt.TryGetValue( g.Item2, out fAt ) ) return fAt;
						return KindAt[KindOf[g.Item2]];
					};
					Order2 = Groups.Select( ( g, i ) => Tuple.Create( g, i ) ).OrderBy( x => Kind( x.Item1 ) ).ThenBy( x => Own( x.Item1 ) ).ThenBy( x => x.Item2 ).Select( x => x.Item1 ).ToList();
					for( int i = 0; i < Before.Count; i++ ) if( Before[i] != Order2[i] ) nMoved++;
					if( bStored ) foreach( var g in Groups ) {
						if( StoredAt.ContainsKey( g.Item2 ) ) continue;
						if( KindAt[KindOf[g.Item2]] < double.MaxValue ) nByKind++;
						else { nLast++; if( g.Item2.Layers.Count > 0 && !string.IsNullOrEmpty( g.Item2.Layers[0].Texnames[Decompile.LIGHTMAP_SLOT] ) ) nLastLit++; }
					}
				}
				var Idx = new List<uint>();
				var Ms = new List<ApeMaterial>();
				foreach( var g in Order2 ) {
					g.Item2.FirstIndex = (uint)Idx.Count;
					Idx.AddRange( g.Item3 );
					Ms.Add( g.Item2 );
				}
				sg.Indices = Idx; sg.Materials = Ms;
			}
			return string.Format( "triangles in the stored source order: {0} placed, {1} not found in it{2}", nFound, nNot,
				(nStepTris > 0 ? string.Format( " ({0} of the {1} whose key -step changed by their corners before it)", nStepKeys, nStepTris ) : "") + (Pieces.Count > 0 ? string.Format( " ({0} cut pieces at the place of the triangle they were cut from, {1} at their material's first)", nPieces, nPiecesByMtl ) : "") + (!bKinds ? "" : bStored ? string.Format( "; materials by their stored kind places: {0} of {1} have one, {3} more by a material of their kind that has one, {4} last ({5} of those lightmapped); {2} in another place than by their own first",
					StoredAt.Count, Found.Count, nMoved, nByKind, nLast, nLastLit )
				: string.Format( "; materials by kind: {0} kinds in {1} materials, {2} in another place than by their own first", KindAt.Count, KindOf.Count, nMoved )) );
		}

		// A triangle's key as ApplyOrder knows it, and every triangle's of a source (for ApplyOrder's BeforeEdits)...
		public static string TriKey( Vec3 a, Vec3 b, Vec3 c ) { return _TKey( _PKey( a ), _PKey( b ), _PKey( c ) ); }
		public static HashSet<string> TriKeys( ApeFile f ) {
			var Keys = new HashSet<string>();
			foreach( ApeSegment sg in f.Segments ) {
				for( int i = 0; i + 2 < sg.Indices.Count; i += 3 ) Keys.Add( TriKey( sg.Verts[(int)sg.Indices[i]].Pos, sg.Verts[(int)sg.Indices[i + 1]].Pos, sg.Verts[(int)sg.Indices[i + 2]].Pos ) );
			}
			return Keys;
		}

		// Whether a point lies in a triangle (nine numbers), within 0.01 of its plane and of its edges...
		static bool _InTri( double[] T, Vec3 p ) {
			double ax = T[3] - T[0], ay = T[4] - T[1], az = T[5] - T[2], bx = T[6] - T[0], by = T[7] - T[1], bz = T[8] - T[2];
			double nx = ay * bz - az * by, ny = az * bx - ax * bz, nz = ax * by - ay * bx;
			double fLen = Math.Sqrt( nx * nx + ny * ny + nz * nz );
			if( fLen < 1e-9 ) return false;
			double px = p.X - T[0], py = p.Y - T[1], pz = p.Z - T[2];
			if( Math.Abs( px * nx + py * ny + pz * nz ) / fLen > 0.01 ) return false;
			// (barycentric, with a margin of 0.01 units from each edge)
			double faa = ax * ax + ay * ay + az * az, fab = ax * bx + ay * by + az * bz, fbb = bx * bx + by * by + bz * bz;
			double fpa = px * ax + py * ay + pz * az, fpb = px * bx + py * by + pz * bz;
			double fDet = faa * fbb - fab * fab;
			double u = (fbb * fpa - fab * fpb) / fDet, v = (faa * fpb - fab * fpa) / fDet;
			double fMu = 0.01 / Math.Sqrt( faa ), fMv = 0.01 / Math.Sqrt( fbb ), fMw = 0.01 * Math.Sqrt( faa + fbb - 2 * fab ) / fLen;
			return u >= -fMu - 1e-6 && v >= -fMv - 1e-6 && u + v <= 1 + fMw + 1e-6;
		}

		// "#! snapcells [<in> <out> <limit>]" (worker 2's snap2.py, 11/28): no vertex of a segment may lie inside ANOTHER vis cell by
		// more than <in> (0.0004), nor outside its OWN cell (segment volNN = the cells named volNN_...; a segment with no cell
		// of its name has none) by more than <out> (0.0007): such vertices, when off by less than <limit> (0.02), are stepped
		// one float at a time along the main axis of the nearest plane, other cells first.  pasm cuts a triangle at a cell plane
		// when a vertex is more than 0.001 across it (KongTriClipper.cpp ClipToPlane), and at Trace's coordinates (to 14,684) one
		// float is 0.00098, so retail's already clipped pieces were cut again into slivers that bake dark (Trace: 883 vertices,
		// by triangle 4.97 -> 4.70, its 273 lit materials all at retail's place).  The last step of worlds --recover...
		public static string SnapCells( ApeFile f, string sArgs ) {
			double[] afArg = (sArgs ?? "").Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries ).Select( s => double.Parse( s, CultureInfo.InvariantCulture ) ).ToArray();
			double fIn = afArg.Length > 0 ? afArg[0] : 0.0004, fOut = afArg.Length > 1 ? afArg[1] : 0.0007, fLim = afArg.Length > 2 ? afArg[2] : 0.02;
			List<ApeVis.Cell> Cells = ApeVis.Volumes( f ).SelectMany( v => v.Cells ).ToList();
			double[][] Lo = new double[Cells.Count][], Hi = new double[Cells.Count][];
			for( int i = 0; i < Cells.Count; i++ ) {
				List<Vec3> P = Cells[i].Points;
				Lo[i] = new[] { P.Min( p => (double)p.X ) - 1, P.Min( p => (double)p.Y ) - 1, P.Min( p => (double)p.Z ) - 1 };
				Hi[i] = new[] { P.Max( p => (double)p.X ) + 1, P.Max( p => (double)p.Y ) + 1, P.Max( p => (double)p.Z ) + 1 };
			}
			// (how far outside each face's plane; the largest, and its first face)
			Func<float[], ApeVis.Cell, int[], double> Out = ( p, c, anFace ) => {
				double fMax = double.NegativeInfinity;
				for( int j = 0; j < c.Faces.Count; j++ ) {
					Vec3 n = c.Faces[j].Normal, o = c.Faces[j].Centroid;
					double d = 0.0 + (double)n.X * ((double)p[0] - (double)o.X);
					d += (double)n.Y * ((double)p[1] - (double)o.Y);
					d += (double)n.Z * ((double)p[2] - (double)o.Z);
					if( d > fMax ) { fMax = d; anFace[0] = j; }
				}
				return fMax;
			};
			// (one float on, away from zero when the value and the direction have one sign)
			Func<float, int, float> Step = ( x, nSign ) => {
				int i = BitConverter.ToInt32( BitConverter.GetBytes( x ), 0 );
				i += (x > 0) == (nSign > 0) ? 1 : -1;
				return BitConverter.ToSingle( BitConverter.GetBytes( i ), 0 );
			};
			Func<Vec3, int> Axis = n => { int a = 0; float[] af = { Math.Abs( n.X ), Math.Abs( n.Y ), Math.Abs( n.Z ) }; for( int q = 1; q < 3; q++ ) if( af[q] > af[a] ) a = q; return a; };
			Func<Vec3, int, float> At = ( n, a ) => a == 0 ? n.X : a == 1 ? n.Y : n.Z;
			int nTotal = 0, nBad = 0, nSegs = 0;
			int[] anJ = new int[1];
			foreach( ApeSegment sg in f.Segments ) {
				List<int> Own = Enumerable.Range( 0, Cells.Count ).Where( i => Cells[i].Name.Split( '_' )[0] == sg.Name ).ToList();
				var IsOwn = new HashSet<int>( Own );
				int nHere = 0;
				foreach( ApeVert v in sg.Verts ) {
					float[] p = { v.Pos.X, v.Pos.Y, v.Pos.Z };
					List<int> Near = Enumerable.Range( 0, Cells.Count ).Where( i => Lo[i][0] <= p[0] && p[0] <= Hi[i][0] && Lo[i][1] <= p[1] && p[1] <= Hi[i][1] && Lo[i][2] <= p[2] && p[2] <= Hi[i][2] ).ToList();
					bool bMoved = false, bSettled = false;
					for( int it = 0; it < 30; it++ ) {
						bool bDid = false;
						foreach( int i in Near ) {
							if( IsOwn.Contains( i ) || Cells[i].Faces.Count == 0 ) continue;
							double m = Out( p, Cells[i], anJ );
							if( -fLim < m && m < -fIn ) {
								Vec3 n = Cells[i].Faces[anJ[0]].Normal; int a = Axis( n );
								p[a] = Step( p[a], At( n, a ) > 0 ? 1 : -1 ); bDid = true; break;
							}
						}
						if( !bDid && Own.Count > 0 ) {
							int nBest = -1; double fBest = double.PositiveInfinity;
							foreach( int i in Own ) { double m = Out( p, Cells[i], anJ ); if( m < fBest ) { fBest = m; nBest = i; } }
							if( nBest >= 0 ) {
								double fm = Out( p, Cells[nBest], anJ );
								if( fOut < fm && fm < fLim ) {
									Vec3 n = Cells[nBest].Faces[anJ[0]].Normal; int a = Axis( n );
									p[a] = Step( p[a], At( n, a ) > 0 ? -1 : 1 ); bDid = true;
								}
							}
						}
						if( !bDid ) { bSettled = true; break; }
						bMoved = true;
					}
					if( !bSettled ) nBad++;
					if( bMoved ) { v.Pos = new Vec3( p[0], p[1], p[2] ); nHere++; }
				}
				nTotal += nHere;
				if( nHere > 0 ) nSegs++;
			}
			return string.Format( CultureInfo.InvariantCulture, "vertices stepped back to their own side of the vis cell planes: {0} in {1} segments, {2} not settled (in {3}, out {4}, limit {5})", nTotal, nSegs, nBad, fIn, fOut, fLim );
		}

		// A material's kind: the fields pasm compares to make one material of two (KongMatProperties_t::Set and Equals,
		// KongDef.cpp 1170-1380): the flags (the material's and its commands' together), layer 0's alpha, wire, two-sided,
		// shininess, z tug, tile factors and the colours it uses, the material's sort, order, shader, collision and tint,
		// and every used layer's tiling, scrolling, frames, rotation, ID (128-254 match each other) and texture names in
		// any case, but not the lightmap name in LIGHTMAP_SLOT, which the designers' source never had and which keeps our
		// lit materials from merging across volumes (a designers' kind in 1-2% fewer kinds than the record's bytes:
		// Reactor 2 83 against 94)...
		internal static string _KindKey( ApeMaterial m ) {
			StringBuilder sb = new StringBuilder();
			Action<object> A = o => sb.Append( o is float ? ((float)o).ToString( "R", CultureInfo.InvariantCulture ) : Convert.ToString( o, CultureInfo.InvariantCulture ) ).Append( '|' );
			Action<Vec3> V = v => { A( v.X ); A( v.Y ); A( v.Z ); };
			ApeLayer L0 = m.Layers.Count > 0 ? m.Layers[0] : new ApeLayer();
			ApeCommands c = m.Commands, c0 = L0.Commands;
			A( c.Flags | m.Flags ); A( L0.UnitAlphaMultiplier ); A( L0.DrawAsWire ); A( L0.TwoSided ); A( c.Sort ); A( c.OrderNum ); A( c.ShaderNum );
			A( L0.Shininess ); A( L0.ShinStr ); A( c0.ZTugValue ); A( c.NoColl ); A( c.CollID ); A( c.CollMask ); A( c.ReactType ); A( c.SurfaceType );
			V( c.Tint ); A( c.LightR ); A( c.LightG ); A( c.LightB ); A( c.LightI );
			A( c0.UseEmissiveColor ); A( c0.UseSpecularColor ); A( c0.UseDiffuseColor ); A( m.LayersUsed );
			A( c0.DetailTile == 0 ? 4f : c0.DetailTile ); A( c0.BumpTile == 0 ? 1f : c0.BumpTile ); A( (byte)m.AffectAngle );
			if( c0.UseEmissiveColor != 0 ) { A( c0.EmissiveMotifID ); V( L0.SelfIllumRGB ); }
			if( c0.UseSpecularColor != 0 ) { A( c0.SpecularMotifID ); V( L0.SpecularRGB ); }
			if( c0.UseDiffuseColor != 0 ) { A( c0.DiffuseMotifID ); V( L0.DiffuseRGB ); }
			for( int i = 0; i < Math.Min( 4, (int)m.LayersUsed ) && i < m.Layers.Count; i++ ) {
				ApeLayer l = m.Layers[i];
				A( '#' ); A( l.TileU ); A( l.TileV ); A( l.Commands.DeltaUPerSec ); A( l.Commands.DeltaVPerSec ); A( l.Commands.FramesPerSec ); A( l.Commands.NumTexFrames );
				A( l.Commands.UVRotationPerSec ); A( l.Commands.RotateU ); A( l.Commands.RotateV );
				A( l.Commands.ID < 128 || l.Commands.ID == 255 ? l.Commands.ID.ToString() : "n" );
				for( int j = 0; j < ApeLayer.TEXTURE_MAX; j++ ) if( j != Decompile.LIGHTMAP_SLOT ) A( (l.Texnames[j] ?? "").ToLowerInvariant() );
			}
			return sb.ToString();
		}

#if LMTOOLS
		// triat <mst> <world> <x> <y> <z> [<source .wld>]: every triangle within 0.05 of the point, in the compiled world (volume,
		// material, texture, lightmapped or not, its face normal from its winding, its corners' normals) and in the source
		// (segment, material, flags, the same)...
		public static int TriAt( string[] asArgs ) {
			Vec3 p = new Vec3( float.Parse( asArgs[3], IC ), float.Parse( asArgs[4], IC ), float.Parse( asArgs[5], IC ) );
			Func<Vec3, Vec3, Vec3, double[]> On = ( a, b, c ) => {
				double e1x = b.X - a.X, e1y = b.Y - a.Y, e1z = b.Z - a.Z, e2x = c.X - a.X, e2y = c.Y - a.Y, e2z = c.Z - a.Z;
				double nx = e1y * e2z - e1z * e2y, ny = e1z * e2x - e1x * e2z, nz = e1x * e2y - e1y * e2x, nn = nx * nx + ny * ny + nz * nz;
				if( nn < 1e-12 ) return null;
				double px = p.X - a.X, py = p.Y - a.Y, pz = p.Z - a.Z;
				double fOff = (px * nx + py * ny + pz * nz) / Math.Sqrt( nn );
				if( Math.Abs( fOff ) > 0.05 ) return null;
				double u = ((py * e2z - pz * e2y) * nx + (pz * e2x - px * e2z) * ny + (px * e2y - py * e2x) * nz) / nn;
				double v = ((e1y * pz - e1z * py) * nx + (e1z * px - e1x * pz) * ny + (e1x * py - e1y * px) * nz) / nn;
				if( u < -0.01 || v < -0.01 || u + v > 1.01 ) return null;
				double f = Math.Sqrt( nn );
				return new[] { nx / f, ny / f, nz / f, fOff };
			};
			Func<Vec3, string> V = v => string.Format( IC, "({0:0.###}, {1:0.###}, {2:0.###})", v.X, v.Y, v.Z );
			using( Mst M = new Mst( asArgs[1] ) ) {
				MstEntry e = M.Entries.First( x => x.Ext == "wld" && string.Equals( x.Base, asArgs[2], StringComparison.OrdinalIgnoreCase ) );
				XbWorld w = XbWorld.Read( M, e );
				for( int nVol = 0; nVol < w.Meshes.Count; nVol++ ) {
					XbMesh Mesh = w.Meshes[nVol];
					for( int nMtl = 0; nMtl < Mesh.Materials.Count; nMtl++ ) {
						XbMaterial x = Mesh.Materials[nMtl];
						foreach( XbCluster c in x.Clusters ) foreach( int[] t in Mesh.Triangles( c ) ) {
							XbMesh.Vertex a = Mesh.GetVertex( c.VB, t[0] ), b = Mesh.GetVertex( c.VB, t[1] ), d = Mesh.GetVertex( c.VB, t[2] );
							double[] n = On( a.Pos, b.Pos, d.Pos );
							if( n == null ) continue;
							Console.WriteLine( string.Format( IC, "compiled vol{0:00}:{1:000} {2} shader {3} {4}: corners {5} {6} {7}; face normal ({8:0.##}, {9:0.##}, {10:0.##}); corner normals {11} {12} {13}",
								nVol, nMtl, x.Layers[0] != null ? x.Layers[0].Name : "-", Shaders.Surface[x.SurfaceShader].Name, x.LightMaps.Count > 0 ? "lightmapped" : "no lightmap",
								V( a.Pos ), V( b.Pos ), V( d.Pos ), n[0], n[1], n[2], V( a.Norm ), V( b.Norm ), V( d.Norm ) ) );
						}
					}
				}
			}
			if( asArgs.Length > 6 ) {
				ApeFile f = ApeFile.Read( File.ReadAllBytes( asArgs[6] ) );
				foreach( ApeSegment sg in f.Segments ) for( int nMtl = 0; nMtl < sg.Materials.Count; nMtl++ ) {
					ApeMaterial m = sg.Materials[nMtl];
					for( uint i = m.FirstIndex; i + 2 < m.FirstIndex + m.NumIndices; i += 3 ) {
						ApeVert a = sg.Verts[(int)sg.Indices[(int)i]], b = sg.Verts[(int)sg.Indices[(int)i + 1]], d = sg.Verts[(int)sg.Indices[(int)i + 2]];
						double[] n = On( a.Pos, b.Pos, d.Pos );
						if( n == null ) continue;
						Console.WriteLine( string.Format( IC, "source {0} mtl {1} {2} shader {3} flags 0x{4:x}/0x{5:x}{6}: corners {7} {8} {9}; face normal ({10:0.##}, {11:0.##}, {12:0.##}); corner normals {13} {14} {15}",
							sg.Name, nMtl, m.Layers.Count > 0 ? m.Layers[0].Texnames[0] : "-", m.Commands.ShaderNum, m.Flags, m.Commands.Flags, m.Layers.Count > 0 && m.Layers[0].TwoSided != 0 ? " 2-sided" : "",
							V( a.Pos ), V( b.Pos ), V( d.Pos ), n[0], n[1], n[2], V( a.Norm ), V( b.Norm ), V( d.Norm ) ) );
					}
				}
			}
			return 0;
		}

		// "#! apetris -turn" lines for a decompile (11/28, worker 4, Night Sneak 2): each triangle of a lightmapped two-sided material
		// that lies in a source triangle of its texture facing the other way is a back face kept for its front (Decompile.TurnFold
		// finds those the compiled order shows; the rest are these).  Triangles are numbered as apetris does, in Have's order, which
		// is the decompile's before any edit ("-turn" moves no triangle, so these lines go before the other "#! apetris" lines)...
		// (bAll: every two-sided material, lightmapped or not, as the python candidate i3u had it)
		public static List<string> TurnLines( ApeFile Have, ApeFile Src, out string sNote, bool bAll = false ) {
			const double CELL = 10;
			Func<Vec3, Vec3, Vec3, double[]> Normal = ( a, b, c ) => {
				double e1x = b.X - a.X, e1y = b.Y - a.Y, e1z = b.Z - a.Z, e2x = c.X - a.X, e2y = c.Y - a.Y, e2z = c.Z - a.Z;
				double nx = e1y * e2z - e1z * e2y, ny = e1z * e2x - e1x * e2z, nz = e1x * e2y - e1y * e2x, f = Math.Sqrt( nx * nx + ny * ny + nz * nz );
				return f < 1e-12 ? null : new[] { nx / f, ny / f, nz / f };
			};
			Func<ApeMaterial, string> Tex = m => m.Layers.Count > 0 && m.Layers[0].Texnames[ApeLayer.TEXTURE_DIFFUSE] != null ? m.Layers[0].Texnames[ApeLayer.TEXTURE_DIFFUSE].ToLowerInvariant() : "";
			// (the source's triangles, by texture and 10-unit cell)
			var SrcTris = new List<Tuple<Vec3[], double[]>>();
			var Grid = new Dictionary<string, List<int>>();
			foreach( ApeSegment sg in Src.Segments ) foreach( ApeMaterial m in sg.Materials ) {
				string sTex = Tex( m );
				for( int i = (int)m.FirstIndex; i + 2 < m.FirstIndex + m.NumIndices; i += 3 ) {
					Vec3[] P = { sg.Verts[(int)sg.Indices[i]].Pos, sg.Verts[(int)sg.Indices[i + 1]].Pos, sg.Verts[(int)sg.Indices[i + 2]].Pos };
					double[] n = Normal( P[0], P[1], P[2] );
					if( n == null ) continue;
					int nTri = SrcTris.Count;
					SrcTris.Add( Tuple.Create( P, n ) );
					int x0 = (int)Math.Floor( P.Min( p => p.X ) / CELL ), x1 = (int)Math.Floor( P.Max( p => p.X ) / CELL );
					int y0 = (int)Math.Floor( P.Min( p => p.Y ) / CELL ), y1 = (int)Math.Floor( P.Max( p => p.Y ) / CELL );
					int z0 = (int)Math.Floor( P.Min( p => p.Z ) / CELL ), z1 = (int)Math.Floor( P.Max( p => p.Z ) / CELL );
					for( int gx = x0; gx <= x1; gx++ ) for( int gy = y0; gy <= y1; gy++ ) for( int gz = z0; gz <= z1; gz++ ) {
						string sKey = sTex + "|" + gx + "," + gy + "," + gz;
						List<int> L;
						if( !Grid.TryGetValue( sKey, out L ) ) Grid[sKey] = L = new List<int>();
						L.Add( nTri );
					}
				}
			}
			// (whether point c is on source triangle T: within 0.02 of its plane and inside its edges, 0.01 of slack)
			Func<Tuple<Vec3[], double[]>, double[], bool> Inside = ( T, c ) => {
				Vec3[] P = T.Item1; double[] n = T.Item2;
				if( Math.Abs( n[0] * (c[0] - P[0].X) + n[1] * (c[1] - P[0].Y) + n[2] * (c[2] - P[0].Z) ) > 0.02 ) return false;
				for( int j = 0; j < 3; j++ ) {
					Vec3 a = P[j], b = P[(j + 1) % 3];
					double ex = b.X - a.X, ey = b.Y - a.Y, ez = b.Z - a.Z, wx = c[0] - a.X, wy = c[1] - a.Y, wz = c[2] - a.Z;
					double fLen = Math.Sqrt( ex * ex + ey * ey + ez * ez ) + 1e-12;
					if( ((ey * wz - ez * wy) * n[0] + (ez * wx - ex * wz) * n[1] + (ex * wy - ey * wx) * n[2]) / fLen < -0.01 ) return false;
				}
				return true;
			};
			List<string> Lines = new List<string>();
			int nTwo = 0, nSame = 0, nTurn = 0, nNone = 0, nOdd = 0;
			foreach( ApeSegment sg in Have.Segments ) for( int nMtl = 0; nMtl < sg.Materials.Count; nMtl++ ) {
				ApeMaterial m = sg.Materials[nMtl];
				if( m.Layers.Count == 0 || m.Layers[0].TwoSided == 0 || (!bAll && ((m.Flags | m.Commands.Flags) & (Decompile.MAT_DO_NOT_LM | Decompile.MAT_VERT_RADIOSITY)) != 0) ) continue;
				string sTex = Tex( m );
				List<int> Turn = new List<int>();
				for( int t = 0; t * 3 + 2 < m.NumIndices; t++ ) {
					int i = (int)m.FirstIndex + t * 3;
					Vec3[] P = { sg.Verts[(int)sg.Indices[i]].Pos, sg.Verts[(int)sg.Indices[i + 1]].Pos, sg.Verts[(int)sg.Indices[i + 2]].Pos };
					double[] n = Normal( P[0], P[1], P[2] );
					if( n == null ) continue;
					nTwo++;
					double[] c = { (P[0].X + P[1].X + P[2].X) / 3.0, (P[0].Y + P[1].Y + P[2].Y) / 3.0, (P[0].Z + P[1].Z + P[2].Z) / 3.0 };
					List<int> Cands;
					string sKey = sTex + "|" + (int)Math.Floor( c[0] / CELL ) + "," + (int)Math.Floor( c[1] / CELL ) + "," + (int)Math.Floor( c[2] / CELL );
					List<double> Dots = (Grid.TryGetValue( sKey, out Cands ) ? Cands : new List<int>()).Where( k => Inside( SrcTris[k], c ) )
						.Select( k => n[0] * SrcTris[k].Item2[0] + n[1] * SrcTris[k].Item2[1] + n[2] * SrcTris[k].Item2[2] ).ToList();
					if( Dots.Count == 0 ) nNone++;
					else if( Dots.All( d => d > 0.5 ) ) nSame++;
					else if( Dots.All( d => d < -0.5 ) ) { nTurn++; Turn.Add( t ); }
					else nOdd++;
				}
				if( Turn.Count > 0 ) Lines.Add( string.Format( "-turn {0} {1} {2}", sg.Name, nMtl, string.Join( ",", Turn ) ) );
			}
			sNote = string.Format( "two-sided lightmapped triangles: {0}; facing as the source's {1}, the other way {2} (\"-turn\" lines: {3}), no source triangle {4}, both ways {5}",
				nTwo, nSame, nTurn, Lines.Count, nNone, nOdd );
			return Lines;
		}

		// turnlines <mst> <world> <source .wld> [<data file>] [-out <file>] [-all]: TurnLines for the world as worlds --recover decompiles it
		// with that data file (its "#! turnfold" too; without one, the master alone), printed or written as "#! apetris" lines (-all: the
		// two-sided materials without a lightmap too)...
		public static int TurnLinesCmd( string[] asArgs ) {
			Func<string, string> Opt = k => { int i = Array.IndexOf( asArgs, k ); return i > 0 && i + 1 < asArgs.Length ? asArgs[i + 1] : null; };
			string sData = asArgs.Length > 4 && !asArgs[4].StartsWith( "-" ) ? asArgs[4] : null;
			using( Mst M = new Mst( asArgs[1] ) ) {
				MstEntry e = M.Entries.First( x => x.Ext == "wld" && string.Equals( x.Base, asArgs[2], StringComparison.OrdinalIgnoreCase ) );
				XbWorld w = XbWorld.Read( M, e );
				string sWorld = e.Base.ToLowerInvariant();
				ApeFile Have = LmRecovery.DecompileWith( w, sWorld, sData != null ? LmRecovery.FromFile( w, sData ) : null ).Ape;
				string sNote;
				List<string> Lines = TurnLines( Have, ApeFile.Read( File.ReadAllBytes( asArgs[3] ) ), out sNote, asArgs.Contains( "-all" ) ).Select( s => "#! apetris " + s ).ToList();
				Console.WriteLine( "{0}: {1}", sWorld, sNote );
				if( Opt( "-out" ) != null ) File.WriteAllLines( Opt( "-out" ), Lines );
				else foreach( string s in Lines ) Console.WriteLine( s );
			}
			return 0;
		}

		public static int Run( string[] asArgs ) {
			Func<string, string> Opt = k => { int i = Array.IndexOf( asArgs, k ); return i > 0 && i + 1 < asArgs.Length ? asArgs[i + 1] : null; };
			string sAgainst = Opt( "-against" );
			string sOut = sAgainst == null ? asArgs[4] : null;
			int nSamples = Opt( "-samples" ) != null ? int.Parse( Opt( "-samples" ) ) : 2000;
			List<string> Tris = new List<string>();
			for( int i = 4; i + 1 < asArgs.Length; i++ ) if( asArgs[i] == "-tris" ) Tris.Add( asArgs[i + 1] );
			string sSource = asArgs[3];
			ApeFile f = ApeFile.Read( File.ReadAllBytes( sSource ) );
			string sSourceAid = Path.ChangeExtension( sSource, ".aid" );
			if( asArgs.Contains( "-artblack" ) ) {
				List<_Art> From = new List<_Art>();
				for( int i = 4; i + 1 < asArgs.Length; i++ ) if( asArgs[i] == "-artfrom" ) From.Add( new _Art( ApeFile.Read( File.ReadAllBytes( asArgs[i + 1] ) ), null ) );
				int nBlack = 0, nFrom = 0, nFromNotBlack = 0;
				foreach( var t in _VertRadVerts( f ) ) {
					ApeVert v = t.Item1.Verts[t.Item2];
					uint c = 0;
					string sTex = t.Item3.Layers.Count > 0 ? t.Item3.Layers[0].Texnames[ApeLayer.TEXTURE_DIFFUSE] : "";
					if( From.Any( a => a.Find( v.Pos, v.Norm, sTex, 0, true, out c ) ) ) { nFrom++; if( c != 0 ) nFromNotBlack++; } else { c = 0; nBlack++; }
					v.R = ((c >> 16) & 255) / 255f; v.G = ((c >> 8) & 255) / 255f; v.B = (c & 255) / 255f;
				}
				Console.WriteLine( "  art colours of the source's {0} vertex radiosity vertices: {1} black, {2} from the other source{3} ({4} of those not black)", nBlack + nFrom, nBlack, nFrom, From.Count > 1 ? "s" : "", nFromNotBlack );
			}

			using( Mst Master = new Mst( asArgs[1] ) ) {
				MstEntry e = Master.Entries.First( x => x.Ext == "wld" && string.Equals( x.Base, asArgs[2], StringComparison.OrdinalIgnoreCase ) );
				byte[] aWorld = Master.Read( e );
				XbWorld w = XbWorld.Read( aWorld, Master.ApeVersion );
				string sWorld = e.Base.ToLowerInvariant();

				// What there is without the source: the master alone decompiled, or the .wld to check...
				ApeFile Have;
				string sHaveAid;
				if( sAgainst != null ) {
					Have = ApeFile.Read( File.ReadAllBytes( sAgainst ) );
					string sAid = Path.ChangeExtension( sAgainst, ".aid" );
					sHaveAid = File.Exists( sAid ) ? File.ReadAllText( sAid ) : "";
				} else {
					// (-turns: with Decompile.TurnFold on, which the answer's "#! turnfold" asks for)
					bool bTurnFold = Decompile.TurnFold;
					Decompile.TurnFold = asArgs.Contains( "-turns" );
					// (-fold volNN:MM,...: those compiled materials folded as two-sided, as "#! fold" lines ask; 12/08 worker 1)...
					int nFoldArg = Array.IndexOf( asArgs, "-fold" );
					if( nFoldArg > 0 && nFoldArg + 1 < asArgs.Length ) {
						Decompile.ForceFold = new HashSet<XbMaterial>();
						foreach( string sF in asArgs[nFoldArg + 1].Split( ',' ) ) {
							var mf = System.Text.RegularExpressions.Regex.Match( sF, @"^vol(\d+):(\d+)$" );
							if( !mf.Success ) continue;
							int nV = int.Parse( mf.Groups[1].Value ), nM = int.Parse( mf.Groups[2].Value );
							if( nV < w.Meshes.Count && nM < w.Meshes[nV].Materials.Count ) Decompile.ForceFold.Add( w.Meshes[nV].Materials[nM] );
						}
					}
					try {
						Have = DecompileWorld.World( w, sWorld ).Ape;
					} finally {
						Decompile.TurnFold = bTurnFold;
						Decompile.ForceFold = null;
					}
					LightMapSettings Lms = LightMapSettings.Measure( w, LightMapSettings.LightMapSizes( Master ) );
					Lms.Detail = LightMapSettings.DetailOf( e );
					sHaveAid = Lms.ToAid();
				}

				List<string> L = new List<string>(), Notes = new List<string>();

				// Lights.  The lightmap-only ones are never in a compiled world; the others it keeps, and each of those the
				// bake reads should be there with the same lightmap flags...
				List<ApeLight> Only = f.Lights.Where( l => (l.Flags & 0x10) != 0 ).ToList();
				List<string> Fixes = new List<string>(), Added = new List<string>();
				bool[] abUsed = new bool[Have.Lights.Count], abOnly = new bool[Have.Lights.Count];
				// (the other's lightmap-only light that l is, values and all, not yet taken; -1 if none)
				Func<ApeLight, uint, int> OnlyIn = ( l, nFlags ) => {
					for( int i = 0; i < Have.Lights.Count; i++ ) {
						ApeLight h = Have.Lights[i];
						if( abOnly[i] || (h.Flags & 0x10) == 0 || h.Type != l.Type || (h.Flags & LM_FLAGS) != (nFlags & LM_FLAGS) || !_SameValues( l, h ) ) continue;
						if( l.Type == 3 ? true : l.Type == 2 ? _Dist( l.Dir, h.Dir ) < 1e-4 : _Dist( l.Sphere.Pos, h.Sphere.Pos ) < 1e-3 ) return i;
					}
					return -1;
				};
				int nKept = 0, nKeptSame = 0, nValuesOff = 0, nDirs = 0;
				foreach( ApeLight l in f.Lights.Where( l => (l.Flags & 0x10) == 0 && (l.Flags & 0x20) != 0 ) ) {
					nKept++;
					int n = _Match( l, Have.Lights, abUsed );
					if( n < 0 && sAgainst != null ) {
						int nAs = OnlyIn( l, l.Flags | 0x10 );
						if( nAs >= 0 ) { abOnly[nAs] = true; nKeptSame++; continue; }
					}
					if( n < 0 ) {
						// (a lightmap light the compiled world doesn't have: back as a lightmap-only one, so the game gains none)
						Added.Add( Line( l, l.Flags | 0x10 ) );
						continue;
					}
					abUsed[n] = true;
					if( !_SameValues( l, Have.Lights[n] ) ) nValuesOff++;
					uint nMissing = (l.Flags & LM_FLAGS) & ~Have.Lights[n].Flags, nExtra = (Have.Lights[n].Flags & LM_FLAGS) & ~l.Flags;
					// (a spot or sun: pasm's bake takes its Dir as the file has it, unit or not, where the compiled world kept a unit
					// orientation: an exporter's Dir of length 2.4 widens a spot's cone that much)
					if( (l.Type == 0 || l.Type == 2) && _Dist( l.Dir, Have.Lights[n].Dir ) > 0.0005 ) {
						Fixes.Add( string.Format( IC, "{0} dir={1},{2},{3}", _FixKey( Have.Lights[n] ), _F( l.Dir.X ), _F( l.Dir.Y ), _F( l.Dir.Z ) ) );
						nDirs++;
					}
					if( nMissing != 0 ) Fixes.Add( string.Format( IC, "{0} or=0x{1:x}", _FixKey( Have.Lights[n] ), nMissing ) );
					if( nExtra != 0 ) Fixes.Add( string.Format( IC, "{0} clear=0x{1:x}", _FixKey( Have.Lights[n] ), nExtra ) );
					if( nMissing == 0 && nExtra == 0 ) nKeptSame++;
				}
				// (and a light it bakes that the source doesn't: the source's own if it is there unbaked, else gone)
				int nUnbake = 0, nRemove = 0;
				for( int i = 0; i < Have.Lights.Count; i++ ) {
					ApeLight h = Have.Lights[i];
					if( abUsed[i] || (h.Flags & 0x10) != 0 || (h.Flags & 0x20) == 0 ) continue;
					bool[] abNone = new bool[f.Lights.Count];
					int n = _Match( h, f.Lights, abNone );
					if( n >= 0 ) { Fixes.Add( string.Format( IC, "{0} clear=0x{1:x}", _FixKey( h ), h.Flags & LM_FLAGS ) ); nUnbake++; }
					else { Fixes.Add( _FixKey( h ) + " remove" ); nRemove++; }
				}
				int nHaveOnly = Have.Lights.Count( l => (l.Flags & 0x10) != 0 ), nOnlyMissing = Only.Count;
				if( sAgainst != null ) {
					// (checking: its lightmap-only lights against the source's, one for one)
					nOnlyMissing = 0;
					foreach( ApeLight l in Only ) {
						int nBest = OnlyIn( l, l.Flags );
						if( nBest >= 0 ) abOnly[nBest] = true; else nOnlyMissing++;
					}
					nHaveOnly = Enumerable.Range( 0, Have.Lights.Count ).Count( i => (Have.Lights[i].Flags & 0x10) != 0 && !abOnly[i] );
				}
				Notes.Add( string.Format( "lights: {0} lightmap-only in the source{1}; {2} baked ones the compiled world keeps: {3} the same, {4} flags to set, {5} values differ, {6} not there; {7} it bakes and the source doesn't ({8} removed)",
					Only.Count, sAgainst != null ? string.Format( " ({0} not in the other, {1} only in the other)", nOnlyMissing, nHaveOnly ) : "", nKept, nKeptSame, Fixes.Count - nUnbake - nRemove - nDirs, nValuesOff, Added.Count, nUnbake + nRemove, nRemove ) + string.Format( "; {0} spot or sun directions as the source writes them", nDirs ) );

				// What doesn't block...
				List<int> ShapeIdx = Enumerable.Range( 0, w.Shapes.Count ).Where( i => w.Shapes[i].Type == XbWorld.SHAPE_MESH && !string.IsNullOrEmpty( w.Shapes[i].MeshName ) && (w.Shapes[i].MeshInstFlags & 0x8) != 0 ).ToList();
				LmScene S = LmScene.Build( Master, w, ShapeIdx.Select( i => Tuple.Create( LmScene.CasterName( w.Shapes[i] ), w.Shapes[i].Mtx ) ), nSamples );
				HashSet<int> Off = LightBlock.SourceOff( S, w, f ), HaveOff = LightBlock.SourceOff( S, w, Have );
				// (SourceOff takes a compiled material by where its triangles lie, so a wall lying exactly under a flagged decal
				// would go with it: only a texture the file itself flags somewhere counts)
				Func<ApeFile, HashSet<int>, int> Refuse = ( g, Set ) => {
					HashSet<string> Flagged = new HashSet<string>( g.Segments.SelectMany( sg => sg.Materials ).Where( m => LightBlock.NoBlockFlags( m.Flags | m.Commands.Flags ) && m.Layers.Count > 0 ).Select( m => m.Layers[0].Texnames[ApeLayer.TEXTURE_DIFFUSE] ?? "" ), StringComparer.OrdinalIgnoreCase );
					return Set.RemoveWhere( k => { var gw = S.GroupWorld[k]; if( gw.Item1 < 0 ) return false; XbTexRef L0 = w.Meshes[gw.Item1].Materials[gw.Item2].Layers[0]; return !Flagged.Contains( L0 != null ? L0.Name : "" ); } );
				};
				// (and by each compiled material's own triangles, found in the file by place and texture: SourceOff wants the
				// file's triangles whole, and a large surface pasm cut at the volumes' edges has none left)
				Func<uint, int> NoBlock = n => (n & 0x01) != 0 ? -1 : LightBlock.NoBlockFlags( n ) ? 2 : 0;
				Dictionary<int, int> NbSrc = _LitKinds( w, f, NoBlock ), NbHave = _LitKinds( w, Have, NoBlock );
				int nOffByPlace = 0;
				for( int g = 0; g < S.GroupWorld.Count; g++ ) {
					var gw = S.GroupWorld[g];
					if( gw.Item1 < 0 ) continue;
					int k;
					if( NbSrc.TryGetValue( gw.Item1 * 100000 + gw.Item2, out k ) && k == 2 && Off.Add( g ) ) nOffByPlace++;
					if( NbHave.TryGetValue( gw.Item1 * 100000 + gw.Item2, out k ) && k == 2 ) HaveOff.Add( g );
				}
				if( nOffByPlace > 0 ) Notes.Add( string.Format( "not blocking: {0} more compiled materials found by where their own triangles lie in the source", nOffByPlace ) );
				int nRefused = Refuse( f, Off ); Refuse( Have, HaveOff );
				if( nRefused > 0 ) Notes.Add( string.Format( "not blocking: {0} compiled materials lying on flagged triangles left blocking (the source never flags their texture)", nRefused ) );
				// (placed objects by their placement, whether or not the scene casts with them: pasm leaves out undrawn ones itself)
				Off.RemoveWhere( g => S.GroupWorld[g].Item1 < 0 ); HaveOff.RemoveWhere( g => S.GroupWorld[g].Item1 < 0 );
				Func<ApeFile, HashSet<int>> ObjOffOf = g => new HashSet<int>( Enumerable.Range( 0, ShapeIdx.Count ).Where( n => {
					XbShapeInit p = w.Shapes[ShapeIdx[n]];
					return g.Objects.Any( o => (o.Flags & 0x8000) != 0 && string.Equals( o.Name, p.MeshName, StringComparison.OrdinalIgnoreCase ) && _Dist( o.Orientation.Pos, p.Mtx.Pos ) < 0.1 );
				} ) );
				HashSet<int> ObjOff = ObjOffOf( f ), HaveObjOff = ObjOffOf( Have );
				// (-clearmesh <mesh>: every placement of that mesh out of the bake too, as retail's lightmaps say it was: City 1 and
				// 2's smoke, whose mask's corner texel in the art, 1/0/1 at alpha 0, blocks all light in pasm)
				var ClearMesh = new HashSet<string>( Enumerable.Range( 4, Math.Max( 0, asArgs.Length - 5 ) ).Where( i => asArgs[i] == "-clearmesh" ).Select( i => asArgs[i + 1] ), StringComparer.OrdinalIgnoreCase );
				int nClearMesh = 0;
				if( sAgainst == null ) for( int n = 0; n < ShapeIdx.Count; n++ ) if( ClearMesh.Contains( w.Shapes[ShapeIdx[n]].MeshName ?? "" ) && ObjOff.Add( n ) ) nClearMesh++;
				if( nClearMesh > 0 ) Notes.Add( string.Format( "not blocking: {0} placements of {1} taken out of the bake by hand (-clearmesh)", nClearMesh, string.Join( ", ", ClearMesh ) ) );
				Notes.Add( string.Format( "not blocking: {0} in the source ({1} world materials, {2} objects); {3} of them not so here, {4} here and not in the source",
					Off.Count + ObjOff.Count, Off.Count, ObjOff.Count, Off.Count( g => !HaveOff.Contains( g ) ) + ObjOff.Count( n => !HaveObjOff.Contains( n ) ), HaveOff.Count( g => !Off.Contains( g ) ) + HaveObjOff.Count( n => !ObjOff.Contains( n ) ) ) );

				if( sAgainst != null ) {
					foreach( int g in Off.Where( g => !HaveOff.Contains( g ) ) ) Notes.Add( "  not blocking in the source only: " + S.GroupNames[g] );
					foreach( int g in HaveOff.Where( g => !Off.Contains( g ) ) ) Notes.Add( "  not blocking here only: " + S.GroupNames[g] );
				}
				// Area lights: a compiled material most of whose triangles lie on a source material that has one...
				var AreaAt = new Dictionary<string, float[]>();
				var AreaOf = new Dictionary<string, string>();	// (centre key -> "segment texture r g b i x y z" of its source material)
				Func<double, double, double, string> Key = ( x, y, z ) => string.Format( IC, "{0:F1},{1:F1},{2:F1}", x, y, z );
				Func<ApeFile, int> AreaCount = g => g.Segments.Sum( sg => sg.Materials.Count( m => m.Commands.LightI != 0 && (m.Commands.LightR + m.Commands.LightG + m.Commands.LightB) != 0 ) );
				// (11/20: not one on a material pasm's lightmapper skips, whose area light no bake ever had: NO_DRAW, or
				// NO_LM_USE without VERT_RADIOSITY, star command or material flags alike (KongDef.cpp 1172 ors them;
				// LightMapGen.cpp LMG_StaticallyLightMaterial). Night Sneak 1's two "yellow" area lamps are such quads...)
				int nAreaSkipped = 0;
				foreach( ApeSegment sg in f.Segments ) foreach( ApeMaterial m in sg.Materials ) {
					if( m.Commands.LightI == 0 || (m.Commands.LightR + m.Commands.LightG + m.Commands.LightB) == 0 ) continue;
					uint nAll = m.Flags | m.Commands.Flags;
					if( (nAll & 0x01) != 0 || ((nAll & 0x20) != 0 && (nAll & 0x80) == 0) ) { nAreaSkipped++; continue; }
					double cx = 0, cy = 0, cz = 0; int nc = 0;
					for( int k = (int)m.FirstIndex; k < m.FirstIndex + m.NumIndices; k++ ) { ApeVert v = sg.Verts[(int)sg.Indices[k]]; cx += v.Pos.X; cy += v.Pos.Y; cz += v.Pos.Z; nc++; }
					string sOf = string.Format( IC, "{0} {1} {2} {3} {4} {5} {6:0.###} {7:0.###} {8:0.###}", sg.Name.Replace( " ", "\\s" ), m.Layers.Count > 0 && m.Layers[0].Texnames[0] != "" ? m.Layers[0].Texnames[0].Replace( " ", "\\s" ) : "-",
						_F( m.Commands.LightR ), _F( m.Commands.LightG ), _F( m.Commands.LightB ), _F( m.Commands.LightI ), cx / Math.Max( 1, nc ), cy / Math.Max( 1, nc ), cz / Math.Max( 1, nc ) );
					for( int k = (int)m.FirstIndex; k + 2 < m.FirstIndex + m.NumIndices; k += 3 ) {
						ApeVert a = sg.Verts[(int)sg.Indices[k]], b = sg.Verts[(int)sg.Indices[k + 1]], c = sg.Verts[(int)sg.Indices[k + 2]];
						string sAt = Key( (a.Pos.X + b.Pos.X + c.Pos.X) / 3, (a.Pos.Y + b.Pos.Y + c.Pos.Y) / 3, (a.Pos.Z + b.Pos.Z + c.Pos.Z) / 3 );
						AreaAt[sAt] = new[] { m.Commands.LightR, m.Commands.LightG, m.Commands.LightB, m.Commands.LightI }; AreaOf[sAt] = sOf;
					}
				}
				List<string> Areas = new List<string>();
				HashSet<string> AreaPlaced = new HashSet<string>(), AreaSeen = new HashSet<string>();
				if( AreaAt.Count > 0 ) {
					var Hits = new Dictionary<int, int[]>();
					var Val = new Dictionary<int, float[]>();
					float[] T = S.Bvh.T;
					for( int t = 0; t < S.Bvh.Count; t++ ) {
						int g = S.Bvh.Grp[t];
						if( S.GroupWorld[g].Item1 < 0 ) continue;
						int[] h; if( !Hits.TryGetValue( g, out h ) ) Hits[g] = h = new int[2];
						h[1]++;
						float[] v;
						if( AreaAt.TryGetValue( Key( (T[t * 9] + T[t * 9 + 3] + T[t * 9 + 6]) / 3.0, (T[t * 9 + 1] + T[t * 9 + 4] + T[t * 9 + 7]) / 3.0, (T[t * 9 + 2] + T[t * 9 + 5] + T[t * 9 + 8]) / 3.0 ), out v ) ) { h[0]++; Val[g] = v; }
					}
					foreach( var kv in Hits.Where( kv => kv.Value[0] * 2 > kv.Value[1] ).OrderBy( kv => kv.Key ) ) {
						float[] v = Val[kv.Key];
						Areas.Add( string.Format( IC, "{0} {1} {2} {3} {4}", S.GroupNames[kv.Key], _F( v[0] ), _F( v[1] ), _F( v[2] ), _F( v[3] ) ) );
						foreach( var at in AreaAt.Where( x => x.Value == v ) ) AreaPlaced.Add( AreaOf[at.Key] );
					}
				}
				// (one that is a few triangles of a larger compiled material has none to carry it: kept as data, not applied)
				List<string> AreasLoose = AreaOf.Values.Distinct().Where( x => !AreaPlaced.Contains( x ) ).OrderBy( x => x, StringComparer.Ordinal ).ToList();
				Notes.Add( string.Format( "area lights: {0} source materials ({4} on materials pasm's lightmapper skips, left out), on {1} compiled materials, {3} with none of their own (kept as data, not applied); {2} here", AreaCount( f ), Areas.Count, AreaCount( Have ), AreasLoose.Count, nAreaSkipped ) );

				// The .aid: every setting of the source's that isn't here as it is there...
				var Want = File.Exists( sSourceAid ) ? _AidKeys( File.ReadAllText( sSourceAid ) ) : new Dictionary<string, string>();
				var Got = _AidKeys( sHaveAid );
				List<string> Aid = new List<string>();
				foreach( var kv in Want ) {
					string sGot;
					// (not the budget: the decompiled world gets the one measured from the compiled world, which gives retail's texel
					// size for its geometry; the source's own was set for the source's geometry: Coliseum 2's 2.54 gave 1.7 units a
					// texel on the decompiled world where retail has 1.8)
					if( kv.Key.Equals( "light_map_mbs", StringComparison.OrdinalIgnoreCase ) ) continue;
					if( !Got.TryGetValue( kv.Key, out sGot ) || sGot != kv.Value ) Aid.Add( kv.Key + "=" + kv.Value );
				}
				int nAidExtra = Got.Keys.Count( k => !Want.ContainsKey( k ) );
				Notes.Add( string.Format( ".aid: {0} settings in the source, {1} not here as there, {2} here and not there", Want.Count, Aid.Count, nAidExtra ) );

				// Objects, for the report: the bake flags of each placement both have...
				int nObjBoth = 0, nNoUseSrc = 0, nNoUseHave = 0, nStaticOff = 0;
				bool[] abObj = new bool[Have.Objects.Count];
				foreach( ApeObject o in f.Objects ) {
					int nBest = -1; double fBest = 0.1;
					for( int i = 0; i < Have.Objects.Count; i++ ) {
						if( abObj[i] || !string.Equals( Have.Objects[i].Name, o.Name, StringComparison.OrdinalIgnoreCase ) ) continue;
						double d = _Dist( Have.Objects[i].Orientation.Pos, o.Orientation.Pos );
						if( d < fBest ) { fBest = d; nBest = i; }
					}
					if( nBest < 0 ) continue;
					abObj[nBest] = true; nObjBoth++;
					uint a = o.Flags, b = Have.Objects[nBest].Flags;
					if( (a & 0x8000) != 0 && (b & 0x8000) == 0 ) nNoUseSrc++;
					if( (a & 0x8000) == 0 && (b & 0x8000) != 0 ) nNoUseHave++;
					if( ((a ^ b) & 0x1) != 0 ) nStaticOff++;
				}
				Notes.Add( string.Format( "objects: {0} in the source, {1} here, {2} in both: *nolmuse only in the source {3}, only here {4}; static differs {5}",
					f.Objects.Count, Have.Objects.Count, nObjBoth, nNoUseSrc, nNoUseHave, nStaticOff ) );

				// Vertex radiosity: each unlit compiled material, in the source and here...
				Dictionary<int, int> KindSrc = _LitKinds( w, f ), KindHave = _LitKinds( w, Have );
				List<string> VertRad = new List<string>();
				int nUnlit = 0, nUnlitKnown = 0, nSrcLit = 0, nVRSame = 0;
				for( int nVol = 0; nVol < w.Meshes.Count; nVol++ ) for( int nMtl = 0; nMtl < w.Meshes[nVol].Materials.Count; nMtl++ ) {
					XbMaterial x = w.Meshes[nVol].Materials[nMtl];
					if( x.LightMaps.Count > 0 || Shaders.Surface[x.SurfaceShader].Name.StartsWith( "ADD_" ) ) continue;
					nUnlit++;
					int nS, nH, g = nVol * 100000 + nMtl;
					if( !KindSrc.TryGetValue( g, out nS ) ) continue;
					nUnlitKnown++;
					// (unflagged in the source and yet without a lightmap in retail: pasm left it unlit itself, or retail's level is a
					// later one; either way the source doesn't light it by its vertices, so its colours are kept as they are)
					if( nS == 0 ) nSrcLit++;
					if( !KindHave.TryGetValue( g, out nH ) ) nH = -1;
					if( (nS == 2) == (nH == 2) ) { nVRSame++; continue; }
					VertRad.Add( string.Format( "{0} vol{1:00}:{2:000} {3}", nS == 2 ? "vertrad" : "novertrad", nVol, nMtl, x.Layers[0] != null ? x.Layers[0].Name : "-" ) );
				}
				Notes.Add( string.Format( "unlit world materials: {0} compiled, {1} found in the source ({2} lightmapped there: not vertex radiosity); vertex radiosity or not: {3} the same here, {4} not",
					nUnlit, nUnlitKnown, nSrcLit, nVRSame, VertRad.Count ) );

				_Art Art = new _Art( f, null );
				int nColorOff = 0;
				if( sAgainst != null ) {
					// (checking: the other's vertex radiosity vertices against the source's colours there)
					int nAll = 0, nFound = 0;
					foreach( var t in _VertRadVerts( Have ) ) {
						nAll++;
						ApeVert v = t.Item1.Verts[t.Item2];
						uint nArt;
						if( !Art.Find( v.Pos, v.Norm, t.Item3.Layers.Count > 0 ? t.Item3.Layers[0].Texnames[ApeLayer.TEXTURE_DIFFUSE] : "", _Rgb( v ), false, out nArt ) ) continue;
						nFound++;
						if( !_RgbNear( nArt, _Rgb( v ), 1 ) ) nColorOff++;
					}
					Notes.Add( string.Format( "vertex radiosity colours: {0} vertices here, {1} found in the source, {2} of them another colour than the source's", nAll, nFound, nColorOff ) );
				}

				foreach( string s in Notes ) Console.WriteLine( "  " + s );
				if( sAgainst != null ) {
					bool bSame = nOnlyMissing == 0 && nHaveOnly == 0 && Fixes.Count == 0 && Added.Count == 0 && Off.SetEquals( HaveOff ) && ObjOff.SetEquals( HaveObjOff ) && Aid.Count == 0 && AreaCount( f ) - AreasLoose.Count == AreaCount( Have ) && VertRad.Count == 0 && nColorOff == 0;
					Console.WriteLine( "{0}: {1}", sWorld, bSame ? "the other holds the source's bake inputs" : "DIFFERENT" );
					return bSame ? 0 : 2;
				}

				L.Add( "# " + sWorld + ": floor 0/0/0; sky h 0/0/0 z 0/0/0" );
				L.Add( "#! sha256 " + LmRecovery.Hash( aWorld ) );
				L.Add( "#! from " + (Opt( "-note" ) ?? Path.GetFileName( sSource )) );
				foreach( string s in Notes ) L.Add( "# " + s );
				foreach( string s in Aid ) L.Add( "#! aid " + s );
				foreach( string s in Fixes ) L.Add( "#! light " + s );
				foreach( int g in Off.OrderBy( g => S.GroupNames[g], StringComparer.Ordinal ) ) L.Add( "#! clear " + S.GroupNames[g] );
				foreach( int n in ObjOff.OrderBy( n => n ) ) L.Add( string.Format( "#! clear obj{0:000} {1}", n, string.IsNullOrEmpty( LmScene.CasterName( w.Shapes[ShapeIdx[n]] ) ) ? w.Shapes[ShapeIdx[n]].MeshName : LmScene.CasterName( w.Shapes[ShapeIdx[n]] ) ) );
				foreach( string s in Areas ) L.Add( "#! area " + s );
				foreach( string s in AreasLoose ) L.Add( "#! arealight " + s );
				foreach( string s in VertRad ) L.Add( "#! " + s );
				// (-turns: "#! turnfold", and "#! apetris -turn" for the two-sided back faces it leaves, before the other edits)
				if( asArgs.Contains( "-turns" ) ) {
					string sTurnNote;
					List<string> Turns = TurnLines( Have, f, out sTurnNote );
					Console.WriteLine( "  " + sTurnNote );
					L.Add( "# " + sTurnNote );
					L.Add( "#! turnfold" );
					foreach( string s in Turns ) L.Add( "#! apetris " + s );
				}
				foreach( string s in Tris ) L.Add( "#! apetris " + s );
				// The source's triangle order, as the compiled world's triangles (pasm seeds its lightmap charts in source order;
				// the compiled world keeps another)...
				string sOrderNote;
				List<string> OrderLines = _OrderLines( w, f, out sOrderNote );
				L.Add( "# " + sOrderNote );
				Console.WriteLine( "  " + sOrderNote );
				L.AddRange( OrderLines );
				foreach( ApeLight l in Only ) L.Add( Line( l, l.Flags ) );
				L.AddRange( Added );
				Directory.CreateDirectory( Path.GetDirectoryName( Path.GetFullPath( sOut ) ) );
				File.WriteAllLines( sOut, L );

				// The art's colours: the world decompiled with this answer, each vertex radiosity vertex looked up in the
				// source; one not found takes a found one's colour across a triangle of its material (pasm's clipping
				// makes vertices where the source has none), then its material's commonest...
				ApeFile Made = LmRecovery.DecompileWith( w, sWorld, LmRecovery.FromFile( w, sOut ) ).Ape;
				var VR = _VertRadVerts( Made );
				var Found = new Dictionary<Tuple<ApeSegment, int>, uint>();
				int nByPlace = 0, nByNeighbour = 0, nByMaterial = 0;
				foreach( var t in VR ) {
					ApeVert v = t.Item1.Verts[t.Item2];
					uint nArt;
					if( Art.Count > 0 && Art.Find( v.Pos, v.Norm, t.Item3.Layers.Count > 0 ? t.Item3.Layers[0].Texnames[ApeLayer.TEXTURE_DIFFUSE] : "", _Rgb( v ), false, out nArt ) ) { Found[Tuple.Create( t.Item1, t.Item2 )] = nArt; nByPlace++; }
				}
				if( Art.Count > 0 ) {
					foreach( ApeSegment sg in Made.Segments ) foreach( ApeMaterial m in sg.Materials.Where( x => ((x.Flags | x.Commands.Flags) & 0x80) != 0 ) ) {
						bool bMore = true;
						while( bMore ) {
							bMore = false;
							for( uint i = m.FirstIndex; i + 2 < m.FirstIndex + m.NumIndices; i += 3 ) {
								var k = Enumerable.Range( 0, 3 ).Select( j => Tuple.Create( sg, (int)sg.Indices[(int)i + j] ) ).ToArray();
								if( !k.Any( x => Found.ContainsKey( x ) ) || k.All( x => Found.ContainsKey( x ) ) ) continue;
								uint c = Found[k.First( x => Found.ContainsKey( x ) )];
								foreach( var x in k.Where( x => !Found.ContainsKey( x ) ) ) { Found[x] = c; nByNeighbour++; bMore = true; }
							}
						}
						var Mine = Enumerable.Range( (int)m.FirstIndex, (int)m.NumIndices ).Select( i => Tuple.Create( sg, (int)sg.Indices[i] ) ).Distinct().ToList();
						if( Mine.Any( x => Found.ContainsKey( x ) ) && Mine.Any( x => !Found.ContainsKey( x ) ) ) {
							uint c = Mine.Where( x => Found.ContainsKey( x ) ).GroupBy( x => Found[x] ).OrderByDescending( gr => gr.Count() ).First().Key;
							foreach( var x in Mine.Where( x => !Found.ContainsKey( x ) ) ) { Found[x] = c; nByMaterial++; }
						}
					}
				}
				List<string> Colors = new List<string>();
				int nChanged = 0;
				foreach( ApeSegment sg in Made.Segments ) {
					List<int> Idx = Found.Keys.Where( k => k.Item1 == sg ).Select( k => k.Item2 ).Where( v => Found[Tuple.Create( sg, v )] != _Rgb( sg.Verts[v] ) ).OrderBy( v => v ).ToList();
					nChanged += Idx.Count;
					for( int i = 0; i < Idx.Count; ) {
						// (a line: a run of vertices one after another, at most 4000 of them)
						int j = i;
						StringBuilder sb = new StringBuilder();
						sb.AppendFormat( "#! colors {0} {1}", sg.Name, Idx[i] );
						while( j < Idx.Count && j - i < 4000 && (j == i || Idx[j] == Idx[j - 1] + 1) ) {
							uint c = Found[Tuple.Create( sg, Idx[j] )];
							int n = 1;
							while( j + n < Idx.Count && j + n - i < 4000 && Idx[j + n] == Idx[j + n - 1] + 1 && Found[Tuple.Create( sg, Idx[j + n] )] == c ) n++;
							sb.AppendFormat( n > 1 ? " {0:x6}*{1}" : " {0:x6}", c, n );
							j += n;
						}
						Colors.Add( sb.ToString() );
						i = j;
					}
				}
				string sColorNote = string.Format( "# vertex radiosity colours: {0} vertices; the art's from the source for {1} by place, {2} across a triangle, {3} by material, {4} not found (the baked colour stays); {5} differ from the baked ones and are below",
					VR.Count, nByPlace, nByNeighbour, nByMaterial, VR.Count - Found.Count, nChanged );
				Console.WriteLine( "  " + sColorNote.Substring( 2 ) );
				File.AppendAllLines( sOut, new[] { sColorNote }.Concat( Colors ) );
				Console.WriteLine( "{0}: {1} lights, {2} light fixes, {3} not blocking, {4} area lights, {5} .aid lines, {6} triangle edits, {7} vertex radiosity flags, {8} colours", sOut, Only.Count + Added.Count, Fixes.Count, Off.Count + ObjOff.Count, Areas.Count, Aid.Count, Tris.Count, VertRad.Count, nChanged );
			}
			return 0;
		}
#endif
	}
}

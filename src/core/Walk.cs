//////////////////////////////////////////////////////////////////////////////////////
// Walk.cs - "#! walk": a world's source triangles as pasm first took them: whole, in one segment, kind after kind
//////////////////////////////////////////////////////////////////////////////////////
// pasm cuts a world's triangles at the vis cells itself (KongTriClipper.cpp) and the compiled world holds the pieces.  Everything pasm
// counts or averages before the cut (basis vectors, edge links, the volumes' keys, the order the pieces come in) needs the triangles whole.
// Lines of a data file say which pieces were one triangle and in which order the triangles stood; every position, normal, texture
// coordinate and colour is still the master's: a triangle's corners are corners of its pieces.
//   #! walk kind <segment>.<material> <flags, hex> <two-sided 0/1> [order] [c<no collision>/<id>/<mask>/<react>/<surface>] [u]   a kind (one material of pasm's kong segment), made like that material
//   #! walk tris <item> ...                                            its triangles in order
// (u: a UV set after the first that the master has as 0, 0 is the first again.)
// An item is <segment>.<material>.<triangle><start>[+n]: a triangle of the decompiled world (n of them one after another), its corners from
// a = 0, b = 1, c = 2, or the back of it, corners turned and normals negated: x = 0 2 1, y = 2 1 0, z = 1 0 2; or P<v>,<v>,<v>: a triangle
// pasm cut, by a vertex of its pieces at each corner, <segment>:<vertex>, - before it where the piece is the back;
// a corner the master lost with a piece too thin for pasm to keep has @x/y/z/nx/ny/nz/u/v... after the vertex it is otherwise like, and #r/g/b/a
// for its colour; so has every corner of an undrawn triangle, of which the decompile knows only the places the collision data has;
// or N<9 coordinates>: an undrawn triangle with no collision, of which the master holds nothing but its count (the volumes' keys).
//   #! walk corners <segment>:<vertex>@x/y/z/nx/ny/nz/u/v...#r/g/b/a ...   corners of that last sort in a table, before the kinds; an item then has =<number>
//   #! walk alpha <255th>=<alpha> ... <segment>:<vertex>=<alpha> ...   the alphas as the art had them: for every vertex of that value, for one
//   #! walk rgb <255th>=<colour> ... <segment>:<vertex>=<red>/<green>/<blue> ...   the same for the colours
//   #! walk order <kind>*<triangles> ...   the order the triangles stood in over the kinds: the artists' file has a material once for every object it is on, so a kind comes in
//   parts with other kinds' between them (pasm makes one kind of the parts again); a kind's triangles come in the order its line has them.  The links between triangles are found in
//   this order (ApeToKongFormat.cpp BuildEdgeDataAcrossEntireKong), and the basis vectors follow the links
// The numbers are the decompiled world's before any "#! apetris" edit, and the edits, "#! order", "#! backs", "#! uncut", "#! kinds" and
// "#! snapcells" are left out: they say the same of the pieces...
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Unpasm {

	static class LmWalk {
		public static readonly int[][] Turns = { new[] { 0, 1, 2 }, new[] { 1, 2, 0 }, new[] { 2, 0, 1 }, new[] { 0, 2, 1 }, new[] { 2, 1, 0 }, new[] { 1, 0, 2 } };
		public const string LETTERS = "abcxyz";

		// (a decompiled value's 255th; the art's own is cut short exactly, on the x87: 0.4 gives 101)
		// (a zero below zero is another float to pasm's vertex merge, and the .NET Framework reads "-0" as 0: Journey 3 volume 30's UVs)
		static float _F( string s ) { return s == "-0" ? -0f : float.Parse( s, CultureInfo.InvariantCulture ); }

		public static int Byte( float f ) { return (int)((double)f * 255.0 + 0.001); }

		public static ApeMaterial Copy( ApeMaterial m ) { BinWriter W = new BinWriter(); m.Write( W ); return ApeMaterial.Read( new ApeReader( W.ToArray() ) ); }

		public static string Apply( ApeFile f, List<string> Lines ) {
			ApeSegment One = new ApeSegment { Name = f.Segments[0].Name, Skinned = f.Segments[0].Skinned, Unused = f.Segments[0].Unused };
			var Off = new List<uint>(); uint nOff = 0;
			foreach( ApeSegment sg in f.Segments ) { Off.Add( nOff ); One.Verts.AddRange( sg.Verts ); nOff += (uint)sg.Verts.Count; }
			var Objs = new Dictionary<ApeMaterial, int[]>();
			var Neg = new Dictionary<uint, uint>();
			Func<uint, bool, uint> Vert = ( v, bBack ) => {
				uint n;
				if( !bBack ) return v;
				if( Neg.TryGetValue( v, out n ) ) return n;
				BinWriter W = new BinWriter(); One.Verts[(int)v].Write( W );
				ApeVert c = ApeVert.Read( new ApeReader( W.ToArray() ) );
				c.Norm = new Vec3( -c.Norm.X, -c.Norm.Y, -c.Norm.Z );
				Neg[v] = n = (uint)One.Verts.Count; One.Verts.Add( c );
				return n;
			};
			// (red, green and blue the same way, one table for the three: a 255th that pasm's cut would else bring down by one, Coliseum 2's 30)
			var Rgb = new Dictionary<int, float>(); Func<float, float> Art = z => { float g; return Rgb.TryGetValue( Byte( z ), out g ) ? g : z; };
			foreach( string s in Lines.Where( x => x.StartsWith( "rgb " ) ) ) foreach( string p in s.Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries ).Skip( 1 ) ) if( p.IndexOf( ':' ) < 0 ) Rgb[int.Parse( p.Substring( 0, p.IndexOf( '=' ) ) )] = float.Parse( p.Substring( p.IndexOf( '=' ) + 1 ), CultureInfo.InvariantCulture );
			if( Rgb.Count > 0 ) foreach( ApeSegment sg in f.Segments ) foreach( ApeVert v in sg.Verts ) { v.R = Art( v.R ); v.G = Art( v.G ); v.B = Art( v.B ); }
			foreach( string s in Lines.Where( x => x.StartsWith( "rgb " ) ) ) foreach( string p in s.Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries ).Skip( 1 ) ) if( p.IndexOf( ':' ) > 0 ) {
				string[] h = p.Split( ':', '=' ); float[] g = h[2].Split( '/' ).Select( _F ).ToArray(); ApeVert v = f.Segments[int.Parse( h[0] )].Verts[int.Parse( h[1] )]; v.R = g[0]; v.G = g[1]; v.B = g[2];
			}
			// (alpha before anything else: pasm's cut lies between the source's floats, and the master holds the corners' whole 255ths, cut short)
			var Alpha = new Dictionary<int, float>(); int nAlpha = 0;
			foreach( string s in Lines.Where( x => x.StartsWith( "alpha " ) ) ) foreach( string p in s.Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries ).Skip( 1 ) ) if( p.IndexOf( ':' ) < 0 ) Alpha[int.Parse( p.Substring( 0, p.IndexOf( '=' ) ) )] = float.Parse( p.Substring( p.IndexOf( '=' ) + 1 ), CultureInfo.InvariantCulture );
			foreach( ApeVert v in One.Verts ) { float a; if( Alpha.TryGetValue( Byte( v.A ), out a ) ) { v.A = a; nAlpha++; } }
			foreach( string s in Lines.Where( x => x.StartsWith( "alpha " ) ) ) foreach( string p in s.Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries ).Skip( 1 ) ) if( p.IndexOf( ':' ) > 0 ) {
				string[] r = p.Split( ':', '=' ); One.Verts[(int)(Off[int.Parse( r[0] )] + uint.Parse( r[1] ))].A = float.Parse( r[2], CultureInfo.InvariantCulture );
			}
			var Fill = new List<ApeMaterial>(); var Table = new List<uint>(); var Keys = new HashSet<string>(); ApeMaterial m = null; int nWhole = 0, nCut = 0, nGiven = 0, nBare = 0, nNamed = 0;
			foreach( string s in Lines ) {
				string[] a = s.Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries );
				if( a[0] == "alpha" || a[0] == "rgb" || a[0] == "order" ) continue;
				if( a[0] == "corners" ) {
					foreach( string z in a.Skip( 1 ) ) {
						string[] h = z.Split( '#' ), r = h[0].Split( ':', '@' ); float[] g = r[2].Split( '/' ).Select( _F ).ToArray(), rgba = h[1].Split( '/' ).Select( _F ).ToArray();
						BinWriter W = new BinWriter(); One.Verts[(int)(Off[int.Parse( r[0] )] + uint.Parse( r[1] ))].Write( W ); ApeVert v = ApeVert.Read( new ApeReader( W.ToArray() ) );
						v.Pos = new Vec3( g[0], g[1], g[2] ); v.Norm = new Vec3( g[3], g[4], g[5] ); for( int k = 6; k + 1 < g.Length; k += 2 ) { v.U[(k - 6) / 2] = g[k]; v.V[(k - 6) / 2] = g[k + 1]; }
						v.R = rgba[0]; v.G = rgba[1]; v.B = rgba[2]; v.A = rgba[3]; Table.Add( (uint)One.Verts.Count ); One.Verts.Add( v ); nGiven++;
					}
					continue;
				}
				if( a[0] == "kind" ) {
					string[] r = a[1].Split( '.' );
					m = Copy( f.Segments[int.Parse( r[0] )].Materials[int.Parse( r[1] )] );
					uint nFlags = uint.Parse( a[2], NumberStyles.HexNumber );
					m.Flags = nFlags; m.Commands.Flags = (byte)nFlags;
					foreach( ApeLayer l in m.Layers.Take( (int)m.LayersUsed ) ) { l.TwoSided = (byte)(a[3] == "1" ? 1 : 0); l.Commands.Flags = (byte)nFlags; l.Texnames[Decompile.LIGHTMAP_SLOT] = ""; }
					if( a.Skip( 4 ).Contains( "u" ) ) Fill.Add( m );
					string sObj = a.Skip( 4 ).FirstOrDefault( x => x[0] == 'o' ); if( sObj != null ) Objs[m] = sObj.Substring( 1 ).Split( ',' ).Select( x => x.Split( '*' ) ).SelectMany( x => Enumerable.Repeat( int.Parse( x[0] ), int.Parse( x[1] ) ) ).ToArray();
					foreach( string z in a.Skip( 4 ).Where( x => x[0] == 'c' ) ) {
						string[] h = z.Substring( 1 ).Split( '/' ); m.Commands.NoColl = byte.Parse( h[0] ); m.Commands.CollID = byte.Parse( h[1] ); m.Commands.CollMask = ushort.Parse( h[2] ); m.Commands.ReactType = ushort.Parse( h[3] ); m.Commands.SurfaceType = ushort.Parse( h[4] );
						foreach( ApeLayer l in m.Layers.Take( (int)m.LayersUsed ) ) { l.Commands.NoColl = m.Commands.NoColl; l.Commands.CollID = m.Commands.CollID; l.Commands.CollMask = m.Commands.CollMask; l.Commands.ReactType = m.Commands.ReactType; l.Commands.SurfaceType = m.Commands.SurfaceType; }
					}
					if( a.Length > 4 && a[4][0] != 'c' && a[4][0] != 'o' && a[4] != "u" ) m.Commands.OrderNum = m.Layers[0].Commands.OrderNum = uint.Parse( a[4] );		// (the master keeps the order only as the kinds' places in each volume)
					// (two kinds of the art's that compile alike stay two only by a name of their own in a texture slot nothing reads)
					if( !Keys.Add( KindOrder.FullKey( m ) + "|" + nFlags ) && m.Layers.Count > 0 ) { m.Layers[0].Texnames[ApeLayer.TEXTURE_MAX - 1] = "walk" + One.Materials.Count; nNamed++; }
					m.FirstIndex = (uint)One.Indices.Count; m.NumIndices = 0;
					One.Materials.Add( m );
					continue;
				}
				for( int i = 1; i < a.Length; i++ ) {
					if( a[i][0] == 'P' ) {
						foreach( string c in a[i].Substring( 1 ).Split( ',' ) ) {
							if( c[0] == '=' ) { One.Indices.Add( Table[int.Parse( c.Substring( 1 ) )] ); continue; }
							bool bBack = c[0] == '-'; string[] h = c.TrimStart( '-' ).Split( '#' ), r = h[0].Split( ':', '@' );
							uint n = Vert( Off[int.Parse( r[0] )] + uint.Parse( r[1] ), bBack );
							if( r.Length > 2 ) {
								float[] g = r[2].Split( '/' ).Select( _F ).ToArray();
								BinWriter W = new BinWriter(); One.Verts[(int)n].Write( W );
								ApeVert v = ApeVert.Read( new ApeReader( W.ToArray() ) );
								v.Pos = new Vec3( g[0], g[1], g[2] ); v.Norm = new Vec3( g[3], g[4], g[5] ); for( int k = 6; k + 1 < g.Length; k += 2 ) { v.U[(k - 6) / 2] = g[k]; v.V[(k - 6) / 2] = g[k + 1]; }
								if( h.Length > 1 ) { float[] rgba = h[1].Split( '/' ).Select( _F ).ToArray(); v.R = rgba[0]; v.G = rgba[1]; v.B = rgba[2]; v.A = rgba[3]; }
								n = (uint)One.Verts.Count; One.Verts.Add( v ); nGiven++;
							}
							One.Indices.Add( n );
						}
						m.NumIndices += 3; nCut++;
						continue;
					}
					if( a[i][0] == 'N' ) {
						float[] c = a[i].Substring( 1 ).Split( ',' ).Select( _F ).ToArray();
						for( int k = 0; k < 3; k++ ) { One.Indices.Add( (uint)One.Verts.Count ); One.Verts.Add( new ApeVert { Pos = new Vec3( c[k * 3], c[k * 3 + 1], c[k * 3 + 2] ), Norm = new Vec3( 0, 1, 0 ), R = 0, G = 0, B = 0 } ); }
						m.NumIndices += 3; nBare++;
						continue;
					}
					int nPlus = a[i].IndexOf( '+' ), nRun = nPlus < 0 ? 1 : int.Parse( a[i].Substring( nPlus + 1 ) ); string b = nPlus < 0 ? a[i] : a[i].Substring( 0, nPlus );
					int nTurn = LETTERS.IndexOf( b[b.Length - 1] ); string[] q = b.Substring( 0, b.Length - 1 ).Split( '.' );
					int nSeg = int.Parse( q[0] ); ApeSegment sg = f.Segments[nSeg]; ApeMaterial From = sg.Materials[int.Parse( q[1] )]; int nTri = int.Parse( q[2] );
					if( (nTri + nRun) * 3 > From.NumIndices ) throw new Exception( "walk: no triangle " + a[i] );
					for( int t = nTri; t < nTri + nRun; t++ ) for( int k = 0; k < 3; k++ ) One.Indices.Add( Vert( Off[nSeg] + sg.Indices[(int)From.FirstIndex + t * 3 + Turns[nTurn][k]], nTurn > 2 ) );
					m.NumIndices += (uint)nRun * 3; nWhole += nRun;
				}
			}
			foreach( ApeMaterial k in Fill ) for( uint i = k.FirstIndex; i < k.FirstIndex + k.NumIndices; i++ ) { ApeVert v = One.Verts[(int)One.Indices[(int)i]]; for( int z = 1; z < Math.Min( 4, (int)k.LayersUsed ); z++ ) if( v.U[z] == 0 && v.V[z] == 0 ) { v.U[z] = v.U[0]; v.V[z] = v.V[0]; } }
			// (the vertices shared as in the artists' file: within an object every corner of one place, normal, colour and UVs is one vertex, and no two objects share any.
			// pasm goes from triangle to triangle over DIFFERENT vertices at one place to work out the basis vectors (KongToVisFile.cpp BuildNBTs), so what is shared shows there:
			// Research 2, City 1, Sneak 2, Station 2)
			if( Objs.Count > 0 && Objs.All( o => o.Value.Length * 3 == o.Key.NumIndices ) ) {
				var Weld = new Dictionary<string, uint>(); int nAlone = -1;
				foreach( ApeMaterial k in One.Materials ) {
					int[] anObj; Objs.TryGetValue( k, out anObj ); if( anObj == null ) nAlone--;
					for( uint i = 0; i < k.NumIndices; i++ ) {
						uint n = One.Indices[(int)(k.FirstIndex + i)], w; ApeVert v = One.Verts[(int)n]; var b = new System.Text.StringBuilder(); b.Append( anObj == null ? nAlone : anObj[i / 3] );
						foreach( float g in new[] { v.Pos.X, v.Pos.Y, v.Pos.Z, v.Norm.X, v.Norm.Y, v.Norm.Z, v.R, v.G, v.B, v.A }.Concat( Enumerable.Range( 0, Math.Max( 1, Math.Min( 4, (int)k.LayersUsed ) ) ).SelectMany( z => new[] { v.U[z], v.V[z] } ) ) ) b.Append( '|' ).Append( FBits.Of( g ) );
						if( !Weld.TryGetValue( b.ToString(), out w ) ) { Weld[b.ToString()] = w = (uint)One.Verts.Count; One.Verts.Add( v ); }
						One.Indices[(int)(k.FirstIndex + i)] = w;
					}
				}
			}
			// (a vertex no triangle uses is left out)
			var New = new Dictionary<uint, uint>(); var V = new List<ApeVert>();
			for( int i = 0; i < One.Indices.Count; i++ ) {
				uint n;
				if( !New.TryGetValue( One.Indices[i], out n ) ) { New[One.Indices[i]] = n = (uint)V.Count; V.Add( One.Verts[(int)One.Indices[i]] ); }
				One.Indices[i] = n;
			}
			One.Verts = V;
			foreach( string s in Lines.Where( x => x.StartsWith( "order " ) ) ) {
				var Mats = new List<ApeMaterial>(); var Ind = new List<uint>(); var At = new uint[One.Materials.Count];
				foreach( string z in s.Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries ).Skip( 1 ) ) {
					string[] h = z.Split( '*' ); int k = int.Parse( h[0] ); uint nT = uint.Parse( h[1] ) * 3; ApeMaterial From = One.Materials[k], To = Copy( From );
					if( At[k] + nT > From.NumIndices ) throw new Exception( "walk order: more triangles than kind " + k + " has" );
					To.FirstIndex = (uint)Ind.Count; To.NumIndices = nT; for( uint i = 0; i < nT; i++ ) Ind.Add( One.Indices[(int)(From.FirstIndex + At[k] + i)] ); At[k] += nT; Mats.Add( To );
				}
				for( int k = 0; k < At.Length; k++ ) if( At[k] != One.Materials[k].NumIndices ) throw new Exception( "walk order: triangles of kind " + k + " left out" );
				One.Materials = Mats; One.Indices = Ind;
			}
			f.Segments.Clear(); f.Segments.Add( One );
			return string.Format( "walk: {0} kinds ({1} kept apart by name), {2} triangles, {3} of them whole again from pasm's pieces ({4} corners not in the master)", One.Materials.Count, nNamed, nWhole + nCut + nBare, nCut, nGiven );
		}
	}
}

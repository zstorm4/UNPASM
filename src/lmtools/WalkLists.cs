//////////////////////////////////////////////////////////////////////////////////////
// WalkLists.cs - lmtools walklists: what a source of whole triangles ("#! walk") will give every compiled list, before pasm: its triangles cut
//   by the clipper's port (core\PasmClip.cs) and filed by volume, then each list checked as KindOrder.Right does a source of pieces.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// walklists <mst> <folder of .wld> <out folder> [<world>...] [-v] [-solve] [-wld]: <out>\<world>.tsv as "wldkinds -strips", a line a world printed; -solve: each list drawn
//   otherwise with all its triangles there searched (KindOrder.Search), its order now and the one found into <out>\<world>.lines;
//   -wld: the pieces written as <out>\<world>.wld with the source's .aid beside it, for "lmpack ... -check" (not for pasm)
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/24/26 3DS port    Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Unpasm {
	static class WalkLists {
		// The pieces, one segment a volume, each source material's in the order pasm files them; a two-sided one's backs, cut for themselves,
		// after its fronts (Both: the materials that hold them already)...
		public static ApeFile Cut( ApeFile f, byte[] aWorld, HashSet<ApeMaterial> Both, Dictionary<ApeMaterial, List<int[]>> Whence = null ) {
			var C = new PasmClip( aWorld ); var Out = new ApeFile(); var Segs = new SortedDictionary<int, ApeSegment>();
			int nMat = -1;		// (Whence: each piece's source material, triangle, side, and how many pieces that side came to)
			foreach( ApeSegment sg in f.Segments ) foreach( ApeMaterial m in sg.Materials ) {
				nMat++;
				bool bTwo = m.Layers.Count > 0 && m.Layers[0].TwoSided != 0;
				var Mine = new Dictionary<int, ApeMaterial>(); var Idx = new Dictionary<int, List<uint>>();
				for( int nPass = 0; nPass < (bTwo ? 2 : 1); nPass++ ) for( int i = 0; i + 2 < m.NumIndices; i += 3 ) {
					ApeVert[] x = Enumerable.Range( 0, 3 ).Select( k => sg.Verts[(int)sg.Indices[(int)m.FirstIndex + i + k]] ).ToArray();
					PasmClip.Vert[] t = x.Select( v => new PasmClip.Vert { P = v.Pos, A = new[] { v.Norm.X, v.Norm.Y, v.Norm.Z, v.U[0], v.V[0], v.A } } ).ToArray();
					Vec3 fn = PasmClip.FaceNormal( t );
					if( nPass == 1 ) {
						t = new[] { t[1], t[0], t[2] }.Select( v => new PasmClip.Vert { P = v.P, A = v.A.Select( ( a, k ) => k < 3 ? -a : a ).ToArray() } ).ToArray(); fn = new Vec3( -fn.X, -fn.Y, -fn.Z );
					}
					List<PasmClip.Piece> Pieces = C.Clip( t, fn );
					foreach( PasmClip.Piece p in Pieces ) {
						ApeSegment s; ApeMaterial q;
						if( !Segs.TryGetValue( p.Vol, out s ) ) Segs[p.Vol] = s = new ApeSegment { Name = string.Format( "vol{0:D2}", p.Vol ), Unused = sg.Unused };
						if( !Mine.TryGetValue( p.Vol, out q ) ) { Mine[p.Vol] = q = LmWalk.Copy( m ); Idx[p.Vol] = new List<uint>(); s.Materials.Add( q ); if( bTwo ) Both.Add( q ); if( Whence != null ) Whence[q] = new List<int[]>(); }
						if( Whence != null ) Whence[q].Add( new[] { nMat, i / 3, nPass, Pieces.Count } );
						foreach( PasmClip.Vert v in p.V ) {
							BinWriter W = new BinWriter(); x[0].Write( W ); ApeVert a = ApeVert.Read( new ApeReader( W.ToArray() ) );
							a.Pos = v.P; a.Norm = new Vec3( v.A[0], v.A[1], v.A[2] ); a.U[0] = v.A[3]; a.V[0] = v.A[4]; a.A = v.A[5];
							Idx[p.Vol].Add( (uint)s.Verts.Count ); s.Verts.Add( a );
						}
					}
				}
				foreach( var kv in Mine ) { ApeSegment s = Segs[kv.Key]; kv.Value.FirstIndex = (uint)s.Indices.Count; kv.Value.NumIndices = (uint)Idx[kv.Key].Count; s.Indices.AddRange( Idx[kv.Key] ); }
			}
			Out.Name = f.Name; Out.Segments.AddRange( Segs.Values );
			return Out;
		}

		// The pieces as lmpack takes a world: the backs are there already, no material is two-sided; a first segment holds the kinds in the
		// source's order, as KindOrder.Apply's.  (a: the source, each of its materials tagged a kind of its own before the cut: Tag)...
		public static void Tag( ApeFile a ) { int k = 0; foreach( ApeMaterial m in a.Segments.SelectMany( s => s.Materials ) ) m.Layers[0].Texnames[Decompile.LIGHTMAP_SLOT] = "k" + k++; }
		public static ApeFile ForPack( ApeFile a, ApeFile f, string sFile ) {
			var Seeds = new ApeSegment { Name = "kinds", Unused = f.Segments[0].Unused }; Seeds.Verts.Add( f.Segments[0].Verts[0] );
			foreach( ApeMaterial m in a.Segments.SelectMany( s => s.Materials ) ) { ApeMaterial q = LmWalk.Copy( m ); q.FirstIndex = (uint)Seeds.Indices.Count; q.NumIndices = 3; Seeds.Indices.AddRange( new uint[3] ); Seeds.Materials.Add( q ); }
			ApeFile o = ApeFile.Read( File.ReadAllBytes( sFile ) ); o.Segments.Clear(); o.Segments.Add( Seeds ); o.Segments.AddRange( f.Segments );
			foreach( ApeMaterial m in o.Segments.SelectMany( s => s.Materials ) ) {
				foreach( ApeLayer l in m.Layers ) l.TwoSided = 0;
				// (KongDef.cpp 1842: a surface that glows evenly, over 0.9 in each colour with no mask, takes no lightmap)
				ApeLayer b = m.Layers[0]; if( b.Commands.UseEmissiveColor != 0 && b.SelfIllumRGB.X > 0.9f && b.SelfIllumRGB.Y > 0.9f && b.SelfIllumRGB.Z > 0.9f && string.IsNullOrEmpty( b.Texnames[2] ) && m.Commands.ShaderNum != 4 ) { m.Flags |= 4; m.Commands.Flags |= 4; }
			}
			return o;
		}

		// Every item of a data file's "#! walk tris" lines on its own: a run opened, a triangle or a P item from corner r...
		static List<string> _Items( string sLine ) {
			var Out = new List<string>();
			foreach( string x in sLine.Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries ).Skip( 3 ) ) {
				int nPlus = x[0] == 'P' || x[0] == 'N' ? -1 : x.IndexOf( '+' );
				if( nPlus < 0 ) { Out.Add( x ); continue; }
				char c = x[nPlus - 1]; string[] q = x.Substring( 0, nPlus - 1 ).Split( '.' ); int n = int.Parse( q[2] );
				for( int i = 0; i < int.Parse( x.Substring( nPlus + 1 ) ); i++ ) Out.Add( q[0] + "." + q[1] + "." + (n + i) + c );
			}
			return Out;
		}
		static string _Turned( string x, int r ) {
			if( r == 0 ) return x;
			if( x[0] == 'P' ) { string[] a = x.Substring( 1 ).Split( ',' ); return "P" + a[r] + "," + a[(r + 1) % 3] + "," + a[(r + 2) % 3]; }
			int[] t = LmWalk.Turns[LmWalk.LETTERS.IndexOf( x[x.Length - 1] )], u = { t[r], t[(r + 1) % 3], t[(r + 2) % 3] };
			return x.Substring( 0, x.Length - 1 ) + LmWalk.LETTERS[Array.FindIndex( LmWalk.Turns, y => y.SequenceEqual( u ) )];
		}

		// walkfix <mst> <folder of .wld> <folder of data files> <out folder> <world> [<volume.material.list>,...] [-max n]: the lists all of whose triangles are
		// there, in an order that does not give the compiled one, searched, and the walk's items put in the order found: in
		// the places those items have among the kind's others; kept where more of the world's lists are right with it...
		public static int Fix( string[] asArgs ) {
			int nX = Array.IndexOf( asArgs, "-max" ), nMax = nX > 0 ? int.Parse( asArgs[nX + 1] ) : 400; if( nX > 0 ) asArgs = asArgs.Where( ( x, i ) => i != nX && i != nX + 1 ).ToArray();
			int nF = Array.IndexOf( asArgs, "-from" ); string sFrom = nF > 0 ? asArgs[nF + 1] : null; if( nF > 0 ) asArgs = asArgs.Where( ( x, i ) => i != nF && i != nF + 1 ).ToArray();
			int nS = Array.IndexOf( asArgs, "-show" ); string sShow = nS > 0 ? asArgs[nS + 1] : null; if( nS > 0 ) asArgs = asArgs.Where( ( x, i ) => i != nS && i != nS + 1 ).ToArray();
			bool bNoCharts = asArgs.Contains( "-nocharts" ); asArgs = asArgs.Where( x => x != "-nocharts" ).ToArray(); int nT = Array.IndexOf( asArgs, "-tries" ), nTries = nT > 0 ? int.Parse( asArgs[nT + 1] ) : 12; if( nT > 0 ) asArgs = asArgs.Where( ( x, i ) => i != nT && i != nT + 1 ).ToArray();
			KindOrder.s_bSay = asArgs.Contains( "-v" ); asArgs = asArgs.Where( x => x != "-v" ).ToArray();
			string sWorld = asArgs[5].ToLowerInvariant(); HashSet<string> Only = asArgs.Length > 6 ? new HashSet<string>( asArgs[6].Split( ',' ) ) : null; Directory.CreateDirectory( asArgs[4] );
			using( Mst M = new Mst( asArgs[1] ) ) {
				MstEntry e = M.Entries.First( x => x.Ext == "wld" && x.Base.ToLowerInvariant() == sWorld ); XbWorld w = XbWorld.Read( M, e );
				ApeFile f = ApeFile.Read( File.ReadAllBytes( Path.Combine( asArgs[2], sWorld + ".wld" ) ) ); var Whence = new Dictionary<ApeMaterial, List<int[]>>(); KindOrder.Both.Clear();
				Tag( f ); ApeFile p = Cut( f, M.Read( e ), KindOrder.Both, Whence );
				// (the kinds' lines, one a material of the source)
				string[] asLines = File.ReadAllLines( Path.Combine( asArgs[3], sWorld + ".txt" ) ); var Kinds = new List<List<string>>(); var At = new List<int>(); int nKind = -1;
				for( int i = 0; i < asLines.Length; i++ ) {
					if( asLines[i].StartsWith( "#! walk kind " ) ) { nKind++; Kinds.Add( new List<string>() ); At.Add( -1 ); }
					else if( asLines[i].StartsWith( "#! walk tris " ) ) { Kinds[nKind].AddRange( _Items( asLines[i] ) ); if( At[nKind] < 0 ) At[nKind] = i; else asLines[i] = null; }
				}
				List<ApeMaterial> Mats = f.Segments.SelectMany( s => s.Materials ).ToList(); int nOff = 0; var KindOf = new List<int>();		// (a kind with no triangle left is no material)
				for( int k = 0; k < Kinds.Count; k++ ) if( Kinds[k].Count > 0 && KindOf.Count < Mats.Count && Kinds[k].Count == Mats[KindOf.Count].NumIndices / 3 ) KindOf.Add( k ); else nOff++;
				if( KindOf.Count != Mats.Count ) throw new Exception( string.Format( "{0}: the data file's kinds are not the world's materials ({1} of {2} found)", sWorld, KindOf.Count, Mats.Count ) );
				// (-show <list>,...: each piece of a list: its number in the compiled list, the walk's item it comes from and how many pieces that has)
				if( sShow != null && sShow.StartsWith( "item" ) ) {
					// (item<kind>.<item>,...: the triangles themselves and what they are cut into)
					var Clip = new PasmClip( M.Read( e ) );
					foreach( string z in sShow.Substring( 4 ).Split( ',' ) ) {
						int[] q = z.Split( '.' ).Select( int.Parse ).ToArray(); ApeMaterial m = Mats[q[0]]; ApeSegment sg = f.Segments.First( y => y.Materials.Contains( m ) );
						ApeVert[] v = Enumerable.Range( 0, 3 ).Select( c => sg.Verts[(int)sg.Indices[(int)m.FirstIndex + q[1] * 3 + c]] ).ToArray(); bool bTwo = KindOrder.Both.Count > 0 && Whence.Any( y => y.Value.Any( n => n[0] == q[0] && n[2] == 1 ) );
						Console.WriteLine( "{0}: {1}: {2}{3}", z, Kinds[KindOf[q[0]]][q[1]], string.Join( " ", v.Select( x => string.Format( CultureInfo.InvariantCulture, "({0:R} {1:R} {2:R})", x.Pos.X, x.Pos.Y, x.Pos.Z ) ) ), bTwo ? " two-sided" : "" );
						for( int b = 0; b < (bTwo ? 2 : 1); b++ ) {
							PasmClip.Vert[] t = v.Select( x => new PasmClip.Vert { P = x.Pos, A = new[] { x.Norm.X, x.Norm.Y, x.Norm.Z, x.U[0], x.V[0], x.A } } ).ToArray(); Vec3 fn = PasmClip.FaceNormal( t );
							if( b == 1 ) { t = new[] { t[1], t[0], t[2] }.Select( x => new PasmClip.Vert { P = x.P, A = x.A.Select( ( a, k ) => k < 3 ? -a : a ).ToArray() } ).ToArray(); fn = new Vec3( -fn.X, -fn.Y, -fn.Z ); }
							foreach( PasmClip.Piece y in Clip.Clip( t, fn ) ) Console.WriteLine( "    {0} vol {1}: {2}", b == 0 ? "front" : "back", y.Vol, string.Join( " ", y.V.Select( x => string.Format( CultureInfo.InvariantCulture, "({0:F3} {1:F3} {2:F3})", x.P.X, x.P.Y, x.P.Z ) ) ) );
						}
					}
					return 0;
				}
				if( sShow != null ) { foreach( KindOrder.ListIn L in KindOrder.Lists( p, w ) ) if( sShow.Split( ',' ).Contains( KindOrder.KeyOf( L ) ) ) { Console.WriteLine( "{0}: {1}", KindOrder.KeyOf( L ), KindOrder.OrderLine( L, L.In )[0] ); var Left = Enumerable.Range( 0, L.Want.Count ).ToList(); for( int k = 0; k < L.In.Count; k++ ) { int n = Left.First( z => Decompile._RotKey( L.Want[z][0], L.Want[z][1], L.Want[z][2] ) == Decompile._RotKey( L.In[k][0], L.In[k][1], L.In[k][2] ) ); Left.Remove( n ); int[] x = Whence[L.FromM[k].M][L.From[k]]; Console.WriteLine( "  {0}: kind {1} item {2}{3}, {4} pieces: {5} piece {6}", n, x[0], x[1], x[2] == 1 ? " back" : "", x[3], Kinds[KindOf[x[0]]][x[1]], L.From[k] ); } } return 0; }
				if( sFrom != null ) {
					_From( File.ReadAllLines( sFrom ), KindOrder.Lists( p, w ), Whence, Kinds, KindOf );
					for( int k = 0; k < Kinds.Count; k++ ) if( At[k] >= 0 ) asLines[At[k]] = "#! walk tris " + string.Join( " ", _Runs( Kinds[k] ) );
					File.WriteAllLines( Path.Combine( asArgs[4], sWorld + ".txt" ), asLines.Where( x => x != null ) );
					return 0;
				}
				var Solved = new Dictionary<string, List<int[]>>(); KindOrder.Found = ( k, P ) => Solved[k] = P;
				var Before = KindOrder.Lists( p, w ).Where( x => x.In.Count == x.Want.Count && (Only == null || Only.Contains( KindOrder.KeyOf( x ) )) && !KindOrder.Right( x, x.In ) && x.M.M.Layers[0].TwoSided == 0 ).ToList(); string sWldFile = Path.Combine( asArgs[2], sWorld + ".wld" );
				p = ForPack( f, p, sWldFile ); Func<int, int> Score = bNoCharts ? null : LightPack.Scorer( p, Path.ChangeExtension( sWldFile, ".aid" ), M, w );		// (the segments themselves: what the search puts in a list the layout sees)
				var InWas = Before.ToDictionary( x => KindOrder.KeyOf( x ), x => x.In.Select( t => (int[])t.Clone() ).ToList() );
				Console.WriteLine( "{0}: {1}", sWorld, KindOrder.Search( p, w, nMax, null, Score, nTries, null, new HashSet<string>( InWas.Keys ) ) ); KindOrder.Found = null;
				int nWas = -1;
				foreach( KindOrder.ListIn L in Before ) {
					string sKey = KindOrder.KeyOf( L ); List<int[]> P; if( !Solved.TryGetValue( sKey, out P ) ) continue;
					List<int[]> In = InWas[sKey]; var Src = Enumerable.Range( 0, In.Count ).Select( k => Whence[L.FromM[k].M][L.From[k]] ).ToList();
					if( Src.Any( s => s[0] != Src[0][0] || s[2] != 0 ) ) { Console.WriteLine( "  {0}: of two kinds: left", sKey ); continue; }
					// (the source triangles as the order found first comes to them, each with the corner it starts at where it is whole; the pieces of a cut one
					// follow on each other as pasm files them, so the order they give is checked once more)
					var Of = Enumerable.Range( 0, In.Count ).GroupBy( k => Src[k][1] ).ToDictionary( g => g.Key, g => g.ToList() ); var Order = new List<int>(); var Turned = new Dictionary<int, int>(); var Used = new HashSet<int>();
					foreach( int[] t in P ) {
						int n = Enumerable.Range( 0, In.Count ).First( k => !Used.Contains( k ) && Decompile._RotKey( In[k][0], In[k][1], In[k][2] ) == Decompile._RotKey( t[0], t[1], t[2] ) ); Used.Add( n );
						if( !Order.Contains( Src[n][1] ) ) Order.Add( Src[n][1] );
						if( Src[n][3] == 1 ) Turned[Src[n][1]] = Array.IndexOf( In[n], t[0] );
					}
					Func<int, List<int[]>> Pieces = x => Of[x].Select( k => { int r; Turned.TryGetValue( x, out r ); return new[] { In[k][r], In[k][(r + 1) % 3], In[k][(r + 2) % 3] }; } ).ToList();
					Func<List<int>, bool> Good = O => KindOrder.Right( L, O.SelectMany( Pieces ).ToList() );
					if( !Good( Order ) ) {
						// (one triangle, then two, put elsewhere)
						List<int> Best = null;
						for( int a = 0; a < Order.Count && Best == null; a++ ) for( int b = 0; b < Order.Count && Best == null; b++ ) { if( a == b ) continue; var O = new List<int>( Order ); O.RemoveAt( a ); O.Insert( b, Order[a] ); if( Good( O ) ) Best = O; }
						if( Best == null ) { Console.WriteLine( "  {0}: the order found parts the pieces of cut triangles ({1} of {2} whole): left", sKey, Src.Count( s => s[3] == 1 ), Src.Count ); continue; }
						Order = Best;
					}
					List<string> K = Kinds[KindOf[Src[0][0]]]; int[] Slots = Order.OrderBy( x => x ).ToArray(); var New = Order.Select( x => { int r; Turned.TryGetValue( x, out r ); return _Turned( K[x], r ); } ).ToList();
					int nMoved = Enumerable.Range( 0, New.Count ).Count( k => K[Slots[k]] != New[k] ), nFirst = (int)Mats[Src[0][0]].FirstIndex; ApeSegment sgF = f.Segments.First( z => z.Materials.Contains( Mats[Src[0][0]] ) );
					var Idx = Order.Select( x => { int r; Turned.TryGetValue( x, out r ); return Enumerable.Range( 0, 3 ).Select( c => sgF.Indices[nFirst + x * 3 + (r + c) % 3] ).ToArray(); } ).ToList();
					// (and all the kind's lists asked again, cut anew: a triangle that lies in two volumes stands in both their lists)
					Func<int> Lists = () => { KindOrder.Both.Clear(); int nRight = 0; foreach( KindOrder.ListIn x in KindOrder.Lists( Cut( f, M.Read( e ), KindOrder.Both ), w ) ) if( x.In.Count == x.Want.Count && KindOrder.Right( x, x.In ) ) nRight++; return nRight; };
					if( nWas < 0 ) nWas = Lists();
					uint[] anWas = sgF.Indices.ToArray(); for( int k = 0; k < Slots.Length; k++ ) for( int c = 0; c < 3; c++ ) sgF.Indices[nFirst + Slots[k] * 3 + c] = Idx[k][c];
					int nNow = Lists();
					if( nNow <= nWas ) { for( int k = 0; k < anWas.Length; k++ ) sgF.Indices[k] = anWas[k]; Console.WriteLine( "  {0}: right here, but with it {1} lists of the world are right, {2} without: left", sKey, nNow, nWas ); continue; }
					for( int k = 0; k < New.Count; k++ ) K[Slots[k]] = New[k];
					Console.WriteLine( "  {0}: {1} of {2} items moved or turned; {3} -> {4} lists of the world right", sKey, nMoved, New.Count, nWas, nNow ); nWas = nNow;
				}
				for( int k = 0; k < Kinds.Count; k++ ) if( At[k] >= 0 ) asLines[At[k]] = "#! walk tris " + string.Join( " ", _Runs( Kinds[k] ) );
				File.WriteAllLines( Path.Combine( asArgs[4], sWorld + ".txt" ), asLines.Where( x => x != null ) );
			}
			return 0;
		}
		// -from <file>: orders found elsewhere (lmjoint): "#! listorder" lines, and "#! listmix <volume>.<material> <list>x<n> ...", how a material's two lists lie among each
		// other; the walk's items put so.  A list without an order keeps its own, a material without a mixture the one its triangles have...
		static void _From( string[] asLines, List<KindOrder.ListIn> Lists, Dictionary<ApeMaterial, List<int[]>> Whence, List<List<string>> Kinds, List<int> KindOf ) {
			var Order = new Dictionary<string, List<int[]>>(); var Mix = new Dictionary<string, List<int>>(); var ByKey = Lists.GroupBy( x => KindOrder.KeyOf( x ) ).ToDictionary( g => g.Key, g => g.First() );
			foreach( string x in asLines ) {
				string[] a = x.Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries ); if( a.Length < 4 || a[0] != "#!" ) continue;
				if( a[1] == "listorder" ) {
					KindOrder.ListIn L = ByKey[a[2]]; List<int[]> P; if( !Order.TryGetValue( a[2], out P ) ) Order[a[2]] = P = new List<int[]>();
					foreach( string y in a.Skip( 3 ) ) {
						int nDash = y.IndexOf( '-' ), nDot = y.IndexOf( '.' ), n0 = int.Parse( nDash > 0 ? y.Substring( 0, nDash ) : nDot > 0 ? y.Substring( 0, nDot ) : y ), n1 = nDash > 0 ? int.Parse( y.Substring( nDash + 1 ) ) : n0, t = nDot > 0 ? int.Parse( y.Substring( nDot + 1 ) ) : 0;
						for( int n = n0; ; n += n0 < n1 ? 1 : -1 ) { int[] q = L.Want[n]; P.Add( new[] { q[t], q[(t + 1) % 3], q[(t + 2) % 3] } ); if( n == n1 ) break; }
					}
				} else if( a[1] == "listmix" ) Mix[a[2]] = a.Skip( 3 ).SelectMany( y => Enumerable.Repeat( int.Parse( y.Split( 'x' )[0] ), int.Parse( y.Split( 'x' )[1] ) ) ).ToList();
			}
			foreach( string sMtl in Order.Keys.Select( k => k.Substring( 0, k.LastIndexOf( '.' ) ) ).Concat( Mix.Keys ).Distinct().ToList() ) {
				var Mine = ByKey.Where( x => x.Key.StartsWith( sMtl + "." ) ).ToDictionary( x => int.Parse( x.Key.Substring( sMtl.Length + 1 ) ), x => x.Value );
				Func<KindOrder.ListIn, int, int[]> Src = ( L, k ) => Whence[L.FromM[k].M][L.From[k]];
				if( Mine.Values.Any( L => L.In.Count != L.Want.Count ) || Mine.Values.SelectMany( L => Enumerable.Range( 0, L.In.Count ).Select( k => Src( L, k ) ) ).Select( x => x[0] * 2 + x[2] ).Distinct().Count() != 1 ) { Console.WriteLine( "  {0}: not whole, two kinds or two-sided: left", sMtl ); continue; }
				// (each list's faces in their order as source triangles with the corner they start at)
				var Q = new Dictionary<int, Queue<int[]>>(); int nKind = -1;
				foreach( var kv in Mine ) {
					KindOrder.ListIn L = kv.Value; List<int[]> P; if( !Order.TryGetValue( KindOrder.KeyOf( L ), out P ) ) P = L.In; var Used = new HashSet<int>(); Q[kv.Key] = new Queue<int[]>();
					foreach( int[] t in P ) { int n = Enumerable.Range( 0, L.In.Count ).First( k => !Used.Contains( k ) && Decompile._RotKey( L.In[k][0], L.In[k][1], L.In[k][2] ) == Decompile._RotKey( t[0], t[1], t[2] ) ); Used.Add( n ); int[] x = Src( L, n ); nKind = x[0]; Q[kv.Key].Enqueue( new[] { x[1], x[3] == 1 ? Array.IndexOf( L.In[n], t[0] ) : 0 } ); }
				}
				List<int> M; if( !Mix.TryGetValue( sMtl, out M ) ) M = Mine.SelectMany( x => Enumerable.Range( 0, x.Value.In.Count ).Select( k => new[] { x.Key, Src( x.Value, k )[1] } ) ).OrderBy( x => x[1] ).Select( x => x[0] ).ToList();
				var All = new List<int[]>(); foreach( int l in M ) { int[] x = Q[l].Dequeue(); if( !All.Any( y => y[0] == x[0] ) ) All.Add( x ); }
				List<string> K = Kinds[KindOf[nKind]]; int[] Slots = All.Select( x => x[0] ).OrderBy( x => x ).ToArray(); var New = All.Select( x => _Turned( K[x[0]], x[1] ) ).ToList();
				Console.WriteLine( "  {0}: {1} of {2} items moved or turned", sMtl, Enumerable.Range( 0, New.Count ).Count( k => K[Slots[k]] != New[k] ), New.Count );
				for( int k = 0; k < New.Count; k++ ) K[Slots[k]] = New[k];
			}
		}

		// A kind's items in another order: those at Slots become Items (each its number before and the corner it starts at)...
		public static void PutItems( string sFrom, string sTo, ApeFile f, int nMtl, int[] Slots, List<int[]> Items ) {
			string[] asLines = File.ReadAllLines( sFrom ); var Kinds = new List<List<string>>(); var At = new List<int>(); int nKind = -1;
			for( int i = 0; i < asLines.Length; i++ ) {
				if( asLines[i].StartsWith( "#! walk kind " ) ) { nKind++; Kinds.Add( new List<string>() ); At.Add( -1 ); }
				else if( asLines[i].StartsWith( "#! walk tris " ) ) { Kinds[nKind].AddRange( _Items( asLines[i] ) ); if( At[nKind] < 0 ) At[nKind] = i; else asLines[i] = null; }
			}
			List<ApeMaterial> Mats = f.Segments.SelectMany( s => s.Materials ).ToList(); var KindOf = new List<int>();
			for( int k = 0; k < Kinds.Count; k++ ) if( Kinds[k].Count > 0 && KindOf.Count < Mats.Count && Kinds[k].Count == Mats[KindOf.Count].NumIndices / 3 ) KindOf.Add( k );
			if( KindOf.Count != Mats.Count ) throw new Exception( "the data file's kinds are not the world's materials" );
			List<string> K = Kinds[KindOf[nMtl]]; List<string> New = Items.Select( x => _Turned( K[x[0]], x[1] ) ).ToList(); int nMoved = 0;
			for( int k = 0; k < Slots.Length; k++ ) { if( K[Slots[k]] != New[k] ) nMoved++; K[Slots[k]] = New[k]; }
			for( int k = 0; k < Kinds.Count; k++ ) if( At[k] >= 0 ) asLines[At[k]] = "#! walk tris " + string.Join( " ", _Runs( Kinds[k] ) );
			File.WriteAllLines( sTo, asLines.Where( x => x != null ) ); Console.WriteLine( "  {0} of {1} items stand elsewhere or are turned", nMoved, Slots.Length );
		}
		static List<string> _Runs( List<string> L ) {
			var Out = new List<string>();
			for( int i = 0; i < L.Count; ) {
				int j = i + 1; string x = L[i];
				if( x[0] != 'P' && x[0] != 'N' ) {
					char c = x[x.Length - 1]; int nDot = x.LastIndexOf( '.' ), n = int.Parse( x.Substring( nDot + 1, x.Length - nDot - 2 ) );
					while( j < L.Count && L[j] == x.Substring( 0, nDot + 1 ) + (n + j - i) + c ) j++;
					if( j - i > 1 ) x += "+" + (j - i);
				}
				Out.Add( x ); i = j;
			}
			return Out;
		}

		public static int Run( string[] asArgs ) {
			bool bWld = asArgs.Contains( "-wld" ); asArgs = asArgs.Where( x => x != "-wld" ).ToArray();
			bool bSolve = asArgs.Contains( "-solve" ); asArgs = asArgs.Where( x => x != "-solve" ).ToArray();
			KindOrder.s_bSay = asArgs.Contains( "-v" ); asArgs = asArgs.Where( x => x != "-v" ).ToArray(); Directory.CreateDirectory( asArgs[3] );
			var Want = new HashSet<string>( asArgs.Skip( 4 ), StringComparer.OrdinalIgnoreCase );
			using( Mst M = new Mst( asArgs[1] ) ) foreach( MstEntry e in M.Entries.Where( x => x.Ext == "wld" && (Want.Count == 0 || Want.Contains( x.Base )) ) ) {
				string sFile = Path.Combine( asArgs[2], e.Base.ToLowerInvariant() + ".wld" ); if( !File.Exists( sFile ) ) continue;
				XbWorld w = XbWorld.Read( M, e ); KindOrder.Both.Clear();
				ApeFile a = ApeFile.Read( File.ReadAllBytes( sFile ) );
				if( bWld ) Tag( a );		// (each a kind of its own, as the walk has them)
				ApeFile f = Cut( a, M.Read( e ), KindOrder.Both );
				using( var Tsv = new StreamWriter( Path.Combine( asArgs[3], e.Base.ToLowerInvariant() + ".tsv" ) ) ) Console.WriteLine( "{0}: {1}", e.Base, KindOrder.Strips( f, w, Tsv, e.Base.ToLowerInvariant() ) );
				if( bWld ) {
					ApeFile o = ForPack( a, f, sFile ); bool bWas = KindOrder.s_bSay; KindOrder.s_bSay = true; Console.WriteLine( "{0}: {1}", e.Base, KindOrder.Forecast( o, w ) ); KindOrder.s_bSay = bWas;
					File.WriteAllBytes( Path.Combine( asArgs[3], e.Base.ToLowerInvariant() + ".wld" ), o.Write() ); File.Copy( Path.ChangeExtension( sFile, ".aid" ), Path.Combine( asArgs[3], e.Base.ToLowerInvariant() + ".aid" ), true );
				}
				// (-v: a list's triangles the source files under another kind, or has not at all)
				if( KindOrder.s_bSay ) foreach( KindOrder.ListIn L in KindOrder.Lists( f, w ) ) if( L.In.Count < L.Want.Count ) {
					var Have = L.In.Select( t => Decompile._RotKey( t[0], t[1], t[2] ) ).ToList(); ApeSegment sg = L.M.Sg;
					foreach( int[] t in L.Want ) {
						if( Have.Remove( Decompile._RotKey( t[0], t[1], t[2] ) ) ) continue;
						Vec3[] q = t.Select( i => L.Mesh.GetVertex( L.C.VB, i ).Pos ).ToArray(); var In = new List<string>();
						for( int m = 0; m < sg.Materials.Count; m++ ) for( int i = (int)sg.Materials[m].FirstIndex; i + 2 < sg.Materials[m].FirstIndex + sg.Materials[m].NumIndices; i += 3 )
							if( q.All( x => Enumerable.Range( 0, 3 ).Any( c => { Vec3 y = sg.Verts[(int)sg.Indices[i + c]].Pos; return Math.Abs( x.X - y.X ) + Math.Abs( x.Y - y.Y ) + Math.Abs( x.Z - y.Z ) < 0.002; } ) ) ) In.Add( m + " (" + sg.Materials[m].Layers[0].Texnames[0] + ")" );
						Console.WriteLine( "  {0}: {1} not under its kind {2}: {3}", KindOrder.KeyOf( L ), string.Join( " ", q.Select( x => x.ToString() ) ), L.M.Idx, In.Count == 0 ? "nowhere" : "in material " + string.Join( ", ", In ) );
					}
				}
				if( bSolve ) {
					string sOut = Path.Combine( asArgs[3], e.Base.ToLowerInvariant() + ".lines" ); File.Delete( sOut );
					foreach( KindOrder.ListIn L in KindOrder.Lists( f, w ) ) if( L.In.Count == L.Want.Count && !KindOrder.Right( L, L.In ) ) File.AppendAllLines( sOut, KindOrder.OrderLine( L, L.In ).Select( x => "now " + x ) );
					Console.WriteLine( "{0}: {1}", e.Base, KindOrder.Search( f, w, 400, null, null, 1, x => File.AppendAllLines( sOut, x ) ) );
				}
				if( !bSolve ) Console.WriteLine( "{0}: {1}", e.Base, KindOrder.Undrawn( f, w ) );
			}
			return 0;
		}
	}
}

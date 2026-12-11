//////////////////////////////////////////////////////////////////////////////////////
// LightData.cs - a world's data file put back into its decompiled source: the parts of
//   Recovered Data\Worlds\<world>.txt that are applied after the decompile.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// Worlds.cs calls these in order: ApplyColors ("#! colors": the art's colours of vertex
// radiosity vertices), ApplyLightFixes ("#! light"), the triangle edits (ApeTris.cs),
// ApplyOrder ("#! order", "#! mtlorder": the source's triangle and material order, which
// pasm's lightmap chart layout follows), SnapCells ("#! snapcells"), SourceAreaMetric
// (the lightmap budget for retail's texel size) and ApplyAid ("#! aid").
// The development unpasm's lmdata command, which made the data files, is not here.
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

		static double _Dist( Vec3 a, Vec3 b ) {
			double dx = a.X - b.X, dy = a.Y - b.Y, dz = a.Z - b.Z;
			return Math.Sqrt( dx * dx + dy * dy + dz * dz );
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

		static HashSet<string> _AnyTex = new HashSet<string>();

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
			int nFound = 0, nNot = 0;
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
						string k = _TKey( _PKey( sg.Verts[(int)t[0]].Pos ), _PKey( sg.Verts[(int)t[1]].Pos ), _PKey( sg.Verts[(int)t[2]].Pos ) );
						Queue<int> q;
						double fAt;
						if( Place.TryGetValue( k, out q ) && q.Count > 0 ) {
							fAt = OrderWind ? _TakeWind( q, PlaceTri, _Cyc( _PKey( sg.Verts[(int)t[0]].Pos ), _PKey( sg.Verts[(int)t[1]].Pos ), _PKey( sg.Verts[(int)t[2]].Pos ) ) ) : q.Dequeue(); nFound++; fFound = Math.Min( fFound, fAt );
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
				(Pieces.Count > 0 ? string.Format( " ({0} cut pieces at the place of the triangle they were cut from, {1} at their material's first)", nPieces, nPiecesByMtl ) : "") + (!bKinds ? "" : bStored ? string.Format( "; materials by their stored kind places: {0} of {1} have one, {3} more by a material of their kind that has one, {4} last ({5} of those lightmapped); {2} in another place than by their own first",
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

	}
}

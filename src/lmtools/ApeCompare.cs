//////////////////////////////////////////////////////////////////////////////////////
// ApeCompare.cs - two APE files compared the way pasm sees them.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// Not byte for byte (vertex order, segment and material grouping differ legitimately):
// triangles are matched in model space by their corners (positions to 1 mm, winding
// kept, any starting corner), bucketed by base texture and LOD; then each matched
// corner's UVs, color and normal are checked.  Bones by name; materials by their shader
// and texture slots.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/04/26 3DS port    Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Linq;

namespace Unpasm {

	static class ApeCompare {
		class Tri {
			public string Bucket;
			public ApeVert[] V = new ApeVert[3];
			public ApeMaterial Mtl;
		}

		static double _Dist2( Vec3 p, Vec3 q ) {
			double x = p.X - q.X, y = p.Y - q.Y, z = p.Z - q.Z;
			return x * x + y * y + z * z;
		}

		// Whether two triangles have every corner within 2 mm, in some rotation the same way round...
		const float _NEAR = 0.002f;
		static bool _Near( Tri a, Tri b ) {
			for( int r = 0; r < 3; r++ ) {
				bool bAll = true;
				for( int c = 0; c < 3 && bAll; c++ ) {
					Vec3 p = a.V[c].Pos, q = b.V[(c + r) % 3].Pos;
					bAll = Math.Abs( p.X - q.X ) <= _NEAR && Math.Abs( p.Y - q.Y ) <= _NEAR && Math.Abs( p.Z - q.Z ) <= _NEAR;
				}
				if( bAll ) {
					return true;
				}
			}
			return false;
		}

		// A triangle's corners for a diagnostic: position and UV0...
		static string _TriText( Tri t ) {
			return string.Join( " ", t.V.Select( v => string.Format( "({0:F3},{1:F3},{2:F3} uv {3:F3},{4:F3})", v.Pos.X, v.Pos.Y, v.Pos.Z, v.U[0], v.V[0] ) ) );
		}

		// What pasm builds collision from: no collision (bNoColl, or a mask of 0), else mask, surface, react...
		static string _Coll( ApeMaterial m ) {
			if( m.Commands.NoColl != 0 || m.Commands.CollMask == 0 ) {
				return "none";
			}
			return string.Format( "mask {0:x4} surf {1} react {2}", m.Commands.CollMask, m.Commands.SurfaceType, m.Commands.ReactType );
		}
		static bool _NoDraw( ApeMaterial m ) { return ((m.Flags | m.Commands.Flags) & 0x01) != 0; }

		// The lightmapper's material flags (material | star command flags, as KongMatProperties_t::Set() ors them)...
		static string _LMFlags( ApeMaterial m ) {
			uint n = (m.Flags | m.Commands.Flags) & 0xe4;
			List<string> s = new List<string>();
			if( (n & 0x04) != 0 ) s.Add( "DO_NOT_LM" );
			if( (n & 0x20) != 0 ) s.Add( "NO_LM_USE" );
			if( (n & 0x40) != 0 ) s.Add( "DO_NOT_BLOCK_LM" );
			if( (n & 0x80) != 0 ) s.Add( "VERT_RADIOSITY" );
			return s.Count > 0 ? string.Join( "|", s ) : "none";
		}

		static long _Q( float f ) { return (long)Math.Round( f * 1000.0 ); }
		static string _PosKey( ApeVert v ) { return _Q( v.Pos.X ) + "," + _Q( v.Pos.Y ) + "," + _Q( v.Pos.Z ); }

		static List<Tri> _Tris( ApeFile f ) {
			List<Tri> Tris = new List<Tri>();
			foreach( ApeSegment s in f.Segments ) {
				foreach( ApeMaterial m in s.Materials ) {
					string sBucket = m.Layers[0].Texnames[0].ToLowerInvariant() + "/LOD" + m.LODIndex;
					for( uint i = m.FirstIndex; i + 2 < m.FirstIndex + m.NumIndices; i += 3 ) {
						Tri t = new Tri();
						t.Bucket = sBucket;
						t.Mtl = m;
						for( int c = 0; c < 3; c++ ) {
							t.V[c] = s.Verts[(int)s.Indices[(int)i + c]];
						}
						Tris.Add( t );
					}
				}
			}
			return Tris;
		}

		// A triangle's key with its corners rotated so the smallest comes first (winding kept)...
		static string _Key( Tri t, bool bFlip, out int nFirst ) {
			string[] a = { _PosKey( t.V[0] ), _PosKey( t.V[1] ), _PosKey( t.V[2] ) };
			if( bFlip ) {
				string s = a[1]; a[1] = a[2]; a[2] = s;
			}
			nFirst = 0;
			for( int i = 1; i < 3; i++ ) {
				if( string.CompareOrdinal( a[i], a[nFirst] ) < 0 ) {
					nFirst = i;
				}
			}
			return t.Bucket + "|" + a[nFirst] + "|" + a[(nFirst + 1) % 3] + "|" + a[(nFirst + 2) % 3];
		}

		// User properties as pasm reads them: "key=field,..." lines, keys and fields trimmed, empty ones dropped...
		static string _Props( byte[] a ) {
			string s = System.Text.Encoding.ASCII.GetString( a ).Replace( "\0", "\n" ).Replace( "\r", "\n" ).Replace( "\x1a", "\n" );
			List<string> Lines = new List<string>();
			foreach( string sLine in s.Split( '\n' ) ) {
				int n = sLine.IndexOf( '=' );
				if( n <= 0 ) {
					continue;
				}
				string sKey = sLine.Substring( 0, n ).Trim();
				List<string> Fields = sLine.Substring( n + 1 ).Split( ',' ).Select( x => x.Trim() ).Where( x => x != "" ).Select( x => {
					float f;
					return float.TryParse( x, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out f ) ? f.ToString( "R", System.Globalization.CultureInfo.InvariantCulture ) : x;
				} ).ToList();
				if( sKey != "" && Fields.Count > 0 ) {
					Lines.Add( sKey.ToLowerInvariant() + "=" + string.Join( ",", Fields ) );
				}
			}
			return string.Join( "; ", Lines );
		}

		static string _PosKey3( Vec3 p ) { return Math.Round( p.X, 1 ) + "," + Math.Round( p.Y, 1 ) + "," + Math.Round( p.Z, 1 ); }

		// Objects, shapes and vis volumes of two worlds...
		static void _CompareWorld( ApeFile Ours, ApeFile Theirs ) {
			// Objects by mesh name and position...
			Func<ApeFile, List<string>> ObjKeys = f => f.Objects.Select( o => o.Name.ToLowerInvariant() + "@" + _PosKey3( o.Orientation.Pos ) ).ToList();
			List<string> OurObjs = ObjKeys( Ours ), TheirObjs = ObjKeys( Theirs );
			int nObjMatched = 0, nPropsSame = 0, nFlagsSame = 0;
			List<string> PropDiffs = new List<string>();
			for( int i = 0; i < Theirs.Objects.Count; i++ ) {
				int j = OurObjs.IndexOf( TheirObjs[i] );
				if( j < 0 ) {
					continue;
				}
				nObjMatched++;
				OurObjs[j] = null;
				string a = _Props( Theirs.Objects[i].UserData ), b = _Props( Ours.Objects[j].UserData );
				if( a == b ) {
					nPropsSame++;
				} else if( PropDiffs.Count < 4 ) {
					PropDiffs.Add( Theirs.Objects[i].Name + ": source '" + a + "' / ours '" + b + "'" );
				}
				if( Theirs.Objects[i].Flags == Ours.Objects[j].Flags ) {
					nFlagsSame++;
				} else if( PropDiffs.Count < 8 ) {
					PropDiffs.Add( string.Format( "{0}: flags source 0x{1:x} / ours 0x{2:x}", Theirs.Objects[i].Name, Theirs.Objects[i].Flags, Ours.Objects[j].Flags ) );
				}
			}
			Console.WriteLine( "objects: source {0}, ours {1}; {2} by mesh and position, of them {3} with the same properties, {4} the same flags",
				Theirs.Objects.Count, Ours.Objects.Count, nObjMatched, nPropsSame, nFlagsSame );
			foreach( string s in PropDiffs ) {
				Console.WriteLine( "  " + s );
			}

			// Shapes by position (and their properties)...
			// (A spline's place is its first point, which leads its user data; its orientation is the exporter's)...
			Func<ApeShape, string> ShapeKey = s => _PosKey3( s.Type == 12 && s.UserData.Length >= 12 ? Vec3.Read( s.UserData, 0 ) : s.Orientation.Pos );
			List<string> OurShapes = Ours.Shapes.Select( ShapeKey ).ToList();
			int nShapeMatched = 0, nShapePropsSame = 0, nShapeTypeSame = 0;
			List<string> ShapeDiffs = new List<string>();
			foreach( ApeShape s in Theirs.Shapes ) {
				int j = OurShapes.IndexOf( ShapeKey( s ) );
				if( j < 0 ) {
					if( ShapeDiffs.Count < 6 ) {
						ShapeDiffs.Add( string.Format( "source shape type {0} at {1} not found", s.Type, s.Orientation.Pos ) );
					}
					continue;
				}
				OurShapes[j] = null;
				nShapeMatched++;
				ApeShape o = Ours.Shapes[j];
				if( s.Type == o.Type ) {
					nShapeTypeSame++;
				}
				// (Spline user data starts with its points)...
				byte[] aTheirs = s.UserData, aOurs = o.UserData;
				if( s.Type == 12 ) {
					int n = (int)BitConverter.ToUInt32( s.TypeData, 0 ) * 12;
					aTheirs = s.UserData.Skip( n ).ToArray();
				}
				if( o.Type == 12 ) {
					int n = (int)BitConverter.ToUInt32( o.TypeData, 0 ) * 12;
					aOurs = o.UserData.Skip( n ).ToArray();
				}
				if( _Props( aTheirs ) == _Props( aOurs ) ) {
					nShapePropsSame++;
				} else if( ShapeDiffs.Count < 10 ) {
					ShapeDiffs.Add( string.Format( "shape type {0}/{1} at {2}: source '{3}' / ours '{4}'", s.Type, o.Type, s.Orientation.Pos, _Props( aTheirs ), _Props( aOurs ) ) );
				}
			}
			Console.WriteLine( "shapes: source {0}, ours {1}; {2} by position, of them {3} the same APE type, {4} the same properties",
				Theirs.Shapes.Count, Ours.Shapes.Count, nShapeMatched, nShapeTypeSame, nShapePropsSame );
			foreach( string s in ShapeDiffs ) {
				Console.WriteLine( "  " + s );
			}

			// Vis volumes: each source cell's points against ours (any volume)...
			Func<ApeFile, List<List<Vec3>>> CellPoints = f => {
				List<List<Vec3>> Cells = new List<List<Vec3>>();
				foreach( ApeRaw v in f.VisVolumes ) {
					int nCells = (int)Bin.U32( v.Bytes, 0 );
					for( int c = 0; c < nCells; c++ ) {
						int nBase = 4 + c * 4672, nPts = (int)Bin.U32( v.Bytes, nBase + 32 );
						List<Vec3> Pts = new List<Vec3>();
						for( int p = 0; p < nPts; p++ ) {
							Pts.Add( Vec3.Read( v.Bytes, nBase + 36 + p * 12 ) );
						}
						Cells.Add( Pts );
					}
				}
				return Cells;
			};
			List<List<Vec3>> OurCells = CellPoints( Ours ), TheirCells = CellPoints( Theirs );
			int nCellsMatched = 0;
			double fWorst = 0;
			foreach( List<Vec3> Cell in TheirCells ) {
				// The closest of our cells by its points' worst distance to ours...
				double fBest = double.MaxValue;
				foreach( List<Vec3> Mine in OurCells ) {
					if( Mine.Count == 0 ) {
						continue;
					}
					double fCellWorst = 0;
					foreach( Vec3 p in Cell ) {
						double fNear = Mine.Min( q => Math.Sqrt( (p.X - q.X) * (p.X - q.X) + (p.Y - q.Y) * (p.Y - q.Y) + (p.Z - q.Z) * (p.Z - q.Z) ) );
						fCellWorst = Math.Max( fCellWorst, fNear );
					}
					fBest = Math.Min( fBest, fCellWorst );
				}
				if( fBest < 0.05 ) {
					nCellsMatched++;
				}
				fWorst = Math.Max( fWorst, fBest );
			}
			Console.WriteLine( "vis cells: source {0} ({1} points), ours {2} ({3} points); {4} source cells have all corners within 5 cm of one of ours (worst {5:G3})",
				TheirCells.Count, TheirCells.Sum( c => c.Count ), OurCells.Count, OurCells.Sum( c => c.Count ), nCellsMatched, fWorst );
		}

		public static void Run( ApeFile Ours, ApeFile Theirs ) {
			Console.WriteLine( "ours: {0} segments, {1} bones, {2} lights; source: {3} segments, {4} bones, {5} lights",
				Ours.Segments.Count, Ours.Bones.Count, Ours.Lights.Count, Theirs.Segments.Count, Theirs.Bones.Count, Theirs.Lights.Count );

			// Triangles...
			List<Tri> OurTris = _Tris( Ours ), TheirTris = _Tris( Theirs );
			Dictionary<string, List<Tri>> OurByKey = new Dictionary<string, List<Tri>>();
			foreach( Tri t in OurTris ) {
				int n;
				string sKey = _Key( t, false, out n );
				List<Tri> List;
				if( !OurByKey.TryGetValue( sKey, out List ) ) {
					OurByKey[sKey] = List = new List<Tri>();
				}
				List.Add( t );
			}
			int nMatched = 0, nFlipped = 0, nMissing = 0, nUVOff = 0, nColorOff = 0, nNormOff = 0, nCollOff = 0, nNoDrawOff = 0, nNear = 0;
			Dictionary<string, int> CollDiffs = new Dictionary<string, int>(), LMDiffs = new Dictionary<string, int>();
			int nLMSame = 0;
			Dictionary<string, int> MissingByBucket = new Dictionary<string, int>();
			HashSet<Tri> Used = new HashSet<Tri>();
			foreach( Tri t in TheirTris ) {
				int nFirst, nOurFirst;
				string sKey = _Key( t, false, out nFirst );
				List<Tri> List;
				Tri Match = null;
				bool bFlip = false;
				if( OurByKey.TryGetValue( sKey, out List ) ) {
					Match = List.FirstOrDefault( x => !Used.Contains( x ) );
				}
				if( Match == null && OurByKey.TryGetValue( _Key( t, true, out nFirst ), out List ) ) {
					Match = List.FirstOrDefault( x => !Used.Contains( x ) );
					bFlip = Match != null;
				}
				if( Match == null ) {
					// Off the 1 mm grid by float noise (bone space and back): an unused triangle of ours in the same
					// bucket with every corner within 2 mm, the same way round...
					Match = OurTris.FirstOrDefault( x => !Used.Contains( x ) && x.Bucket == t.Bucket && _Near( t, x ) );
					if( Match != null ) {
						nNear++;
					}
				}
				if( Match == null ) {
					nMissing++;
					int n;
					MissingByBucket[t.Bucket] = (MissingByBucket.TryGetValue( t.Bucket, out n ) ? n : 0) + 1;
					if( nMissing <= 6 && Environment.GetEnvironmentVariable( "UNPASM_TRIDIAG" ) != null ) {
						Console.WriteLine( "  missing: {0} {1}", t.Bucket, _TriText( t ) );
					}
					continue;
				}
				Used.Add( Match );
				if( bFlip ) {
					nFlipped++;
					continue;
				}
				nMatched++;
				string sTheirColl = _Coll( t.Mtl ), sOurColl = _Coll( Match.Mtl );
				if( sTheirColl != sOurColl ) {
					nCollOff++;
					string sDiff = t.Bucket + ": source " + sTheirColl + " / ours " + sOurColl;
					int n;
					CollDiffs[sDiff] = (CollDiffs.TryGetValue( sDiff, out n ) ? n : 0) + 1;
				}
				if( _NoDraw( t.Mtl ) != _NoDraw( Match.Mtl ) ) {
					nNoDrawOff++;
				}
				string sTheirLM = _LMFlags( t.Mtl ), sOurLM = _LMFlags( Match.Mtl );
				if( sTheirLM != sOurLM ) {
					string sDiff = "lightmap flags source " + sTheirLM + " / ours " + sOurLM;
					int n;
					LMDiffs[sDiff] = (LMDiffs.TryGetValue( sDiff, out n ) ? n : 0) + 1;
				} else {
					nLMSame++;
				}
				// Corners paired by the rotation that puts them nearest (the 1 mm key's first corner can differ for a
				// triangle matched within 2 mm)...
				int nRot = Enumerable.Range( 0, 3 ).OrderBy( r => Enumerable.Range( 0, 3 ).Sum( c => _Dist2( t.V[c].Pos, Match.V[(c + r) % 3].Pos ) ) ).First();
				for( int c = 0; c < 3; c++ ) {
					ApeVert a = t.V[c], b = Match.V[(c + nRot) % 3];
					if( Math.Abs( a.U[0] - b.U[0] ) > 0.002f || Math.Abs( a.V[0] - b.V[0] ) > 0.002f ) {
						nUVOff++;
						if( nUVOff <= 6 && Environment.GetEnvironmentVariable( "UNPASM_TRIDIAG" ) != null ) {
							Console.WriteLine( "  UV0 off in {0} at {1:F3},{2:F3},{3:F3}: source {4:F4},{5:F4} ours {6:F4},{7:F4}", t.Bucket, a.Pos.X, a.Pos.Y, a.Pos.Z, a.U[0], a.V[0], b.U[0], b.V[0] );
						}
					}
					if( Math.Abs( a.R - b.R ) > 0.01f || Math.Abs( a.G - b.G ) > 0.01f || Math.Abs( a.B - b.B ) > 0.01f || Math.Abs( a.A - b.A ) > 0.01f ) nColorOff++;
					if( Math.Abs( a.Norm.X - b.Norm.X ) > 0.02f || Math.Abs( a.Norm.Y - b.Norm.Y ) > 0.02f || Math.Abs( a.Norm.Z - b.Norm.Z ) > 0.02f ) nNormOff++;
				}
			}
			int nExtra = OurTris.Count - Used.Count;
			Console.WriteLine( "triangles: source {0}, ours {1}; matched {2} ({3:F1}%), matched reversed {4}, missing {5}, extra in ours {6}{7}",
				TheirTris.Count, OurTris.Count, nMatched, 100.0 * nMatched / Math.Max( 1, TheirTris.Count ), nFlipped, nMissing, nExtra,
				nNear > 0 ? string.Format( " ({0} of the matched within 2 mm, not 1)", nNear ) : "" );
			Console.WriteLine( "  matched corners off: UV0 {0}, color {1}, normal {2}", nUVOff, nColorOff, nNormOff );
			Console.WriteLine( "  matched triangles with other collision settings: {0}; drawn/not drawn differs: {1}", nCollOff, nNoDrawOff );
			foreach( KeyValuePair<string, int> p in CollDiffs.OrderByDescending( p => p.Value ).Take( 6 ) ) {
				Console.WriteLine( "    {0}: {1}", p.Key, p.Value );
			}
			Console.WriteLine( "  matched triangles with the same lightmap flags (DO_NOT_LM, NO_LM_USE, DO_NOT_BLOCK_LM, VERT_RADIOSITY): {0} of {1}", nLMSame, nMatched );
			foreach( KeyValuePair<string, int> p in LMDiffs.OrderByDescending( p => p.Value ).Take( 6 ) ) {
				Console.WriteLine( "    {0}: {1}", p.Key, p.Value );
			}
			foreach( KeyValuePair<string, int> p in MissingByBucket.OrderByDescending( p => p.Value ).Take( 8 ) ) {
				Console.WriteLine( "  missing in {0}: {1}", p.Key, p.Value );
			}
			if( nExtra > 0 ) {
				// Extras that are the reverse of a triangle we matched: pasm's two-sided copies...
				HashSet<string> MatchedKeys = new HashSet<string>();
				foreach( Tri t in Used ) {
					int n;
					MatchedKeys.Add( _Key( t, false, out n ) );
				}
				int nReverseCopies = 0;
				foreach( Tri t in OurTris.Where( t => !Used.Contains( t ) ) ) {
					int n;
					if( MatchedKeys.Contains( _Key( t, true, out n ) ) ) {
						nReverseCopies++;
					}
				}
				Console.WriteLine( "  extras that reverse a matched triangle (two-sided copies): {0} of {1}", nReverseCopies, nExtra );
				foreach( var g in OurTris.Where( t => !Used.Contains( t ) ).GroupBy( t => t.Bucket ).OrderByDescending( g => g.Count() ).Take( 8 ) ) {
					Console.WriteLine( "  extra in {0}: {1}", g.Key, g.Count() );
				}
				if( Environment.GetEnvironmentVariable( "UNPASM_TRIDIAG" ) != null ) {
					foreach( Tri t in OurTris.Where( t => !Used.Contains( t ) ).Take( 6 ) ) {
						Console.WriteLine( "  extra: {0} {1}", t.Bucket, _TriText( t ) );
					}
				}
			}

			if( Ours.WorldFile != 0 && Theirs.WorldFile != 0 ) {
				_CompareWorld( Ours, Theirs );
			}

			// Bones...
			// (Some meshes have two bones of one name: they're paired in the order they come)
			Dictionary<string, List<ApeBone>> TheirBones = Theirs.Bones.GroupBy( b => b.Name, StringComparer.OrdinalIgnoreCase ).ToDictionary( g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase );
			Dictionary<string, int> NameSeen = new Dictionary<string, int>( StringComparer.OrdinalIgnoreCase );
			int nBoneSame = 0, nBoneMissing = 0, nBoneMtxOff = 0, nParentOff = 0;
			foreach( ApeBone b in Ours.Bones ) {
				List<ApeBone> Named;
				int nSeen;
				NameSeen.TryGetValue( b.Name, out nSeen );
				NameSeen[b.Name] = nSeen + 1;
				if( !TheirBones.TryGetValue( b.Name, out Named ) || nSeen >= Named.Count ) {
					nBoneMissing++;
					continue;
				}
				ApeBone t = Named[nSeen];
				nBoneSame++;
				Vec3 p = b.ModelToBone.Pos, q = t.ModelToBone.Pos;
				bool bDiag = Environment.GetEnvironmentVariable( "UNPASM_TRIDIAG" ) != null;
				if( Math.Abs( p.X - q.X ) > 0.001f || Math.Abs( p.Y - q.Y ) > 0.001f || Math.Abs( p.Z - q.Z ) > 0.001f ) {
					nBoneMtxOff++;
					if( bDiag ) Console.WriteLine( "  bone {0} (x{1} in ours, x{2} in the source): ours {3:F3},{4:F3},{5:F3} source {6:F3},{7:F3},{8:F3}", b.Name,
						Ours.Bones.Count( x => x.Name.Equals( b.Name, StringComparison.OrdinalIgnoreCase ) ), Theirs.Bones.Count( x => x.Name.Equals( b.Name, StringComparison.OrdinalIgnoreCase ) ), p.X, p.Y, p.Z, q.X, q.Y, q.Z );
				}
				string sOurParent = b.Parent >= 0 ? Ours.Bones[b.Parent].Name : "", sTheirParent = t.Parent >= 0 ? Theirs.Bones[t.Parent].Name : "";
				if( !sOurParent.Equals( sTheirParent, StringComparison.OrdinalIgnoreCase ) ) {
					nParentOff++;
					if( bDiag ) Console.WriteLine( "  bone {0}: parent ours '{1}', source '{2}'", b.Name, sOurParent, sTheirParent );
				}
			}
			Console.WriteLine( "bones: {0} by name, {1} of ours not in the source, matrices off {2}, parents off {3}", nBoneSame, nBoneMissing, nBoneMtxOff, nParentOff );

			// Materials, as (shader, layer textures) sets...
			Func<ApeFile, HashSet<string>> MtlKeys = f => new HashSet<string>( f.Segments.SelectMany( s => s.Materials ).Select( m =>
				string.Format( "shader {0} layers {1}: {2}", m.Commands.ShaderNum, m.LayersUsed,
					string.Join( " | ", m.Layers.Take( (int)m.LayersUsed ).Select( l => string.Join( ",", l.Texnames.Select( (n, i) => n == "" || i == Decompile.LIGHTMAP_SLOT ? null : i + "=" + n.ToLowerInvariant() ).Where( n => n != null ) ) ) ) ) ) );
			HashSet<string> OurMtls = MtlKeys( Ours ), TheirMtls = MtlKeys( Theirs );
			Console.WriteLine( "materials: {0} kinds in the source, {1} in ours, {2} the same", TheirMtls.Count, OurMtls.Count, OurMtls.Intersect( TheirMtls ).Count() );
			foreach( string s in TheirMtls.Except( OurMtls ) ) {
				Console.WriteLine( "  only in the source: " + s );
			}
			foreach( string s in OurMtls.Except( TheirMtls ) ) {
				Console.WriteLine( "  only in ours:       " + s );
			}
		}
	}
}

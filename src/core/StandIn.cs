//////////////////////////////////////////////////////////////////////////////////////
// StandIn.cs - a placed mesh the master lacks, built from the meshes the game draws in its place.
//
// A world can place a mesh with no entry in the master: the game builds something else there (a door from its mesh=
// game data, a RAT vehicle from fixed meshes in its code), but pasm's lightmapper baked the placement with the placed
// mesh's .ape, and skips it when the .ape isn't there.  standins.csv beside unpasm.exe gives each such mesh a recipe:
//
//   <placed mesh>,<mesh> [<mesh>@<bone>]... [-lights]
//
// The first mesh as it is; each <mesh>@<bone> attached as the game attaches it, its model space at that bone of the first
// mesh, in its rest pose, unit (CEntity::Relocate_RotXlatFromUnitMtx_WS with the bone's palette matrix, then glued:
// vehiclerat.cpp ClassHierarchyAddToWorld, the RAT's turret at AttachPoint_Turret); -lights leaves out the meshes' own
// lights (dynamic lights the game would switch on: the RAT's headlamp).  Research 1's grmrratnd00 = GRMRRata_00 with
// grmrturret1 at AttachPoint_Turret.  A placement whose mesh= game data names a mesh in the master needs no row.
//
//   <placed mesh>,<mesh>,-cut
//
// The placed mesh was another shape than the drawn one, and the world is cut along it: the shape is read from the world's
// own geometry at the placements (StandInCut below), the drawn mesh gives its bones, materials and vertex format.
// Repair 1's gosr_door2 (its four upper doorways) with gosr_door1.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/19/26 unpasm      Created.
// 12/23/26 unpasm      -cut: a stand-in shaped by the world's cut at its placements (StandInCut).
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {

	class StandInRecipe {
		public string Placed, Base;
		public List<KeyValuePair<string, string>> Attach = new List<KeyValuePair<string, string>>();	// mesh, bone of the base
		public bool NoLights;
		public bool Cut;		// (the shape from the world's cut at the placements: StandInCut)

		public IEnumerable<string> Meshes {
			get { return new[] { Base }.Concat( Attach.Select( a => a.Key ) ); }
		}

		public override string ToString() {
			return Base + string.Concat( Attach.Select( a => " + " + a.Key + " at " + a.Value ) ) + (NoLights ? ", without its lights" : "") + (Cut ? " (written in the shape the world is cut to at the placements)" : "");
		}

		// "<mesh> [<mesh>@<bone>]... [-lights]"...
		public static StandInRecipe Parse( string sPlaced, string s ) {
			StandInRecipe r = new StandInRecipe { Placed = sPlaced };
			foreach( string sTok in s.Split( new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries ) ) {
				if( sTok.Equals( "-lights", StringComparison.OrdinalIgnoreCase ) ) {
					r.NoLights = true;
				} else if( sTok.Equals( "-cut", StringComparison.OrdinalIgnoreCase ) ) {
					r.Cut = true;
				} else if( r.Base == null && !sTok.Contains( "@" ) ) {
					r.Base = sTok;
				} else if( sTok.Contains( "@" ) ) {
					int n = sTok.IndexOf( '@' );
					r.Attach.Add( new KeyValuePair<string, string>( sTok.Substring( 0, n ), sTok.Substring( n + 1 ) ) );
				} else if( sTok != "+" ) {
					throw new FormatException( "standins.csv, " + sPlaced + ": what is \"" + sTok + "\"? (<mesh> [<mesh>@<bone>]... [-lights] [-cut])" );
				}
			}
			if( r.Base == null ) {
				throw new FormatException( "standins.csv, " + sPlaced + ": no mesh" );
			}
			return r;
		}
	}

	static class StandIn {
		// The stand-in: the base APE with each attachment merged in (its bones under the attach bone, its vertices moved
		// into the base's model space), the lights left out when asked...
		public static ApeFile Build( StandInRecipe r, Func<string, ApeFile> Decompiled, Func<IEnumerable<XbWorld>> Worlds = null ) {
			ApeFile Ape = Decompiled( r.Base );
			if( r.Cut && Worlds != null ) {
				StandInCut.Shape( Ape, r, Worlds() );
			}
			foreach( KeyValuePair<string, string> a in r.Attach ) {
				_Attach( Ape, Decompiled( a.Key ), a.Value, a.Key );
			}
			if( r.NoLights ) {
				Ape.Lights.Clear();
			}
			Ape.Name = r.Placed;
			return Ape;
		}

		static void _Attach( ApeFile Ape, ApeFile Part, string sBone, string sPart ) {
			int nAt = Ape.Bones.FindIndex( b => b.Name.Equals( sBone, StringComparison.OrdinalIgnoreCase ) );
			if( nAt < 0 ) {
				throw new Exception( string.Format( "{0} has no bone {1} to attach {2} to", Ape.Name, sBone, sPart ) );
			}
			// The bone's rest matrix in the base's model space, unit as the game takes it: the part's model space there...
			Mtx43 T = _Unit( _Inverse( Ape.Bones[nAt].ModelToBone ) );
			Mtx43 TInv = _Inverse( T );
			// The part's bones: its root (the scene root, at its origin) becomes the attach bone itself, the rest follow
			// it, renamed where a name is the base's already...
			HashSet<string> Names = new HashSet<string>( Ape.Bones.Select( b => b.Name ), StringComparer.OrdinalIgnoreCase );
			int[] anMap = new int[Part.Bones.Count];
			int nNext = Ape.Bones.Count;
			for( int i = 0; i < Part.Bones.Count; i++ ) {
				bool bRoot = Part.Bones[i].Parent < 0 && _IsIdentity( Part.Bones[i].ModelToBone );
				anMap[i] = bRoot ? nAt : nNext++;
			}
			for( int i = 0; i < Part.Bones.Count; i++ ) {
				ApeBone p = Part.Bones[i];
				if( anMap[i] == nAt ) {
					Ape.Bones[nAt].Children.AddRange( p.Children.Select( c => anMap[c] ) );
					continue;
				}
				string sName = p.Name;
				for( int k = 1; Names.Contains( sName ); k++ ) {
					sName = (k == 1 ? "T_" : "T" + k + "_") + p.Name;
				}
				if( sName.Length > 31 ) {
					throw new Exception( "bone name too long after renaming: " + sName );
				}
				Names.Add( sName );
				Ape.Bones.Add( new ApeBone {
					Name = sName, Flags = p.Flags, Index = (uint)anMap[i], Parent = p.Parent < 0 ? nAt : anMap[p.Parent],
					ModelToBone = _Mul( TInv, p.ModelToBone ), Children = p.Children.Select( c => anMap[c] ).ToList(), Unused = p.Unused
				} );
			}
			// The part's segments, moved into the base's model space, their weights on the new bones...
			HashSet<string> Segs = new HashSet<string>( Ape.Segments.Select( s => s.Name ), StringComparer.OrdinalIgnoreCase );
			foreach( ApeSegment s in Part.Segments ) {
				string sName = s.Name;
				for( int k = 1; Segs.Contains( sName ); k++ ) {
					sName = (k == 1 ? "T_" : "T" + k + "_") + s.Name;
				}
				Segs.Add( sName );
				s.Name = sName;
				foreach( ApeVert v in s.Verts ) {
					v.Pos = _Xform( T, v.Pos );
					v.Norm = _Rotate( T, v.Norm );
					for( int w = 0; w < 4; w++ ) {
						if( w < (int)v.NumWeights ) {
							v.BoneIndex[w] = anMap[(int)v.BoneIndex[w]];
						}
					}
				}
				Ape.Segments.Add( s );
			}
			foreach( ApeLight l in Part.Lights ) {
				l.Sphere.Pos = _Xform( T, l.Sphere.Pos );
				l.Dir = _Rotate( T, l.Dir );
				Ape.Lights.Add( l );
			}
			if( Ape.Bones.Count > 255 ) {
				throw new Exception( Ape.Name + ": " + Ape.Bones.Count + " bones with " + sPart );
			}
		}

		// Row-vector 4x3 matrices (p' = p.x Right + p.y Up + p.z Front + Pos), as CFMtx43...
		internal static Vec3 _Xform( Mtx43 m, Vec3 p ) {
			return new Vec3( p.X * m.Right.X + p.Y * m.Up.X + p.Z * m.Front.X + m.Pos.X,
				p.X * m.Right.Y + p.Y * m.Up.Y + p.Z * m.Front.Y + m.Pos.Y,
				p.X * m.Right.Z + p.Y * m.Up.Z + p.Z * m.Front.Z + m.Pos.Z );
		}
		static Vec3 _Rotate( Mtx43 m, Vec3 p ) {
			Vec3 v = new Vec3( p.X * m.Right.X + p.Y * m.Up.X + p.Z * m.Front.X, p.X * m.Right.Y + p.Y * m.Up.Y + p.Z * m.Front.Y,
				p.X * m.Right.Z + p.Y * m.Up.Z + p.Z * m.Front.Z );
			double d = Math.Sqrt( (double)v.X * v.X + (double)v.Y * v.Y + (double)v.Z * v.Z );
			return d > 0 ? new Vec3( (float)(v.X / d), (float)(v.Y / d), (float)(v.Z / d) ) : v;
		}
		// a then b: p (a b)...
		static Mtx43 _Mul( Mtx43 a, Mtx43 b ) {
			Mtx43 m;
			m.Right = _Rotate3( b, a.Right );
			m.Up = _Rotate3( b, a.Up );
			m.Front = _Rotate3( b, a.Front );
			m.Pos = _Xform( b, a.Pos );
			return m;
		}
		static Vec3 _Rotate3( Mtx43 m, Vec3 p ) {
			return new Vec3( p.X * m.Right.X + p.Y * m.Up.X + p.Z * m.Front.X, p.X * m.Right.Y + p.Y * m.Up.Y + p.Z * m.Front.Y,
				p.X * m.Right.Z + p.Y * m.Up.Z + p.Z * m.Front.Z );
		}
		internal static Mtx43 _Inverse( Mtx43 m ) {
			double a = m.Right.X, b = m.Right.Y, c = m.Right.Z, d = m.Up.X, e = m.Up.Y, f = m.Up.Z, g = m.Front.X, h = m.Front.Y, k = m.Front.Z;
			double det = a * (e * k - f * h) - b * (d * k - f * g) + c * (d * h - e * g);
			if( Math.Abs( det ) < 1e-20 ) {
				throw new Exception( "a bone matrix that can't be inverted" );
			}
			double[] r = { (e * k - f * h) / det, (c * h - b * k) / det, (b * f - c * e) / det,
				(f * g - d * k) / det, (a * k - c * g) / det, (c * d - a * f) / det,
				(d * h - e * g) / det, (b * g - a * h) / det, (a * e - b * d) / det };
			Mtx43 o = new Mtx43();
			o.Right = new Vec3( (float)r[0], (float)r[1], (float)r[2] );
			o.Up = new Vec3( (float)r[3], (float)r[4], (float)r[5] );
			o.Front = new Vec3( (float)r[6], (float)r[7], (float)r[8] );
			Vec3 p = _Rotate3( o, m.Pos );
			o.Pos = new Vec3( -p.X, -p.Y, -p.Z );
			return o;
		}
		// The rows made unit length and square (Gram-Schmidt from the front, as a unit matrix the game builds)...
		static Mtx43 _Unit( Mtx43 m ) {
			Vec3 f = _Norm( m.Front );
			Vec3 u = _Norm( _Sub( m.Up, _Scale( f, _Dot( m.Up, f ) ) ) );
			Vec3 r = _Cross( u, f );
			if( _Dot( r, m.Right ) < 0 ) {
				r = new Vec3( -r.X, -r.Y, -r.Z );
			}
			m.Right = r; m.Up = u; m.Front = f;
			return m;
		}
		static bool _IsIdentity( Mtx43 m ) {
			return Math.Abs( m.Right.X - 1 ) < 1e-5 && Math.Abs( m.Up.Y - 1 ) < 1e-5 && Math.Abs( m.Front.Z - 1 ) < 1e-5
				&& Math.Abs( m.Pos.X ) + Math.Abs( m.Pos.Y ) + Math.Abs( m.Pos.Z ) < 1e-5;
		}
		static double _Dot( Vec3 a, Vec3 b ) { return (double)a.X * b.X + (double)a.Y * b.Y + (double)a.Z * b.Z; }
		static Vec3 _Sub( Vec3 a, Vec3 b ) { return new Vec3( a.X - b.X, a.Y - b.Y, a.Z - b.Z ); }
		static Vec3 _Scale( Vec3 a, double s ) { return new Vec3( (float)(a.X * s), (float)(a.Y * s), (float)(a.Z * s) ); }
		static Vec3 _Cross( Vec3 a, Vec3 b ) { return new Vec3( (float)((double)a.Y * b.Z - (double)a.Z * b.Y), (float)((double)a.Z * b.X - (double)a.X * b.Z), (float)((double)a.X * b.Y - (double)a.Y * b.X) ); }
		static Vec3 _Norm( Vec3 a ) { double d = Math.Sqrt( _Dot( a, a ) ); return d > 0 ? _Scale( a, 1 / d ) : a; }
	}
}

//////////////////////////////////////////////////////////////////////////////////////
// ApeTris.cs - a data file's triangle edits ("#! apetris ...") replayed on a decompiled world.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/01/26 unpasm      Created for the shipping build from the development unpasm's Program.cs (apetris).
// 12/10/26 unpasm      Apply: the edit on a world in memory (worlds --recover makes all a world's edits on one copy, not each through temp files).
// 12/11/26 unpasm      One copy for unpasm and lmtools (lmtools' apetris command and worlds --recover call Apply too).
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {

	static class ApeTris {
		// Where "-step" moved a vertex from: the segment and the moved position (its bits) to the position before any step.
		// ApplyOrder keys a triangle by its corners before the steps (LmData.ApplyOrder), as the compiled triangle has them;
		// worlds --recover empties it before a world's edits (--nostepkey: left empty)...
		public static Dictionary<string, Vec3> SteppedFrom = new Dictionary<string, Vec3>();
		public static bool StepKey = true;
		public static string PosBits( string sSegment, Vec3 p ) {
			return sSegment + "|" + BitConverter.ToInt32( BitConverter.GetBytes( p.X ), 0 ) + "|" + BitConverter.ToInt32( BitConverter.GetBytes( p.Y ), 0 ) + "|" + BitConverter.ToInt32( BitConverter.GetBytes( p.Z ), 0 );
		}
		public static Vec3 BeforeSteps( string sSegment, Vec3 p ) {
			Vec3 o;
			return SteppedFrom.Count > 0 && SteppedFrom.TryGetValue( PosBits( sSegment, p ), out o ) ? o : p;
		}

		// The edit on a world in memory, asArgs: "apetris" "" "" <edit> <segment> <material index> ...; sName heads the report line,
		// bQuiet leaves out the line for each triangle.  worlds --recover makes a data file's edits one after another on one world...
		public static void Apply( ApeFile f, string[] asArgs, string sName, bool bQuiet ) {
			// Triangles of a source APE/.wld dropped or turned over: apetris <in> <out> (-drop | -flip) <segment> <material
			// index> <triangle index>[,<triangle index>...] (indices as apeinfo -tris lists them, from 0).  -flip swaps two
			// corners and negates the three corners' normals (corners another triangle shares get their own copies);
			// -normals negates the normals only and keeps the winding; -turn swaps corners 0 and 1 (and negates the normals), which
			// gives a two-sided face pasm wrote as a back (v1, v0, v2) its front again (11/28, Night Sneak 2: -flip's swap of
			// corners 1 and 2 is the same face but another first corner, and pasm's chart links go by corner order)...
			bool bDrop = asArgs[3] == "-drop";
			ApeSegment Seg = f.Segments.First( s => s.Name.Equals( asArgs[4], StringComparison.OrdinalIgnoreCase ) );
			int nMtl = int.Parse( asArgs[5] );
			ApeMaterial Mtl = Seg.Materials[nMtl];
			bool bBoxCmd = asArgs[3] == "-nolmblockbox" || asArgs[3] == "-nolmblockcut", bCut = asArgs[3] == "-nolmblockcut";
			List<int> Tris = bBoxCmd ? new List<int>() : asArgs[6].Split( ',' ).Select( s => int.Parse( s ) ).OrderByDescending( n => n ).ToList();
			if( bBoxCmd ) {
				// (-nolmblockbox <segment> <material> <x0> <x1> <z0> <z1>: the material's triangles whose centre lies in that
				// box (seen from above) go into a copy of the material flagged *nolmblock (0x40), at the segment's end:
				// for one surface that blocked the bake's light in one place and not in another. we01's red rock...)
				double bx0 = double.Parse( asArgs[6], System.Globalization.CultureInfo.InvariantCulture ), bx1 = double.Parse( asArgs[7], System.Globalization.CultureInfo.InvariantCulture );
				double bz0 = double.Parse( asArgs[8], System.Globalization.CultureInfo.InvariantCulture ), bz1 = double.Parse( asArgs[9], System.Globalization.CultureInfo.InvariantCulture );
				// (two more numbers, <y0> <y1>: only triangles whose LOWEST corner is at that height; we01's rock tops, 11/24)...
				// (-nolmblockcut <segment> <material> <x0> <x1> <z0> <z1> <y>: the triangles in the box are cut at that height
				// and the parts ABOVE it go into the *nolmblock copy: for we01's grate columns, whose lower part shades the
				// floor from the lamps while the sun passes the upper part, 11/24)...
				float fCut = bCut ? float.Parse( asArgs[10], System.Globalization.CultureInfo.InvariantCulture ) : 0;
				Func<ApeVert, ApeVert, uint> CutAt = ( va, vb ) => {
					float ft = (fCut - va.Pos.Y) / (vb.Pos.Y - va.Pos.Y);
					BinWriter Wx = new BinWriter();
					va.Write( Wx );
					ApeVert c = ApeVert.Read( new ApeReader( Wx.ToArray() ) );
					c.Pos = new Vec3( va.Pos.X + (vb.Pos.X - va.Pos.X) * ft, fCut, va.Pos.Z + (vb.Pos.Z - va.Pos.Z) * ft );
					c.Norm = new Vec3( va.Norm.X + (vb.Norm.X - va.Norm.X) * ft, va.Norm.Y + (vb.Norm.Y - va.Norm.Y) * ft, va.Norm.Z + (vb.Norm.Z - va.Norm.Z) * ft );
					c.R = va.R + (vb.R - va.R) * ft; c.G = va.G + (vb.G - va.G) * ft; c.B = va.B + (vb.B - va.B) * ft; c.A = va.A + (vb.A - va.A) * ft;
					for( int k = 0; k < 4; k++ ) { c.U[k] = va.U[k] + (vb.U[k] - va.U[k]) * ft; c.V[k] = va.V[k] + (vb.V[k] - va.V[k]) * ft; }
					Seg.Verts.Add( c );
					return (uint)(Seg.Verts.Count - 1);
				};
				bool bY = !bCut && asArgs.Length >= 12;
				double by0 = bY ? double.Parse( asArgs[10], System.Globalization.CultureInfo.InvariantCulture ) : 0, by1 = bY ? double.Parse( asArgs[11], System.Globalization.CultureInfo.InvariantCulture ) : 0;
				List<uint> Stay = new List<uint>(), Go = new List<uint>();
				for( int n = (int)Mtl.FirstIndex; n + 2 < Mtl.FirstIndex + Mtl.NumIndices; n += 3 ) {
					ApeVert v0 = Seg.Verts[(int)Seg.Indices[n]], v1 = Seg.Verts[(int)Seg.Indices[n + 1]], v2 = Seg.Verts[(int)Seg.Indices[n + 2]];
					double cx = (v0.Pos.X + v1.Pos.X + v2.Pos.X) / 3.0, cz = (v0.Pos.Z + v1.Pos.Z + v2.Pos.Z) / 3.0;
					double fLow = Math.Min( v0.Pos.Y, Math.Min( v1.Pos.Y, v2.Pos.Y ) );
					if( bCut && cx >= bx0 && cx <= bx1 && cz >= bz0 && cz <= bz1 ) {
						ApeVert[] av = { v0, v1, v2 }; uint[] ai = { Seg.Indices[n], Seg.Indices[n + 1], Seg.Indices[n + 2] };
						// (a last word "below": the parts BELOW the height are the ones that stop blocking)
						bool bBelow = asArgs.Length > 11 && asArgs[11] == "below";
						bool[] ab = { bBelow ? v0.Pos.Y < fCut : v0.Pos.Y > fCut, bBelow ? v1.Pos.Y < fCut : v1.Pos.Y > fCut, bBelow ? v2.Pos.Y < fCut : v2.Pos.Y > fCut };
						int nAb = (ab[0] ? 1 : 0) + (ab[1] ? 1 : 0) + (ab[2] ? 1 : 0);
						if( nAb == 3 || nAb == 0 ) { List<uint> All = nAb == 3 ? Go : Stay; All.Add( ai[0] ); All.Add( ai[1] ); All.Add( ai[2] ); continue; }
						// (the corner alone on its side of the cut, then the other two in the triangle's own order)
						int ka = 0;
						for( int k = 0; k < 3; k++ ) if( ab[k] == (nAb == 1) ) ka = k;
						int kb = (ka + 1) % 3, kc = (ka + 2) % 3;
						uint np = CutAt( av[ka], av[kb] ), nq = CutAt( av[ka], av[kc] );
						List<uint> Lone = nAb == 1 ? Go : Stay, Pair = nAb == 1 ? Stay : Go;
						Lone.Add( ai[ka] ); Lone.Add( np ); Lone.Add( nq );
						Pair.Add( np ); Pair.Add( ai[kb] ); Pair.Add( ai[kc] );
						Pair.Add( np ); Pair.Add( ai[kc] ); Pair.Add( nq );
						continue;
					}
					List<uint> To = cx >= bx0 && cx <= bx1 && cz >= bz0 && cz <= bz1 && (!bY || (fLow >= by0 && fLow <= by1)) ? Go : Stay;
					To.Add( Seg.Indices[n] ); To.Add( Seg.Indices[n + 1] ); To.Add( Seg.Indices[n + 2] );
				}
				int nOld = (int)Mtl.NumIndices;
				Seg.Indices.RemoveRange( (int)Mtl.FirstIndex, nOld );
				Seg.Indices.InsertRange( (int)Mtl.FirstIndex, Stay );
				Mtl.NumIndices = (uint)Stay.Count;
				foreach( ApeMaterial m in Seg.Materials ) if( m != Mtl && m.FirstIndex > Mtl.FirstIndex ) m.FirstIndex -= (uint)(nOld - Stay.Count);
				BinWriter Wb = new BinWriter();
				Mtl.Write( Wb );
				ApeMaterial Clear = ApeMaterial.Read( new ApeReader( Wb.ToArray() ) );
				Clear.FirstIndex = (uint)Seg.Indices.Count; Clear.NumIndices = (uint)Go.Count;
				Clear.Flags |= 0x40; Clear.Commands.Flags |= 0x40;
				foreach( ApeLayer l in Clear.Layers ) l.Commands.Flags |= 0x40;
				Seg.Indices.AddRange( Go );
				Seg.Materials.Add( Clear );
				Console.WriteLine( "{0}: {1} of {2} triangles of material {3} moved to a *nolmblock copy (material {4})", sName, Go.Count / 3, nOld / 3, nMtl, Seg.Materials.Count - 1 );
				return;
			}
			if( asArgs[3] == "-vertrad" ) {
				// (-vertrad: the triangles go into a copy of the material, at the segment's end, flagged *vertrad
				// (VERT_RADIOSITY + DO_NOT_LM), on their own copies of the corners with black art colours, so pasm
				// bakes their light into vertex colours instead of a lightmap: for slivers too thin for a chart, which
				// pasm's 3x3 lightmap filter mixes with the unlit texels beside them...)
				List<uint> Moved = new List<uint>();
				foreach( int t in Tris ) {
					int n = (int)Mtl.FirstIndex + t * 3;
					if( t < 0 || t * 3 + 2 >= Mtl.NumIndices ) throw new Exception( "no triangle " + t );
					for( int k = 0; k < 3; k++ ) {
						BinWriter Wv = new BinWriter();
						Seg.Verts[(int)Seg.Indices[n + k]].Write( Wv );
						ApeVert c = ApeVert.Read( new ApeReader( Wv.ToArray() ) );
						c.R = 0; c.G = 0; c.B = 0;
						// (-normalsup: the copies' normals set straight up; pasm lights a vertex by its normal, and a ground
						// sliver the decompiler wrote facing down bakes black...)
						if( asArgs.Contains( "-normalsup" ) ) c.Norm = new Vec3( 0, 1, 0 );
						// (an optional art colour for the corners at one place, "x,y,z=r,g,b": pasm writes clamp(light + art),
						// so a corner pasm leaves in shadow (its ray starts on a neighbour's edge) can be brought up...)
						if( asArgs.Length > 7 ) {
							string[] asP = asArgs[7].Split( '=' ); float[] afP = asP[0].Split( ',' ).Select( x => float.Parse( x, System.Globalization.CultureInfo.InvariantCulture ) ).ToArray();
							float[] afC = asP[1].Split( ',' ).Select( x => float.Parse( x, System.Globalization.CultureInfo.InvariantCulture ) ).ToArray();
							if( Math.Abs( c.Pos.X - afP[0] ) < 0.01f && Math.Abs( c.Pos.Y - afP[1] ) < 0.01f && Math.Abs( c.Pos.Z - afP[2] ) < 0.01f ) { c.R = afC[0]; c.G = afC[1]; c.B = afC[2]; }
						}
						Seg.Verts.Add( c );
						Moved.Add( (uint)(Seg.Verts.Count - 1) );
					}
					Seg.Indices.RemoveRange( n, 3 );
					Mtl.NumIndices -= 3;
					foreach( ApeMaterial m in Seg.Materials ) if( m != Mtl && m.FirstIndex > Mtl.FirstIndex ) m.FirstIndex -= 3;
				}
				// (-split n: each triangle cut into n pieces from its sharpest corner along its two long edges, so a long
				// sliver has corners every so often for the vertex colours to follow light and shadow along it...)
				int nSplitArg = Array.IndexOf( asArgs, "-split" );
				if( nSplitArg > 0 ) {
					int nPieces = int.Parse( asArgs[nSplitArg + 1] );
					Func<ApeVert, ApeVert, float, ApeVert> Mix = ( va, vb, ft ) => {
						BinWriter Wx = new BinWriter();
						va.Write( Wx );
						ApeVert c = ApeVert.Read( new ApeReader( Wx.ToArray() ) );
						c.Pos = new Vec3( va.Pos.X + (vb.Pos.X - va.Pos.X) * ft, va.Pos.Y + (vb.Pos.Y - va.Pos.Y) * ft, va.Pos.Z + (vb.Pos.Z - va.Pos.Z) * ft );
						for( int k = 0; k < 4; k++ ) { c.U[k] = va.U[k] + (vb.U[k] - va.U[k]) * ft; c.V[k] = va.V[k] + (vb.V[k] - va.V[k]) * ft; }
						return c;
					};
					Func<ApeVert, ApeVert, double> Len = ( va, vb ) => Math.Sqrt( Math.Pow( va.Pos.X - vb.Pos.X, 2 ) + Math.Pow( va.Pos.Y - vb.Pos.Y, 2 ) + Math.Pow( va.Pos.Z - vb.Pos.Z, 2 ) );
					List<uint> Cut = new List<uint>();
					for( int t = 0; t + 2 < Moved.Count; t += 3 ) {
						ApeVert[] v = { Seg.Verts[(int)Moved[t]], Seg.Verts[(int)Moved[t + 1]], Seg.Verts[(int)Moved[t + 2]] };
						// (the apex is the corner opposite the shortest edge)
						int nApex = 0; double fShort = double.MaxValue;
						for( int k = 0; k < 3; k++ ) { double d = Len( v[(k + 1) % 3], v[(k + 2) % 3] ); if( d < fShort ) { fShort = d; nApex = k; } }
						ApeVert vA = v[nApex], v1 = v[(nApex + 1) % 3], v2 = v[(nApex + 2) % 3];
						uint[] an = new uint[nPieces + 1], bn = new uint[nPieces + 1];
						for( int i = 0; i <= nPieces; i++ ) {
							Seg.Verts.Add( Mix( vA, v1, (float)i / nPieces ) ); an[i] = (uint)(Seg.Verts.Count - 1);
							Seg.Verts.Add( Mix( vA, v2, (float)i / nPieces ) ); bn[i] = (uint)(Seg.Verts.Count - 1);
						}
						Cut.Add( an[0] ); Cut.Add( an[1] ); Cut.Add( bn[1] );
						for( int i = 1; i < nPieces; i++ ) {
							Cut.Add( an[i] ); Cut.Add( an[i + 1] ); Cut.Add( bn[i + 1] );
							Cut.Add( an[i] ); Cut.Add( bn[i + 1] ); Cut.Add( bn[i] );
						}
					}
					Moved = Cut;
				}
				BinWriter Wm = new BinWriter();
				Mtl.Write( Wm );
				ApeMaterial New = ApeMaterial.Read( new ApeReader( Wm.ToArray() ) );
				New.FirstIndex = (uint)Seg.Indices.Count; New.NumIndices = (uint)Moved.Count;
				New.Flags |= 0x84; New.Commands.Flags |= 0x84;
				foreach( ApeLayer l in New.Layers ) l.Commands.Flags |= 0x84;
				Seg.Indices.AddRange( Moved );
				Seg.Materials.Add( New );
				Console.WriteLine( "{0}: {1} triangles moved to a *vertrad copy of material {2} (material {3})", sName, Tris.Count, nMtl, Seg.Materials.Count - 1 );
				return;
			}
			if( asArgs[3] == "-into" ) {
				// (-into <segment> <material> <triangle,...> <other material>: the triangles moved to the end of another material of the
				// segment, where "#! order" then places them; a material left with none keeps its number until the world is written (ApeFile.
				// DropFlatMaterials).  For a triangle the decompile parted from its material because it has no collision triangle
				// though pasm made none for it on its own: a needle with two corners in one place is drawn and lightmapped but
				// never collides.  Retail's charts have it inside the material's run, and a material of its own stands before or
				// after that run whole: Chase vol 13, two needles of the pipe at the head of the page, every chart behind them off...)
				ApeMaterial To = Seg.Materials[int.Parse( asArgs[7] )];
				if( To == Mtl ) throw new Exception( "-into: the same material" );
				List<uint> Moved = new List<uint>();
				foreach( int t in Tris ) {
					if( t < 0 || t * 3 + 2 >= Mtl.NumIndices ) throw new Exception( "no triangle " + t );
					int n = (int)Mtl.FirstIndex + t * 3;
					Moved.InsertRange( 0, Seg.Indices.GetRange( n, 3 ) );
					Seg.Indices.RemoveRange( n, 3 );
					Mtl.NumIndices -= 3;
					foreach( ApeMaterial m in Seg.Materials ) if( m != Mtl && m.FirstIndex > Mtl.FirstIndex ) m.FirstIndex -= 3;
				}
				int nAt = (int)(To.FirstIndex + To.NumIndices);
				Seg.Indices.InsertRange( nAt, Moved );
				foreach( ApeMaterial m in Seg.Materials ) if( m != To && m.FirstIndex >= nAt ) m.FirstIndex += (uint)Moved.Count;
				To.NumIndices += (uint)Moved.Count;
				Console.WriteLine( "{0}: {1} triangles of material {2} into material {3}{4}", sName, Tris.Count, nMtl, asArgs[7], Mtl.NumIndices == 0 ? " (material " + nMtl + " left with none: taken out as the world is written)" : "" );
				return;
			}
			if( asArgs[3] == "-step" ) {
				// (-step <segment> <material> <triangle> <corner 0-2> <x|y|z> <n>: that corner's vertex moved n floats along the axis (n < 0:
				// toward minus), for every triangle that uses it.  A corner pasm's own cut left one float short of its strip's other
				// corners on a vis cell's plane puts a sliver wholly within the clipper's 0.001 of the next cell, and pasm then files it
				// there, at the head of that volume's list (Chase, 12/22: vol00 / vol13 slivers into vol10 / vol14); one float on and
				// it is filed as the slivers beside it are...)
				foreach( int t in Tris ) {
					if( t < 0 || t * 3 + 2 >= Mtl.NumIndices ) throw new Exception( "no triangle " + t );
					int nCorner = int.Parse( asArgs[7] ), nSteps = int.Parse( asArgs[9] );
					int nAxis = "xyz".IndexOf( asArgs[8].ToLowerInvariant() );
					if( nCorner < 0 || nCorner > 2 || nAxis < 0 || asArgs[8].Length != 1 ) throw new Exception( "-step: corner 0-2 and axis x, y or z" );
					ApeVert v = Seg.Verts[(int)Seg.Indices[(int)Mtl.FirstIndex + t * 3 + nCorner]];
					float[] p = { v.Pos.X, v.Pos.Y, v.Pos.Z };
					float fWas = p[nAxis];
					for( int k = 0; k < Math.Abs( nSteps ); k++ ) {
						// (one float on: the bits up when the value and the direction have one sign, down otherwise; zero is left alone)
						int nBits = BitConverter.ToInt32( BitConverter.GetBytes( p[nAxis] ), 0 );
						if( p[nAxis] == 0 ) throw new Exception( "-step: a coordinate of 0" );
						nBits += (p[nAxis] > 0) == (nSteps > 0) ? 1 : -1;
						p[nAxis] = BitConverter.ToSingle( BitConverter.GetBytes( nBits ), 0 );
					}
					if( StepKey ) {
						// (a vertex stepped twice keeps the place it first had)
						Vec3 Was = BeforeSteps( Seg.Name, v.Pos );
						SteppedFrom.Remove( PosBits( Seg.Name, v.Pos ) );
						SteppedFrom[PosBits( Seg.Name, new Vec3( p[0], p[1], p[2] ) )] = Was;
					}
					v.Pos = new Vec3( p[0], p[1], p[2] );
					if( !bQuiet ) Console.WriteLine( "  triangle {0} corner {1}: {2} {3:R} -> {4:R}", t, nCorner, asArgs[8], fWas, p[nAxis] );
				}
				Console.WriteLine( "{0}: {1} corners stepped", sName, Tris.Count );
				return;
			}
			foreach( int t in Tris ) {
				int n = (int)Mtl.FirstIndex + t * 3;
				if( t < 0 || t * 3 + 2 >= Mtl.NumIndices ) throw new Exception( "no triangle " + t );
				ApeVert v0 = Seg.Verts[(int)Seg.Indices[n]], v1 = Seg.Verts[(int)Seg.Indices[n + 1]], v2 = Seg.Verts[(int)Seg.Indices[n + 2]];
				if( !bQuiet ) Console.WriteLine( "  {0} triangle {1}: {2} {3} {4} n {5}", bDrop ? "dropped" : "turned over", t, v0.Pos, v1.Pos, v2.Pos, v0.Norm );
				if( bDrop ) {
					Seg.Indices.RemoveRange( n, 3 );
					Mtl.NumIndices -= 3;
					foreach( ApeMaterial m in Seg.Materials ) if( m != Mtl && m.FirstIndex > Mtl.FirstIndex ) m.FirstIndex -= 3;
				} else {
					for( int k = 0; k < 3; k++ ) {
						byte[] b = new byte[ApeVert.BYTES];
						BinWriter Wv = new BinWriter();
						Seg.Verts[(int)Seg.Indices[n + k]].Write( Wv );
						ApeVert c = ApeVert.Read( new ApeReader( Wv.ToArray() ) );
						c.Norm = new Vec3( -c.Norm.X, -c.Norm.Y, -c.Norm.Z );
						if( asArgs.Length > 7 ) c.Pos = new Vec3( c.Pos.X, c.Pos.Y + float.Parse( asArgs[7], System.Globalization.CultureInfo.InvariantCulture ), c.Pos.Z );		// (an optional lift, in y)
						Seg.Verts.Add( c );
						Seg.Indices[n + k] = (uint)(Seg.Verts.Count - 1);
					}
					if( asArgs[3] == "-turn" ) { uint nSwap = Seg.Indices[n]; Seg.Indices[n] = Seg.Indices[n + 1]; Seg.Indices[n + 1] = nSwap; }
					else if( asArgs[3] != "-normals" ) { uint nSwap = Seg.Indices[n + 1]; Seg.Indices[n + 1] = Seg.Indices[n + 2]; Seg.Indices[n + 2] = nSwap; }
				}
			}
			Console.WriteLine( "{0}: {1} triangles {2}", sName, Tris.Count, bDrop ? "dropped" : "turned over" );
			return;
		}
	}
}

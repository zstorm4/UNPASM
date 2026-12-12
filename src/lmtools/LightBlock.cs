//////////////////////////////////////////////////////////////////////////////////////
// LightBlock.cs - which occluders the bake ignored: world materials pasm was told not to
//   shadow with (*nolmblock, *nolmuse) and placed objects left out of the bake (*nolmuse),
//   read back from the shipped lightmaps.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// For every texel and light (and each of the sky's directions), the ray is traced; when one
// occluder alone blocks it (blocked, and clear with that occluder taken out), the light it
// would have had is that occluder's to explain. Per occluder: the texels' squared error
// against the shipped lightmap as the model has it (blocking) and with that light added
// (not blocking). An occluder whose texels fit clearly better unblocked didn't block in the
// bake. Only texels it alone shades count, so occluders don't trade blame.
//
// lmblock <mst> <world> (-ref <source .wld> | -lights <lmfit -out file>) [-samples n] [-top n]
//   With -ref: the source's lights, sky and ambient, and its *nolmblock / *nolmuse
//   materials and objects as the answers to score against.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/13/26 3DS port    Created.
// 12/03/26 3DS port    NoBlockFlags (*nolmuse blocks on vertex radiosity); the 0.01 start; duplicates dropped.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Unpasm {

	class LmBlockScore {
		public int Group, Texels;
		public double Blocking, Clear;		// squared error, 0-255 units
		public double Light;				// summed light it takes (0-255, luminance)
		public double Gain { get { return Blocking - Clear; } }
	}

	static class LightBlock {
		static readonly CultureInfo IC = CultureInfo.InvariantCulture;

		static readonly float[,] _aIco1 = {
			{ 0.0000f, 0.0000f, 1.0000f }, { 0.5257f, 0.0000f, 0.8507f }, { 0.1625f, 0.5000f, 0.8507f }, { -0.4253f, 0.3090f, 0.8507f },
			{ -0.4253f, -0.3090f, 0.8507f }, { 0.1625f, -0.5000f, 0.8507f }, { 0.8944f, 0.0000f, 0.4472f }, { 0.2764f, 0.8507f, 0.4472f },
			{ -0.7236f, 0.5257f, 0.4472f }, { -0.7236f, -0.5257f, 0.4472f }, { 0.2764f, -0.8507f, 0.4472f }, { 0.6882f, 0.5000f, 0.5257f },
			{ -0.2629f, 0.8090f, 0.5257f }, { -0.8507f, -0.0000f, 0.5257f }, { -0.2629f, -0.8090f, 0.5257f }, { 0.6882f, -0.5000f, 0.5257f },
			{ 0.9511f, 0.3090f, 0.0000f }, { 0.5878f, 0.8090f, 0.0000f }, { -0.0000f, 1.0000f, 0.0000f }, { -0.5878f, 0.8090f, 0.0000f },
			{ -0.9511f, 0.3090f, 0.0000f }, { -0.9511f, -0.3090f, 0.0000f }, { -0.5878f, -0.8090f, 0.0000f }, { 0.0000f, -1.0000f, 0.0000f },
			{ 0.5878f, -0.8090f, 0.0000f }, { 0.9511f, -0.3090f, 0.0000f },
		};

		// A light's unshadowed contribution at a sample and the segment to test (o, d, tmin); false when none...
		static bool _Unshadowed( LmSample s, LmLight L, double[] rgb, out double dx, out double dy, out double dz, out double tMin ) {
			dx = dy = dz = 0; tMin = 0;
			double f;
			if( L.Type == 2 ) {
				double c = -(L.DX * s.NX + L.DY * s.NY + L.DZ * s.NZ);
				if( c <= 0 ) return false;
				f = c;
				dx = -L.DX * 1e8; dy = -L.DY * 1e8; dz = -L.DZ * 1e8; tMin = 0.5 / 1e8;
			} else {
				double vx = L.X - s.X, vy = L.Y - s.Y, vz = L.Z - s.Z, e = L.Att * 2;
				if( !(Math.Abs( vx ) < e && Math.Abs( vy ) < e && Math.Abs( vz ) < e) ) return false;
				double r = Math.Sqrt( vx * vx + vy * vy + vz * vz );
				if( r == 0 ) return false;
				double c = (vx * s.NX + vy * s.NY + vz * s.NZ) / r;
				if( c <= 0 ) return false;
				f = c / (Math.PI * r * r);
				if( L.Type == 0 ) {
					double fAS = -(vx * L.DX + vy * L.DY + vz * L.DZ) / r;
					if( fAS <= 0 ) return false;
					double S = (fAS - L.CosOuter) * L.InvSpread;
					if( S <= 0 ) return false;
					if( S < 1 ) f *= S;
				}
				f *= L.Att;
				dx = vx; dy = vy; dz = vz; tMin = 0.001;
			}
			rgb[0] = f * L.CR; rgb[1] = f * L.CG; rgb[2] = f * L.CB;
			return true;
		}

		// Per occluder, how the shipped texels it alone shades fit, blocking and clear...
		public static Dictionary<int, LmBlockScore> Score( LmScene S, List<LmLight> Lights, double[] SkyH, double[] SkyZ, int[] Floor ) {
			int N = S.Samples.Count;
			Lights = LmLight.Dedup( Lights );
			double[][] Base = new double[N][];
			var Sole = new List<KeyValuePair<int, double[]>>[N];
			Parallel.For( 0, N, i => {
				LmSample s = S.Samples[i];
				double[] b = new double[3], c = new double[3];
				List<KeyValuePair<int, double[]>> L = null;
				Action<int, double[]> Add = ( g, v ) => {
					if( L == null ) L = new List<KeyValuePair<int, double[]>>();
					for( int k = 0; k < L.Count; k++ ) {
						if( L[k].Key == g ) { for( int ch = 0; ch < 3; ch++ ) L[k].Value[ch] += v[ch]; return; }
					}
					L.Add( new KeyValuePair<int, double[]>( g, (double[])v.Clone() ) );
				};
				foreach( LmLight Lt in Lights ) {
					double dx, dy, dz, t0;
					if( !_Unshadowed( s, Lt, c, out dx, out dy, out dz, out t0 ) ) continue;
					int g = S.Bvh.Blocker( s.X, s.Y, s.Z, dx, dy, dz, t0, 1.0, s.Plane, -1 );
					if( g < 0 ) { for( int ch = 0; ch < 3; ch++ ) b[ch] += c[ch]; continue; }
					if( S.Bvh.Blocker( s.X, s.Y, s.Z, dx, dy, dz, t0, 1.0, s.Plane, g ) < 0 ) Add( g, c );
				}
				if( SkyH != null ) {
					for( int k = 0; k < 26; k++ ) {
						double dx = _aIco1[k, 0], dy = _aIco1[k, 2], dz = _aIco1[k, 1];
						double cs = dx * s.NX + dy * s.NY + dz * s.NZ;
						if( cs <= 0 ) continue;
						double E = cs / 26.0;
						for( int ch = 0; ch < 3; ch++ ) c[ch] = E * Math.Max( 0, Math.Min( 1, SkyH[ch] + (SkyZ[ch] - SkyH[ch]) * dy ) );
						int g = S.Bvh.Blocker( s.X, s.Y, s.Z, dx * 10000, dy * 10000, dz * 10000, 0.0001, 1.0, s.Plane, -1 );
						if( g < 0 ) { for( int ch = 0; ch < 3; ch++ ) b[ch] += c[ch]; continue; }
						if( S.Bvh.Blocker( s.X, s.Y, s.Z, dx * 10000, dy * 10000, dz * 10000, 0.0001, 1.0, s.Plane, g ) < 0 ) Add( g, c );
					}
				}
				Base[i] = b;
				Sole[i] = L;
			} );
			var R = new Dictionary<int, LmBlockScore>();
			for( int i = 0; i < N; i++ ) {
				if( Sole[i] == null ) continue;
				LmSample s = S.Samples[i];
				int[] o = { s.R, s.G, s.B };
				int[] t0 = LmScene.BaseTexel( Base[i], Floor );
				double e0 = 0;
				for( int ch = 0; ch < 3; ch++ ) e0 += (t0[ch] - o[ch]) * (double)(t0[ch] - o[ch]);
				foreach( var kv in Sole[i] ) {
					double[] v = { Base[i][0] + kv.Value[0], Base[i][1] + kv.Value[1], Base[i][2] + kv.Value[2] };
					int[] t1 = LmScene.BaseTexel( v, Floor );
					double e1 = 0;
					for( int ch = 0; ch < 3; ch++ ) e1 += (t1[ch] - o[ch]) * (double)(t1[ch] - o[ch]);
					LmBlockScore B;
					if( !R.TryGetValue( kv.Key, out B ) ) R[kv.Key] = B = new LmBlockScore { Group = kv.Key };
					B.Texels++; B.Blocking += e0; B.Clear += e1;
					B.Light += (t1[0] + t1[1] + t1[2] - t0[0] - t0[1] - t0[2]) / 3.0;
				}
			}
			return R;
		}

		// A source material that does not block pasm's light: *nolmblock (0x40), or *nolmuse (0x20) on a material that is not vertex
		// radiosity (0x80): pasm's LMG_StaticallyLightMaterial (LightMapGen.cpp 236) keeps a *nolmuse material that is vertex radiosity,
		// and it then casts (Zombie's junk cubes, 12/02)...
		public static bool NoBlockFlags( uint n ) { return (n & 0x40) != 0 || ((n & 0x20) != 0 && (n & 0x80) == 0); }

		// The scene's occluders (LmScene groups) a source world has not blocking: *nolmblock / *nolmuse world materials
		// (NoBlockFlags, matched by their triangles' centres, a group whose triangles mostly match) and *nolmuse objects (by mesh
		// and position)...
		public static HashSet<int> SourceOff( LmScene S, XbWorld w, ApeFile f ) {
			HashSet<int> Off = new HashSet<int>();
			List<XbShapeInit> Placed = w.Shapes.Where( s => s.Type == XbWorld.SHAPE_MESH && !string.IsNullOrEmpty( s.MeshName ) && (s.MeshInstFlags & 0x8) != 0 ).ToList();
			HashSet<string> Cent = new HashSet<string>();
			Func<double, double, double, string> Key = ( x, y, z ) => string.Format( IC, "{0:F1},{1:F1},{2:F1}", x, y, z );
			foreach( ApeSegment sg in f.Segments ) foreach( ApeMaterial m in sg.Materials ) {
				if( !NoBlockFlags( m.Flags | m.Commands.Flags ) ) continue;
				for( int k = (int)m.FirstIndex; k + 2 < m.FirstIndex + m.NumIndices; k += 3 ) {
					ApeVert a = sg.Verts[(int)sg.Indices[k]], b = sg.Verts[(int)sg.Indices[k + 1]], c = sg.Verts[(int)sg.Indices[k + 2]];
					Cent.Add( Key( (a.Pos.X + b.Pos.X + c.Pos.X) / 3, (a.Pos.Y + b.Pos.Y + c.Pos.Y) / 3, (a.Pos.Z + b.Pos.Z + c.Pos.Z) / 3 ) );
				}
			}
			var Hits = new Dictionary<int, int[]>();
			for( int t = 0; t < S.Bvh.Count; t++ ) {
				int g = S.Bvh.Grp[t];
				if( S.GroupWorld[g].Item1 < 0 ) continue;
				int[] h; if( !Hits.TryGetValue( g, out h ) ) Hits[g] = h = new int[2];
				h[1]++;
				float[] T = S.Bvh.T;
				if( Cent.Contains( Key( (T[t * 9] + T[t * 9 + 3] + T[t * 9 + 6]) / 3.0, (T[t * 9 + 1] + T[t * 9 + 4] + T[t * 9 + 7]) / 3.0, (T[t * 9 + 2] + T[t * 9 + 5] + T[t * 9 + 8]) / 3.0 ) ) ) h[0]++;
			}
			foreach( var kv in Hits ) if( kv.Value[0] * 2 > kv.Value[1] ) Off.Add( kv.Key );
			// (and by texture: one the source puts only on such materials takes every world material that uses it, as
			// pasm's clipping at volume boundaries moves triangle centres: Corrosion's scorch decals in volume 1)
			HashSet<string> OnlyOff = new HashSet<string>( StringComparer.OrdinalIgnoreCase ), Elsewhere = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
			foreach( ApeSegment sg in f.Segments ) foreach( ApeMaterial m in sg.Materials ) {
				string sTex = m.Layers.Count > 0 ? m.Layers[0].Texnames[ApeLayer.TEXTURE_DIFFUSE] : null;
				if( string.IsNullOrEmpty( sTex ) ) continue;
				if( NoBlockFlags( m.Flags | m.Commands.Flags ) ) OnlyOff.Add( sTex ); else Elsewhere.Add( sTex );
			}
			OnlyOff.ExceptWith( Elsewhere );
			for( int k = 0; k < S.GroupWorld.Count; k++ ) {
				var gw = S.GroupWorld[k];
				if( gw.Item1 < 0 ) continue;
				XbTexRef L0 = w.Meshes[gw.Item1].Materials[gw.Item2].Layers[0];
				if( L0 != null && OnlyOff.Contains( L0.Name ) ) Off.Add( k );
			}
			for( int k = 0; k < S.GroupWorld.Count; k++ ) {
				if( S.GroupWorld[k].Item1 >= 0 ) continue;
				XbShapeInit p = Placed[S.GroupWorld[k].Item2];
				if( f.Objects.Any( o => (o.Flags & 0x8000) != 0 && string.Equals( o.Name, p.MeshName, StringComparison.OrdinalIgnoreCase ) &&
					Math.Abs( o.Orientation.Pos.X - p.Mtx.Pos.X ) + Math.Abs( o.Orientation.Pos.Y - p.Mtx.Pos.Y ) + Math.Abs( o.Orientation.Pos.Z - p.Mtx.Pos.Z ) < 0.1 ) ) Off.Add( k );
			}
			return Off;
		}

		// A source .wld's bake lights, ambient floor and sky (from its .aid)...
		public static void SourceLights( string sWld, out List<LmLight> Lights, out int[] Floor, out double[] SkyH, out double[] SkyZ ) {
			ApeFile f = ApeFile.Read( File.ReadAllBytes( sWld ) );
			Lights = f.Lights.Where( l => (l.Flags & 0x20) != 0 && (l.Flags & 0x2) == 0 && l.Type != 3 ).Select( LmLight.FromApe ).ToList();
			Floor = LmLight.AmbientFloor( f.Lights );
			var Sky = LightModelCmd.ReadSky( Path.ChangeExtension( sWld, ".aid" ) );
			SkyH = Sky != null ? Sky.Item1 : null; SkyZ = Sky != null ? Sky.Item2 : null;
			if( Sky != null && Sky.Item3 != 1.0 ) { for( int c = 0; c < 3; c++ ) { SkyH[c] *= Sky.Item3; SkyZ[c] *= Sky.Item3; } }
		}

		// An lmfit -out file: "# ... floor r/g/b; sky h r/g/b z r/g/b" then a light a line...
		public static void FitLights( string sFile, out List<LmLight> Lights, out int[] Floor, out double[] SkyH, out double[] SkyZ ) {
			Lights = new List<LmLight>(); Floor = new int[3]; SkyH = null; SkyZ = null;
			foreach( string sLine in File.ReadAllLines( sFile ) ) {
				string[] a = sLine.Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries );
				if( sLine.StartsWith( "#" ) ) {
					int i = Array.IndexOf( a, "floor" );
					if( i > 0 ) Floor = a[i + 1].TrimEnd( ';' ).Split( '/' ).Select( int.Parse ).ToArray();
					i = Array.IndexOf( a, "h" );
					if( i > 0 ) {
						SkyH = a[i + 1].Split( '/' ).Select( x => double.Parse( x, IC ) ).ToArray();
						SkyZ = a[i + 3].Split( '/' ).Select( x => double.Parse( x, IC ) ).ToArray();
						if( SkyH.Concat( SkyZ ).Max() <= 0.004 ) { SkyH = SkyZ = null; }
					}
					continue;
				}
				// name type x y z dx dy dz r rgb i
				ApeLight l = new ApeLight();
				l.Name = a[0]; l.Type = uint.Parse( a[1] );
				l.Sphere.Pos = new Vec3( float.Parse( a[2], IC ), float.Parse( a[3], IC ), float.Parse( a[4], IC ) );
				l.Dir = new Vec3( float.Parse( a[5], IC ), float.Parse( a[6], IC ), float.Parse( a[7], IC ) );
				l.Sphere.Radius = float.Parse( a[8], IC );
				l.Color = new Vec3( float.Parse( a[9], IC ), float.Parse( a[10], IC ), float.Parse( a[11], IC ) );
				l.Intensity = float.Parse( a[12], IC );
				l.Flags = 0x30;
				Lights.Add( LmLight.FromApe( l ) );
			}
		}

		public static int Run( string[] asArgs ) {
			string sWorld = asArgs[2];
			Func<string, string> Opt = k => { int i = Array.IndexOf( asArgs, k ); return i > 0 && i + 1 < asArgs.Length ? asArgs[i + 1] : null; };
			int nSamples = Opt( "-samples" ) != null ? int.Parse( Opt( "-samples" ) ) : 300000;
			int nTop = Opt( "-top" ) != null ? int.Parse( Opt( "-top" ) ) : 40;
			string sRef = Opt( "-ref" ), sFit = Opt( "-lights" );
			using( Mst Master = new Mst( asArgs[1] ) ) {
				MstEntry e = Master.Entries.FirstOrDefault( x => x.Ext == "wld" && string.Equals( x.Base, sWorld, StringComparison.OrdinalIgnoreCase ) );
				XbWorld w = XbWorld.Read( Master.Read( e ) );
				List<XbShapeInit> Placed = w.Shapes.Where( s => s.Type == XbWorld.SHAPE_MESH && !string.IsNullOrEmpty( s.MeshName ) && (s.MeshInstFlags & 0x8) != 0 ).ToList();
				LmScene S = LmScene.Build( Master, w, Placed.Select( s => Tuple.Create( LmScene.CasterName( s ), s.Mtx ) ), nSamples );
				List<LmLight> Lights; int[] Floor; double[] SkyH, SkyZ;
				if( sFit != null ) {
					FitLights( sFit, out Lights, out Floor, out SkyH, out SkyZ );
					Lights.AddRange( w.Lights.Concat( w.Meshes.SelectMany( m => m.Lights ) ).Where( x => (x.Flags & 0x200) != 0 ).Select( x => LmLight.FromApe( Decompile.Light( x, "" ) ) ).Where( l => l.Type != 3 ) );
				} else {
					SourceLights( sRef, out Lights, out Floor, out SkyH, out SkyZ );
				}
				Console.WriteLine( "{0}: {1} samples, {2} groups, {3} lights{4}", sWorld, S.Samples.Count, S.GroupNames.Count, Lights.Count, SkyH != null ? " + sky" : "" );
				DateTime t0 = DateTime.Now;
				var R = Score( S, Lights, SkyH, SkyZ, Floor );
				Console.WriteLine( "  scored in {0:0.0} s; {1} occluders shade texels alone", (DateTime.Now - t0).TotalSeconds, R.Count );

				// The answers, from the source: *nolmblock / *nolmuse world materials (by their triangles' centres) and
				// *nolmuse objects (by mesh and position)...
				HashSet<int> TrueGroups = new HashSet<int>();
				if( sRef != null ) {
					TrueGroups = SourceOff( S, w, ApeFile.Read( File.ReadAllBytes( sRef ) ) );
					Console.WriteLine( "  source: {0} occluders don't block ({1} world materials, {2} objects); {3} of them shade texels alone here", TrueGroups.Count,
						TrueGroups.Count( g => S.GroupWorld[g].Item1 >= 0 ), TrueGroups.Count( g => S.GroupWorld[g].Item1 < 0 ), TrueGroups.Count( g => R.ContainsKey( g ) ) );
				}
				// Ranked by the error they'd take off unblocked...
				var Ranked = R.Values.OrderByDescending( b => b.Gain ).ToList();
				Console.WriteLine( "  occluder                          texels   light  blocking   clear   share  answer" );
				foreach( LmBlockScore B in Ranked.Take( nTop ) ) {
					Console.WriteLine( string.Format( IC, "  {0,-32} {1,6} {2,7:0.0} {3,9:0} {4,7:0} {5,6:0.00}  {6}", S.GroupNames[B.Group].Length > 32 ? S.GroupNames[B.Group].Substring( 0, 32 ) : S.GroupNames[B.Group],
						B.Texels, B.Light / B.Texels, B.Blocking / B.Texels, B.Clear / B.Texels, B.Blocking > 0 ? B.Gain / B.Blocking : 0, sRef == null ? "" : TrueGroups.Contains( B.Group ) ? "no-block" : "" ) );
				}
				if( sRef != null ) {
					// How well "fits better clear by a share s" separates them...
					foreach( double fShare in new[] { 0.2, 0.4, 0.6 } ) {
						var Pick = R.Values.Where( b => b.Texels >= 8 && b.Blocking > 0 && b.Gain / b.Blocking >= fShare ).Select( b => b.Group ).ToList();
						int nRight = Pick.Count( g => TrueGroups.Contains( g ) );
						Console.WriteLine( string.Format( IC, "  clear fits >= {0:0.0} better: {1} picked, {2} right; {3} of {4} answers that shade alone found", fShare, Pick.Count, nRight, nRight, TrueGroups.Count( g => R.ContainsKey( g ) && R[g].Texels >= 8 ) ) );
					}
				}
			}
			return 0;
		}
	}
}

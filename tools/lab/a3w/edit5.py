p='core/KindOrder.cs';s=open(p,encoding='utf-8').read()
i=s.index("		// What pasm will make of a source's materials, against")
s=s[:i]+'''		static string _Full( ApeMaterial m ) { return LmData._KindKey( m ) + m.LODIndex + "|" + string.Join( "|", m.Layers.Take( (int)m.LayersUsed ).Select( l => (l.Texnames[Decompile.LIGHTMAP_SLOT] ?? "").ToLowerInvariant() ) ); }

		// Each segment's materials in the order pasm walks them in its volume (one segment a volume)...
		public static Dictionary<ApeSegment, List<ApeMaterial>> KongOrder( ApeFile f ) {
			var First = new Dictionary<string, int>(); var Out = new Dictionary<ApeSegment, List<ApeMaterial>>();
			foreach( ApeSegment sg in f.Segments ) foreach( ApeMaterial m in sg.Materials ) { string k = _Full( m ); if( !First.ContainsKey( k ) ) First[k] = First.Count; }
			foreach( ApeSegment sg in f.Segments ) { var Seq = new List<ApeMaterial>(); foreach( ApeMaterial m in sg.Materials.OrderBy( x => First[_Full( x )] ) ) _Link( Seq, m ); Out[sg] = Seq; }
			return Out;
		}

'''+s[i:]
a=s.index("			Func<ApeMaterial, string> Full = m =>");b=s.index("\n",a)
s=s[:a]+"			Func<ApeMaterial, string> Full = _Full;"+s[b:]
open(p,'w',encoding='utf-8').write(s)
p='lmtools/LightPack.cs';s=open(p,encoding='utf-8-sig').read()
s=s.replace("			public bool Back;\n","			public bool Back, Unlit;				// (Unlit: in pasm's lighting without a lightmap: it takes neighbours' edges, no chart)\n",1)
s=s.replace('''			foreach( var x in Segs ) {
				ApeSegment Seg = x.s;
				for( int m = 0; m < Seg.Materials.Count; m++ ) {
					ApeMaterial Mtl = Seg.Materials[m];
					if( Mtl.Layers.Count == 0 || string.IsNullOrEmpty( Mtl.Layers[0].Texnames[Decompile.LIGHTMAP_SLOT] ) ) continue;
''','''			var Kong = s_bLitOnly ? null : KindOrder.KongOrder( f );
			foreach( var x in Segs ) {
				ApeSegment Seg = x.s;
				foreach( ApeMaterial Mtl in Kong == null ? Seg.Materials : Kong[Seg] ) {
					int m = Seg.Materials.IndexOf( Mtl );
					// (LMG_StaticallyLightMaterial and AddVolumeKongMesh: vertex-lit materials and those that take no lightmap are in the
					// triangle list too, in the volume's material order, and linked)...
					uint nFlags = Mtl.Flags | Mtl.Commands.Flags;
					bool bUnlit = false;
					if( Kong == null ) { if( Mtl.Layers.Count == 0 || string.IsNullOrEmpty( Mtl.Layers[0].Texnames[Decompile.LIGHTMAP_SLOT] ) ) continue; }
					else {
						if( ((nFlags & 0x20) != 0 && (nFlags & 0x80) == 0) || (nFlags & 1) != 0 || Mtl.Commands.ShaderNum == 18 || Mtl.Commands.ShaderNum == 31 ) continue;
						bUnlit = (nFlags & 0x84) != 0;
					}
''')
s=s.replace("Mtl = m, Index = (int)(i / 3) };","Mtl = m, Index = (int)(i / 3), Unlit = bUnlit };").replace("Index = a.Index, Back = true };","Index = a.Index, Back = true, Unlit = bUnlit };")
s=s.replace("		// The world's lightmapped triangles in pasm's order...\n","		public static bool s_bLitOnly = false;		// (-litonly: the lightmapped triangles alone, in the source's order, as before 12/23)\n		// The world's statically lit triangles in pasm's order...\n",1)
s=s.replace("if( T[i].Vol != nVol || Taken[i] ) continue;","if( T[i].Vol != nVol || Taken[i] || T[i].Unlit ) continue;").replace("if( j < 0 || Taken[j] || T[j].Vol != nVol ) continue;","if( j < 0 || Taken[j] || T[j].Unlit || T[j].Vol != nVol ) continue;")
s=s.replace("			foreach( Tri t in T ) {\n				double ax","			foreach( Tri t in T ) {\n				if( t.Unlit ) continue;\n				double ax",1)
s=s.replace("			List<Tri> T = Triangles( ApeFile.Read","			s_bLitOnly = Opt( \"-litonly\" ) > 0;\n			List<Tri> T = Triangles( ApeFile.Read",1)
s=s.replace("new HashSet<string>( T.Select( t => {","new HashSet<string>( T.Where( t => !t.Unlit ).Select( t => {",1)
open(p,'w',encoding='utf-8').write(s)

p='core/XbWorld.cs';s=open(p,encoding='utf-8-sig').read()
s=s.replace("				v.ID = Bin.U16( a, n );\n","				v.ID = Bin.U16( a, n );\n				v.Key = Bin.U32( a, n + 4 );\n",1)
i=s.index("class XbVisVolume");j=s.index("{",i)
s=s[:j+1]+"\n		public uint Key;		// (CFWorldKey: pasm's count of the source triangles, over everything compiled in that run, when one last touched the volume)"+s[j+1:]
open(p,'w',encoding='utf-8').write(s)
p='core/KindOrder.cs';s=open(p,encoding='utf-8').read()
s=s.replace('''			int nVols = 0, nGood = 0,''','''			// (the volumes' keys: the clipper counts each source triangle, kind after kind, and a volume keeps the count of the last one whose
			// sphere touched it, so of two volumes the one with the later last kind has the higher key)
			var LastKind = new List<Tuple<uint, int>>();
			int nVols = 0, nGood = 0,''')
s=s.replace('''				nVols++;
				bool bGood''','''				XbVisVolume Vis = w.Volumes.FirstOrDefault( x => x.WorldGeo == g.Key );
				if( Vis != null && Seq.Count > 0 ) LastKind.Add( Tuple.Create( Vis.Key, World.IndexOf( Seq[Seq.Count - 1] ) ) );
				nVols++;
				bool bGood''')
s=s.replace('''			return string.Format( "{0} kinds; materials as retail's in {1} of {2} volumes; {3} of {4} automatic layer IDs", Made.Count, nGood, nVols, nIdGood, nIds );''','''			int nPairs = 0, nAgree = 0;
			for( int i = 0; i < LastKind.Count; i++ ) for( int j = 0; j < i; j++ ) {
				if( LastKind[i].Item1 == LastKind[j].Item1 || LastKind[i].Item2 == LastKind[j].Item2 ) continue;
				nPairs++;
				if( LastKind[i].Item1 > LastKind[j].Item1 == LastKind[i].Item2 > LastKind[j].Item2 ) nAgree++;
			}
			return string.Format( "{0} kinds; materials as retail's in {1} of {2} volumes; {3} of {4} automatic layer IDs; volume keys agree in {5} of {6} pairs", Made.Count, nGood, nVols, nIdGood, nIds, nAgree, nPairs );''')
open(p,'w',encoding='utf-8').write(s)

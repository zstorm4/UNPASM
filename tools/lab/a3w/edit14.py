S='D:/unpasm-source/Output/meshwork/a3w/src/src/'
def ed(p,prs):
	b=open(S+p,'rb').read();cr=b.count(b'\r\n')>b.count(b'\n')/2
	b=b.replace(b'\r\n',b'\n')
	for a,c in prs:
		a=a.encode();c=c.encode();assert b.count(a)==1,(p,b.count(a),a[:60]);b=b.replace(a,c)
	if cr:b=b.replace(b'\n',b'\r\n')
	open(S+p,'wb').write(b)
ed('core/Recovery.cs',[('		public bool U1Tag;\n','''		public bool U1Tag;
		// ("#! kinds" / "#! kinds direct": the materials merged world-wide in the one order the compiled volumes agree on, and with
		// direct the lists pasm does not strip put in their compiled order: KindOrder.Step; opt-in, the last edit made)...
		public bool Kinds, KindsDirect;
'''),('			R.U1Tag = asLines.Any( x => x.Trim() == "#! u1tag" );\n','''			R.U1Tag = asLines.Any( x => x.Trim() == "#! u1tag" );
			R.KindsDirect = asLines.Any( x => x.Trim() == "#! kinds direct" );
			R.Kinds = R.KindsDirect || asLines.Any( x => x.Trim() == "#! kinds" );
''')])
step='''						// (and, only where the data file says so ("#! kinds" [direct]), the materials as pasm's one kong segment had them,
						// last of all: KindOrder.cs.  The budget stays the one of the source before it: the same triangles in another order)...
						if( %s ) {
							if( fMetricBefore < 0 ) { int nTrisKinds; fMetricBefore = LmData.SourceAreaMetric( r.Ape, out nTrisKinds ); }
							foreach( string sKinds in KindOrder.Step( r.Ape, w, %s ) ) r.Warnings.Insert( 0, sKinds );
						}
						File.WriteAllBytes( Path.Combine( sWldDir, sWorld + ".wld" ), r.Ape.Write() );
'''
wr='						File.WriteAllBytes( Path.Combine( sWldDir, sWorld + ".wld" ), r.Ape.Write() );\n'
ed('unpasm/Worlds.cs',[(wr,step%('Rec != null && Rec.Kinds','Rec.KindsDirect')),('if( Rec != null && Rec.U1Tag ) {','if( Rec != null && Rec.U1Tag && !Rec.Kinds ) {')])
ed('lmtools/Program.cs',[(wr,step%('bKinds || bKindsDirect || (Rec != null && Rec.Kinds)','bKindsDirect || (Rec != null && Rec.KindsDirect)')),
 ('if( Rec != null && Rec.U1Tag && Environment','if( Rec != null && Rec.U1Tag && !(bKinds || bKindsDirect || Rec.Kinds) && Environment'),
 ('			bool bRefit = Wanted.Remove( "--refit" );\n','''			bool bRefit = Wanted.Remove( "--refit" );
			// (--kinds, --kindsdirect: every world as its data file's "#! kinds" / "#! kinds direct" would have it)
			bool bKinds = Wanted.Remove( "--kinds" ), bKindsDirect = Wanted.Remove( "--kindsdirect" );
''')])
s=open(S+'core/KindOrder.cs').read();i=s.index('		static readonly HashSet<int> s_Translucent')
s=s[:i]+'''		// The data file's "#! kinds" [direct]...
		public static List<string> Step( ApeFile f, XbWorld w, bool bDirect ) {
			var Out = new List<string>();
			if( bDirect ) Out.Add( Direct( f, w ) );
			Out.Add( Apply( f, w ) );
			return Out;
		}

'''+s[i:]
open(S+'core/KindOrder.cs','w',newline='\n').write(s)

exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
ed('lmtools/JointOrder.cs',[
("		static void _MergeAll(",open('../../work/tie_part.cs',encoding='utf-8').read()+"		static void _MergeAll("),
("				foreach( Mat m in Ms ) { m.Write(); Y.Mats++;","				AllMs.AddRange( Ms );\n				foreach( Mat m in Ms ) { if( !bTie ) m.Write(); Y.Mats++;"),
("				if( bSay ) Lk.Check( nVol, x.F );","				if( bSay && !bTie ) Lk.Check( nVol, x.F );"),
("			if( sOut != null ) File.WriteAllBytes(","			if( bTie ) {\n				_Tie( x, AllMs, All, Lk, s_sParents, s_nTie, sWorld, bSay ); foreach( Mat m in AllMs ) m.Write();\n				// (the lists' orders kept for the next time)\n				foreach( LJ a in All.Where( a => a.Strip && a.Right ) ) Have[a.Key] = _Line( a ).Split( new[] { ' ' }, 4 )[3];\n				File.WriteAllLines( sStore, Have.OrderBy( h => h.Key, StringComparer.Ordinal ).Select( h => \"#! listorder \" + h.Key + \" \" + h.Value ) );\n			}\n			if( sOut != null ) File.WriteAllBytes("),
("			int[][] E = LightPack.Neighbours( x.T ); Links Lk","			var AllMs = new List<Mat>(); bool bTie = s_nTie > 0 && s_sParents != null && sOut != null && nOnlyVol < 0;\n			int[][] E = LightPack.Neighbours( x.T ); Links Lk"),
("		static string s_sParents;","		static string s_sParents; static long s_nTie;"),
('				if( Opt( "-kin" ) > 0 )','				if( Opt( "-tie" ) > 0 ) s_nTie = long.Parse( asArgs[Opt( "-tie" ) + 1] );\n				if( Opt( "-kin" ) > 0 )'),
])

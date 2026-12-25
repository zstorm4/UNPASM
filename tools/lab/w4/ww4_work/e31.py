exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
ed('lmtools/JointOrder.cs',[
("		static void _MergeAll(",open('../../work/whole_part.cs',encoding='utf-8').read()+"		static void _MergeAll("),
('				if( Opt( "-world" ) > 0 ) {','				if( Opt( "-whole" ) > 0 ) { int nC; ApeFile Wh = _MakeWhole( x, asArgs[Opt( "-whole" ) + 1], sWorld, bAll, out nC ); string sO = asArgs[Opt( "-whole" ) + 2]; Directory.CreateDirectory( sO ); File.WriteAllBytes( Path.Combine( sO, sWorld + ".wld" ), Wh.Write() ); File.Copy( Path.ChangeExtension( sFile, ".aid" ), Path.Combine( sO, sWorld + ".aid" ), true ); return 0; }\n				if( Opt( "-world" ) > 0 ) {'),
])

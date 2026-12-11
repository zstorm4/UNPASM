/*
    Small core library (amxcore.c). Same notation as MAScriptTypes.inc.
*/

#if defined _core_included
	#endinput
#endif
#define _core_included

native heapspace();

native funcidx(sFuncName[]);

native numargs();
native getarg(nArg, nIndex = 0);
native setarg(nArg, nIndex = 0, nValue);

native strlen(sString[]);
native strpack(sDest[], sSource[]);
native strunpack(sDest[], sSource[]);

native tolower(nChar);
native toupper(nChar);
native swapchars(nValue);

native random(nMax);

native min(nValue1, nValue2);
native max(nValue1, nValue2);
native clamp(nValue, nMin = cellmin, nMax = cellmax);

native getproperty(nId = 0, sName[] = "", nValue = cellmin, sValue[] = "");
native setproperty(nId = 0, sName[] = "", nValue = cellmin, sValue[] = "");
native deleteproperty(nId = 0, sName[] = "", nValue = cellmin);
native existproperty(nId = 0, sName[] = "", nValue = cellmin);

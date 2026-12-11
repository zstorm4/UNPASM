/*
    Fang engine types: floats, vectors, resources and motion objects.
    Same notation as MAScriptTypes.inc. Event natives live in events.inc.
*/

#if defined _fangscripttypes_included
	#endinput
#endif
#define _fangscripttypes_included

//═══════════════════════════════════════════════════════════════ Resources

native MeshRes_Load(szApeName[]);
native AudioRes_Load(szAudioName[]);

native AnimRes_Load(sAnimName[]);
native AnimInst_Acquire();
native AnimInst_Init(hAnimInst, hAnim);
native AnimInst_Release(hAnimInst);
// Returns f32 (0.0 - 1.0)
native AnimInst_GetUnitPos(hAnimInst);

//═══════════════════════════════════════════════════════════════ Floats

// Every f32 must be made with one of these two, a plain number is not a float
native f32_SetFromInt(nValue);
native f32_SetFromString(sValue[]);
native f32_DevPrint(fValue);

// Return the result.
native f32_Sum(fA, fB);
native f32_Difference(fA, fB);
native f32_Product(fA, fB);
native f32_Quotient(fA, fB);
native f32_Sqrt(fValue);
native f32_Recip(fValue);
native f32_RecipSqrt(fValue);
native f32_IsGreater(fA, fB);
native f32_IsGreaterEq(fA, fB);
native f32_IsLess(fA, fB);
native f32_IsLessEq(fA, fB);

native s32_RandomRange(nMin, nMax);

//═══════════════════════════════════════════════════════════════ World Mesh
// Not registered by the engine: their table is commented out in FScriptTypes.cpp, so a call crashes the game

native FWM_Acquire();
native FWM_Release(hWorldMesh);
native FWM_IsValid(hWorldMesh);
native FWM_AddToWorld(hWorldMesh);
native FWM_RemoveFromWorld(hWorldMesh);
// @param hMesh From MeshRes_Load
native FWM_Init(hWorldMesh, hMesh);

//═══════════════════════════════════════════════════════════════ Vectors

// 25 per level
native FVec3_GetFromPool();
native FVec3_DevPrint(vecPos);
native FVec3_SetFromF32(vecPos, fX, fY, fZ);
native FVec3_SetNull(vecPos);
// @bug Engine reads sX for all three axes
native FVec3_SetFromString(vecPos, sX[], sY[], sZ[]);

//═══════════════════════════════════════════════════════════════ Motion Objects

native FV3Constant_Acquire();
native FV3Constant_Release(vecPos);
// Engine parameter check expects 0, but all three are read
native FV3Constant_Init(vecPos, vecValue, bAutoStart);

native FV3Linear_Acquire();
native FV3Linear_Release(vecPos);
native FV3Linear_Init(vecPos, vecStart, vecEnd, fTotalTime, bAutoStart);

// @param fOmegaY Spin speed around the Y axis
native FQuatTwirlY_Acquire();
native FQuatTwirlY_Release(qRot);
native FQuatTwirlY_Init(qRot, fOmegaY, bAutoStart);

native FQuatObj_Start(qRot);
native FQuatObj_Pause(qRot);
native FQuatObj_End(qRot);
native FQuatObj_Reset(qRot);

//═══════════════════════════════════════════════════════════════ Obsolete
// Not registered by the engine (a script that calls one crashes the game there) or registered but do nothing

//native f32_Add(...);                 // Use f32_Sum
//native f32_Subtract(...);            // Use f32_Difference
//native f32_Multiply(...);            // Use f32_Product
//native f32_Divide(...);              // Use f32_Quotient
//native AnimInst_Advance(...);
//native FQuatObj_IsDone(...);
//native FQuatObj_SetTimePos(...);
//native FWM_Find(...);                // Not registered (commented out, as all FWM_*)
//native FVec3_MulF32(...);            // Registered but does nothing
//native FVec3_Dot(...);               // Registered but does nothing
//native FVec3_Cross(...);             // Registered but does nothing
//native FVec3_Sum(...);               // Registered but does nothing
//native FVec3_Diff(...);              // Registered but does nothing
//native FVec3_Mag(...);               // Registered but does nothing
//native FVec3_Mag2(...);              // Registered but does nothing
//native FVec3_Unitize(...);           // Registered but does nothing

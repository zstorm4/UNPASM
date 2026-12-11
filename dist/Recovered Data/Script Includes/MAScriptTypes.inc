/*
	// For the time being we will not assign tags https://github.com/compuphase/pawn/blob/master/doc/Pawn_Language_Guide.pdf pg.65
    These .inc files follow Hungarian Notation as seen here https://www.cse.iitk.ac.in/users/dsrkg/cs245/html/Guide.htm
    String     Prefix: s Suffix: []   // Suffix required because strings are arrays of chars
    Boolean    Prefix: b
    Integer    Prefix: n
    Float      Prefix: f              // Always an f32 made with f32_SetFromString / f32_SetFromInt
    For FANG specific data types, we will use these
    Entity     Prefix: h              // Yes this is also handle in Hungarian Notation
    FVec3      Prefix: vec            // FVec3_GetFromPool (static point) or FVec3Obj (moving path)
    FQuatObj   Prefix: q
    CFMtx43A   Prefix: mtx
    MeshEntity Prefix: hme
    MeshActor  Prefix: hma
    BTI        Prefix: hbti
    BTR        Prefix: hbtr
    AnimInst   Prefix: hai
    AudioRes   Prefix: har
    Audio      Prefix: haud
    Particle   Prefix: hp
    Bot        Prefix: hbot
    BotActor   Prefix: hact
    Door       Prefix: hd

    Parameter counts match the engine (MAScriptTypes.cpp). Parameters with a default
    ( = value ) can be left off when calling.
*/

#if defined _mascripttypes_included
	#endinput
#endif
#define _mascripttypes_included

//═══════════════════════════════════════════════════════════════ Constants

// Bot_GotoE / Bot_GotoEO / Bot_GoalGotoPos  nReact
const DISABLE_AI_REACTIONS     = 0;
const ENABLE_AI_REACTIONS      = 1;
const ENABLE_ATTACK_ON_THE_WAY = 2;

// bEventWhenDone  (sends an "ai" event when the bot arrives)
const DONT_TRIGGER = 0;
const DO_TRIGGER   = 1;

// "ai" event  nEventData1
const EVENTDATA1_GOAL_COMPLETE = 0;
const EVENTDATA1_NO_ATTACKERS  = 1;
const EVENTDATA1_ATTACK_INIT   = 2;

// "tripwire" event  nEventData1
const TRIPWIRE_ENTER  = 0;
const TRIPWIRE_EXIT   = 1;
const TRIPWIRE_INSIDE = 2;

// Bot perceptors  nPerceptor
const AI_PERCEPTOR_EYES  = 0;
const AI_PERCEPTOR_EARS  = 1;
const AI_PERCEPTOR_TOUCH = 2;
const AI_PERCEPTOR_RADIO = 3;

// Bot_SetBuddyCtrl  nCtrl
const AI_BUDDY_NEVER    = 0;
const AI_BUDDY_AUTO     = 1;
const AI_BUDDY_ONACTION = 2;

// HUD_RadioStartBank / HUD_RadioStartStrm  nSpeaker
const RADIO_ALLOY   = 0;
const RADIO_SHHH    = 1;
const RADIO_KRUNK   = 2;
const RADIO_GOFF    = 3;
const RADIO_EXAVOLT = 4;

//═══════════════════════════════════════════════════════════════ Entity

native E_Find(sEntityName[]);
native E_FindInWorld(sEntityName[]);
native E_FindOutWorld(sEntityName[]);
native E_AddToWorld(hEntity);
native E_RemoveFromWorld(hEntity);

native E_IsValid(hEntity);
native E_IsNamed(hEntity, sEntityName[]);
native E_IsInWorld(hEntity);

native E_IsBot(hEntity);
native E_IsDoor(hEntity);
native E_IsMesh(hEntity);
native E_IsSwitch(hEntity);
// True if this entity can set off tripwires
native E_IsTripwire(hEntity);

native E_IsTargetable(hEntity);
native E_IsHittable(hEntity);
native E_IsActionable(hEntity);

native E_EnableTripwire(hEntity, bIsEnabled);

// Copies the entity's position into vecPos (from FVec3_GetFromPool)
native E_GetPos(hEntity, vecPos);
// Returns a whole number, or -1 if either entity is not in the world
native E_DistanceBetween(hEntityA, hEntityB);
native E_SnapToE(hEntityHunter, hEntityTarget);

// @param fHealth (0.0 - 1.0)
native E_SetNormHealth(hEntity, fHealth);
// Returns f32 (0.0 - 1.0)
native E_GetNormHealth(hEntity);
native E_SetExplodArmor(hEntity, fUnitArmor);
native E_SetFlameArmor(hEntity, fUnitArmor);
native E_SetBulletArmor(hEntity, fUnitArmor);
native E_SetTargetable(hEntity, bIsTargetable);
native E_TouchOfDeath(hEntity, bSpawnGoodies);
native E_SetDamageable(hEntity, bIsDamagable);
native E_IsDamageable(hEntity);
// @param fBlastIntensity (Default 1) >1 bigger explosion
native E_Blast(hEntity, fBlastIntensity);

//═══════════════════════════════════════════════════════════════ Bot

native Bot_Find(sBotName[]);

native Bot_IsValid(hBot);
native Bot_AddToWorld(hBot);
// Can be used to force eject Glitch from a bot regardless of how it was possessed
native Bot_RemoveFromWorld(hBot);
native Bot_IsDeadOrDying(hBot);
native Bot_IsDead(hBot);
native Bot_IsRecruited(hBot);
native Bot_IsPosessed(hBot);
native Bot_SetCritical(hBot, bIsCritical);

// @param nLookAroundChance Range 0 - 100, likelyhood bot will look around
native Bot_JobWait(hBot, nLookAroundChance);
native Bot_JobWaitAndLook(hBot, hLookAtEntity, nLookAroundChance);
// @param nWanderRadius Whole number, NOT an f32
// @param nSpeedPctMin / nSpeedPctMax / nSociable / nCuriosity / nTakeBreakChance (0 - 100)
native Bot_JobWander(hBot, nWanderRadius, bStayInRoom, nSpeedPctMin, nSpeedPctMax, nSociable, nCuriosity, nTakeBreakChance);
// @param nPatrolSpeed (0 - 100) % of bot's max speed
// @param nDirection   (0 or 1) Clockwise or counterclockwise respectfully
native Bot_JobPatrol(hBot, sPathName[], nPatrolSpeed, nDirection);
// @param nSpeedPercent  (0 - 100) % of bot's max speed
// @param bEventWhenDone (DO_TRIGGER / DONT_TRIGGER) Uses event type "ai"
// @param nReact         (DISABLE_AI_REACTIONS, ENABLE_AI_REACTIONS, ENABLE_ATTACK_ON_THE_WAY)
native Bot_GoalGotoPos(hBot, vecDestination, nSpeedPercent, bEventWhenDone, nReact = DISABLE_AI_REACTIONS);
// @param hEntityLookAt    Entity to look at on the way, or 0 for none
// @param nWhenToStartLook (0 - 100) % of distance from starting to ending position to start looking at hEntityLookAt
native Bot_GotoE(hBot, hEntityDestination, bEventWhenDone, nSpeedPercent, hEntityLookAt, nWhenToStartLook, nReact = DISABLE_AI_REACTIONS);
// Same as Bot_GotoE, but the bot finishes facing the same way as hEntityDestination
native Bot_GotoEO(hBot, hEntityDestination, bEventWhenDone, nSpeedPercent, nWhenToStartLook, nReact = DISABLE_AI_REACTIONS);

// nUnused is accepted but ignored by the engine (no "ai" event is sent)
native Bot_Attack(hAttacker, hAttacked, nUnused = 0);
// @param nTrackPercent (0 - 100) how hard to keep tracking the target if it moves
// @param nTimeOut      (0 - 255) seconds before giving up, 0 = never
native Bot_FacePt(hBot, vecPos, nTrackPercent, nTimeOut, nUnused = 0);
native Bot_FaceE(hBot, hEntityLookAt, nTrackPercent, nTimeOut, nUnused = 0);
// @param nPlayerIndex 0 = Player 1
native Bot_FacePlayer(hBot, nPlayerIndex, nTimeOut, nUnused = 0);

// nPerceptorID (AI_PERCEPTOR_EYES, AI_PERCEPTOR_EARS, AI_PERCEPTOR_TOUCH, AI_PERCEPTOR_RADIO)
native Bot_TurnOnPercep(hBot, nPerceptorID);
native Bot_TurnOffPercep(hBot, nPerceptorID);
native Bot_UsePercep(hBot, nPerceptorID);
native Bot_IgnorePercep(hBot, nPerceptorID);
native Bot_IsPercepOn(hBot, nPerceptorID);
native Bot_IsPercepInUse(hBot, nPerceptorID);

// Pass 0 as hEntityLeader to stop following
native Bot_FollowLeader(hBotFollower, hEntityLeader, nUnused = 0);
native Bot_SetBaseSpeed(hBot, nSpeedPercent);
native Bot_ClrAttackSpecs(hBot, bResetCurrentAttack);
// @param nAlternateRuleSetOdds (0 - 100) % chance the alternate rule set is used
// @param nAttackSpeedMin / nAttackSpeedMax (0 - 100)
native Bot_SetAttackSpecs(hBot, nNormalRuleSet, nAlternateRuleSet, nAlternateRuleSetOdds, nAttackMaxDistFromOrigin, nStayPutDist, nAttackSpeedMin, nAttackSpeedMax, bResetCurrentAttack);

// @param nRadius Whole number, NOT an f32
native Bot_LoadTalk(sBTA[], nNumToAlloc, bDuckAudio, bForce2D, nRadius);
native Bot_Talk(hBot, sBTA[], hEntityLookAt, bStopFirst);

// UPR = Unarmed Player Rule
native Ai_EnableUnarmedPlayerRule() = Ai_EnableUPRule;
native Ai_DisableUnarmedPlayerRule() = Ai_DisableUPRule;
native Ai_IsUnarmedPlayerRuleEnabled() = Ai_IsUPREnabled;
// Returns -1 if hEntity is not valid
native Ai_CountEnemiesNear(hEntity, hNearbyEntity, fWithinDist);
native Ai_CountFriendsNear(hEntity, hNearbyEntity, fWithinDist);
native Bot_CanSeeBot(hBotSeeker, hBotSeeked);

// The engine warns when these are used, BotActor is the intended replacement
native Bot_LoadAnim(sMtxName[]);
native Bot_PlayAnim(hBot);
// Returns f32 (0.0 - 1.0) of the animation started with Bot_PlayAnim
native Bot_GetAnimPos();

native Bot_AttachAnim(hBot, hAnimInst, nAnimIdx);
native Bot_DetachAnim(hBot, nAnimIdx);
native Bot_MaskUBody(hBot, nAnimIdx, bDriveBonesInList);
native Bot_MaskLBody(hBot, nAnimIdx, bDriveBonesInList);

native Bot_TurnAround(hBot, bTurnAround);
native Bot_IsTurnedAround(hBot);
native Bot_SpotLightOn(hBot, bTurnOn);
native Bot_EnableSpotLight(hBot, bIsEnabled);

native Bot_ZomStartForming(hZombieBot);
native Bot_ZomFloatPieces(hZombieBot);
native Bot_ZomCollapse(hZombieBot);

native Bot_PossessExit(hBot, bCanBeExited);

// @param nCtrlParam (AI_BUDDY_NEVER, AI_BUDDY_AUTO, AI_BUDDY_ONACTION)
native Bot_SetBuddyCtrl(hBot, nCtrlParam);

// @Warning Will not work if a Recruiter grenade is not in the level or Glitch's inventory
native Bot_Recruit(hRecruiter, hRecruited);

//═══════════════════════════════════════════════════════════════ BotTalk

native BTI_AcquireBTI();
native BTI_ReleaseBTI(hBTI);
// @param sBotTalkName Filename of bottalk .csv file produced by BotTalkInator
native BTI_InitBTI(hBTI, hBot, sBotTalkName[]);
native BTI_PlayBTI(hBTI, hBot);
native BTI_IsBTIPlaying(hBTI);
native BTI_SetAudio2D(hBTI);
native BTI_SetAudioRadius(hBTI, fRadius);
native BTI_DuckAudWhenPlay(hBTI, bIsDuckAudio);

//═══════════════════════════════════════════════════════════════ Console

// Switch to turn a console entity On/Off. Console is On by default
native Console_Enable(hConsole, bIsEnabled);

//═══════════════════════════════════════════════════════════════ Player

// Same as E_Find("Player0") AKA Player 1, commonly used in Single Player
native Bot_GetPlayer();
native Bot_FreezePlayer();
native Bot_UnfreezePlayer();

native G_GiveToGlitch(sGoodieName[]);
native G_NotifyGoodieUsed(sGoodieName[]);
native G_IsInInventory(sGoodieName[]);

// Engine parameter check expects 0, but the flag is read
native BotBlink_AbortScope(bIsImmediate);
native BotGlitch_FallDown();

// NOT THE PLAYER but grouping in here b/c it's technically a Player Entity
native BotBlink_Acquire();
native BotBlink_Release(hBotGlitch);
native BotBlink_Init1(hBotGlitch, vecPos);

//═══════════════════════════════════════════════════════════════ Vehicle

native Vehicle_SetPath(hVehicle, hSpline);
native Vehicle_ClearPath(hVehicle);
// Puts the player controlling hBot into the driver seat
native Vehicle_SetPlayer(hVehicle, hBot);
native Vehicle_Driveable(hVehicle, bIsDrivable);
native Vehicle_PlayerDrive(hVehicle, bIsDrivable);
// Puts the player controlling hBot into the gunner seat
native Vehicle_PlayerGun(hVehicle, hBot);
native Vehicle_EjectDriver(hVehicle);
native Vehicle_EjectGunner(hVehicle);
// @bug Engine reads hVehicle as the flag, so bCanExit is always treated as true
native Vehicle_DriverExit(hVehicle, bCanExit);
native Vehicle_GunnerExit(hVehicle, bCanExit);
// @param nSpeedPercent (0 - 100) Percentage of max speed
native Vehicle_MaxSpeed(hVehicle, nSpeedPercent);
// Returns (0 - 100) Percentage of max speed
native Vehicle_GetSpeed(hVehicle);

//═══════════════════════════════════════════════════════════════ Doors / Lifts

native Door_Find(sDoorName[]);
native Door_IsValid(hDoor);
// @param nNewPos (0 or 1)
native Door_GotoPos(hDoor, nNewPos);
native Door_SnapToPos(hDoor, nNewPos);
// Returns f32 (0.0 - 1.0)
native Door_GetUnitPos(hDoor);
native Door_GetUnitPosMap(hDoor);
native Door_SetLock(hDoor, bIsLocked);

//═══════════════════════════════════════════════════════════════ Splines, Vectors & Quaternions

native FV3Points1_Init1(hPointPath, sPathName[], fTotalTime, bAutoStart);
native FV3Points2_Init1(hPointPath, sPathName[], fTotalTime, bAutoStart);

native FQuatSLERP_Init1(hQuatSLERP, hStartEntity, hEndEntity, fTotalTime, bAutoStart);

native SActor_Init(hSActor, sSplineName[], fTotalTime, hMeshEntity, bAutoStart);
native SActor_SetTimePos(hSActor, fTimePos);
// Returns f32
native SActor_GetTimePos(hSActor);
native SActor_Reset(hSActor, bAutoStart);
native SActor_Start(hSActor);
native SActor_Stop(hSActor);
native SActor_IsDone(hSActor);
// GSActor (General Spline Actor) specific functions
native GSActor_Acquire();
// HSActor (Horizontal Spline Actor) specific functions
native HSActor_Acquire();
// SSActor (Swinging Spline Actor) specific functions
native SSActor_Acquire();
// SOSActor (Static Orientation Spline Actor) specific functions
native SOSActor_Acquire();

//═══════════════════════════════════════════════════════════════ Timer

// ETimers send an "etimer" event when they run out, nEventData1 = hETimer. 10 per level
native Timer_AcquireETimer();
native Timer_ReleaseETimer(hETimer);
native Timer_SetETimer(hETimer, fTime);
native Timer_ShowIcon(hETimer);
native Timer_HideIcon(hETimer);	// The engine ignores it, but the Xbox scripts were compiled passing it (unpasm)

// A single shared countdown, check it with Timer_IsDone
native Timer_Set(fTime);
native Timer_IsDone();

//═══════════════════════════════════════════════════════════════ HUD

native HUD_StartCAMsg(hSFX);

// @param nSpeaker    (RADIO_ALLOY, RADIO_SHHH, RADIO_KRUNK, RADIO_GOFF, RADIO_EXAVOLT)
// @param fUnitVolume (0.0 - 1.0)
native HUD_RadioStartBank(hSFX, nSpeaker, fUnitVolume, bAbortWithCutScene);
native HUD_RadioStartStrm(sFileName[], nSpeaker, fUnitVolume, bAbortWithCutScene);
native HUD_RadioStop(bFadeOut);
native HUD_RadioIsPlaying();

native HUD_SetMissionText(nMissionTextIndex);
native HUD_GetMissionIndex();

//═══════════════════════════════════════════════════════════════ Music / SFX

// @param nVolume (0 - 100)
native Music_Play(sWvsName[]);
native Music_PlayEx(sWvsName[], nVolume, bFadeIn);
// These two are test functions, use Music_Play and Music_PlayEx instead
native Music_PlayDefault();
// Engine parameter check expects 1, but both values are read
native Music_PlayDefaultEx(nVolume, bFadeIn);
native Music_Stop();

native Audio_GetSFXHandle(sAudioName[]);
native Audio_SetAmbientSFX(hEntity, hSFX);
native Audio_GetAmbientSFX(hEntity);
native Audio_SetAmbientVol(hEntity, nVolume);
native Audio_GetAmbientVol(hEntity);
native Audio_SetAmbientRad(hEntity, fRadius);
// Returns f32
native Audio_GetAmbientRad(hEntity);
native Audio_PlayAmbient(hEntity);
native Audio_StopAmbient(hEntity);
native Audio_Play2DSound(hSFX, nVolume);
// nUnknown is passed straight to the sound system, purpose not known
native Audio_Play2DSoundEx(hSFX, nVolume, nUnknown);

native StreamingSfx_Play(sSongName[]);
native StreamingSfx_PlayEx(sSongName[], nVolume, bFadeIn);

native Speech_Play(sSongName[], nVolume, bLoops);
native Speech_Stop();

//═══════════════════════════════════════════════════════════════ Movies

native Movie_GetHandle(sMovieName[]);
native Movie_Play(hMovie);
// @param nVolumeLevel (0 - 100)
native Movie_PlayEx(hMovie, nVolumeLevel);
native Movie_Stop();

//═══════════════════════════════════════════════════════════════ Particles / Effects

native Particle_Find(sEntityName[]);
native Particle_Start(hParticle);
native Particle_Stop(hParticle);

// sExplosionName comes from the explosion csv
native FX_Explosion_Find(sExplosionName[]);
native FX_Explosion(hExplosion, hEntity);
native FX_StompRing(hEntity, fAmplitude, fSpeed);

//═══════════════════════════════════════════════════════════════ Single Player

native Checkpoint_Save();
// Saves the checkpoint at a sphere entity
native Checkpoint_Save2(hSphere);

native Game_BeginCutScene(sTitle[]);
native Game_EndCutScene();
// @param sGoToLevel[] ("next" or "restart")
native Game_WinLevel(sGoToLevel[]);
native Game_DoPauseMode();

native Misc_GetDifficulty();
// One value shared by every script in the level
native Misc_SetValue(nValue);
native Misc_GetValue();

//═══════════════════════════════════════════════════════════════ Barter

native Barter_MoveToPoint(sPointName[]);
native Barter_Remove(bFadeMusic);
// @param nMusicRadius / nSpeechRadius Whole numbers, NOT f32
native Barter_AttractRadii(nWhichTable, nMusicRadius, nSpeechRadius);

//═══════════════════════════════════════════════════════════════ AlarmNet / SpawnNet

native E_AlarmNetFind(sAlarmNetName[]);
// @param hBotToAttack Usually the player. Leave as 0 for no attack target
native E_TurnOnAlarmNet(hAlarmNet, hBotToAttack);
native E_TurnOffAlarmNet(hAlarmNet);
native E_IsAlarmNetOn(hAlarmNet);

// Spawn Nets ARE NOT entities
native E_SpawnNetFind(sSpawnNetName[]);
// Engine parameter check expects 2, only hSpawnNet is used
native E_GetSpawnNetDefCon(hSpawnNet, nUnused = 0);
native E_SetSpawnNetDefCon(hSpawnNet, nDefConLevel);

//═══════════════════════════════════════════════════════════════ Mesh Entity

native ME_Acquire();
// Does nothing in the engine
native ME_Release(hMeshEntity);
native ME_Find(sMeshEntityName[]);
native ME_IsValid(hMeshEntity);
native ME_AddToWorld(hMeshEntity);
native ME_RemoveFromWorld(hMeshEntity);

// @param hMesh From MeshRes_Load
native ME_Init1(hMeshEntity, hMesh);
native ME_Init2(hMeshEntity, hMesh, sMtxName[]);
native ME_AnimSelect(hMeshEntity, nAnimIdx);
native ME_SetAnimSpeed(hMeshEntity, fAnimSpeed);
native ME_GetAnimSpeed(hMeshEntity);
native ME_SetAnimClamp(hMeshEntity, bIsAnimClamped);
native ME_EnableAnim(hMeshEntity, bIsEnabled);
// Returns f32 (0.0 - 1.0)
native ME_GetUnitAnimPos(hMeshEntity);
// Returns f32 in seconds
native ME_GetAnimPos(hMeshEntity);
native ME_SetUnitAnimPos(hMeshEntity, fUnitAnimPos);
native ME_SetAnimPos(hMeshEntity, fAnimPos);
// Remain awake when player is away from Entity's cell
native ME_SetAlwaysWork(hMeshEntity, bIsAlwaysWork);

//═══════════════════════════════════════════════════════════════ Mesh Actor

native MeshActor_Acquire();
native MeshActor_Release(hActor);
native MeshActor_IsValid(hActor);
native MeshActor_Init(hActor, hMeshEntity, vecPos, quatPos);
native MeshActor_Activate(hActor);
native MeshActor_Deactivat(hActor);
native MeshActor_SetPosObj(hActor, vecPos);
native MeshActor_SetQuatObj(hActor, quatPos) = MeshActor_SetQuatOb;

//═══════════════════════════════════════════════════════════════ Bot Actor

native BotActor_Acquire();
native BotActor_Release(hBotActor);
native BotActor_IsValid(hBotActor);
native BotActor_Init1(hBotActor, hBot, vecPos, quatPos);
native BotActor_Init2(hBotActor, hBot, hAnimInst, nAnimSlot);
native BotActor_Activate(hBotActor);
native BotActor_Deactivate(hBotActor);
native BotActor_SetPosObj(hBotActor, vecPos);
native BotActor_SetQuatObj(hBotActor, quatPos);
native BotActor_SetAnimMult(hBotActor, fAnimMult) = BotActor_SetAnimMul;

//═══════════════════════════════════════════════════════════════ Camera

// @param fHalfFOV In degrees
native Cam_Init(vecPos, quatPos, fHalfFOV);
native Cam_Activate();
native Cam_Deactivate();
native Cam_Shake(fIntensity, fDuration);

native CamAnim_GetHandle(sCamName[]);
native CamAnim_Start(hCamera);
native CamAnim_StartEx(hCamera, bIsLetterboxed);
native CamAnim_StartEx2(hCamera, bIsLetterboxed, bIsAIDisabled);
native CamAnim_End();

//═══════════════════════════════════════════════════════════════ Tacks

native Tack_Find(hEntity, sTackName[]);

// Returns f32
native Tack_GetHealth(hTack);
native Tack_SetHealth(hTack, fHealth);

native Tack_SetArmorProf(hTack, sArmorProfile[]);

native Tack_Enable(hTack, bIsEnabled);
native Tack_Remove(hTack);
native Tack_ToEntityStat(hTack, hEntity);
native Tack_ToEntityDyn(hTack, hEntity);
native Tack_ToPos(hTack, fX, fY, fZ);
native Tack_SetRange(hTack, fMin, fMax);

native Tack_IsEnabled(hTack);
// Returns whole numbers
native Tack_GetRangeMin(hTack);
native Tack_GetRangeMax(hTack);
native Tack_GetSnapped2Me(hTack);

native Tack_GetPhysEntity(hTack);

//═══════════════════════════════════════════════════════════════ Physics

native Phys_Reset(hEntity, bKickstartNet);
native Phys_Freeze(hEntity, bFreeze);
native Phys_Kickstart(hEntity);
native Phys_Sleep(hEntity);
// Engine parameter check expects 1 for these three, but the value is read
native Phys_SetDampening(hEntity, fDampening);
native Phys_SetPrimeSecs(hEntity, fPrimeSecs);
native Phys_SetGravity(hEntity, fGravity);

native Phys_IsFrozen(hEntity);
native Phys_IsSleeping(hEntity);
// Return f32
native Phys_GetDampening(hEntity);
native Phys_GetPrimeSecs(hEntity);
native Phys_GetGravity(hEntity);

native Phys_GetTackCount(hEntity) = Pnys_GetTackCount;
native Phys_GetTack(hEntity, nTackIdx);

//═══════════════════════════════════════════════════════════════ Debris
native Deb_RumbleShake(hEntity, bEnableRumbleShake);
native Deb_GetRumbleShake(hEntity);
native Deb_SetAutoShake(hEntity, fAutoShakeSecondsMin, fAutoShakeSecondsMax);
native Deb_Shake(hEntity, fIntensity);

//═══════════════════════════════════════════════════════════════ Obsolete
// Functions that once existed but became deprecated, keeping here for legacy reasons
// Not registered by the engine (a script that calls one crashes the game there) or registered but do nothing

//native DE_StartDestruct(...);
//native E_TurnOnSpawnNet();           // Registered but does nothing
//native E_TurnOffSpawnNet();          // Registered but does nothing
//native GB_GetNumGIs(...);            // Goodie Bag functions
//native GB_GetProb(...);
//native GB_SetProb(...);
//native GB_GetGoodieType(...);
//native GB_SetGoodieType(...);
//native GB_GetGoodieQuant1(...);
//native GB_SetGoodieQuant1(...);
//native GB_GetGoodieQuant2(...);
//native GB_SetGoodieQuant2(...);
//native GB_GetGoodieProb(...);
//native GB_SetGoodieProb(...);
//native CamActor_Acquire(...);        // CamActor is never set up by the engine
//native CamActor_Release(...);
//native CamActor_IsValid(...);
//native CamActor_Init(...);
//native CamActor_Activate(...);
//native CamActor_Deactivate(...);
//native CamActor_SetPosObj(...);
//native CamActor_SetQuatObj(...);
//native Barter_SetAttract(...);       // Use Barter_AttractRadii

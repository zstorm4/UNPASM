/*
    Script events. Get an event number with event_TranslateName("name"), then
    event_SetNotify(nEvent) to receive it in OnEvent(this, nWhichEvent, nEventData1, nEventData2, nEventData3).
    The event name must also be listed in the level csv "events" table.

    Event        nEventData1                  nEventData2           nEventData3
    "tripwire"   TRIPWIRE_ENTER/EXIT/INSIDE   tripwire entity       entity that tripped it
    "switch"     0                            switch entity         entity that used it
    "destruct"   0                            destroyed entity      0
    "ai"         EVENTDATA1_GOAL_COMPLETE     bot                   0 or 1
                 EVENTDATA1_ATTACK_INIT       bot                   enemy
                 EVENTDATA1_NO_ATTACKERS      0                     player index
    "etimer"     hETimer                      times it has fired    0
    "talk"       0 (start) / bot (end)        bot (start) / 0       0 (start) / 1 (end)
    "BotDie"     0                            bot                   0
    "possess"    player index                 bot                   1 entered / 0 left
    "vehicle"    player index                 vehicle               1 entered / 0 left
    "alarm"      alarm net                    1 on / 0 off          intruder
    "action"     entity                       entity that used it   0
    "movie"      movie handle                 0                     0
*/

#if defined _events_included
	#endinput
#endif
#define _events_included

native event_TranslateName(sEventName[]);
native event_SetNotify(nEvent);
native event_StopNotify(nEvent);
native event_Trigger(nEvent, nEventData1, nEventData2, nEventData3);

// Work() is called every frame while enabled
native event_SetWork(bIsEnabled);
// Skip Work() for fTime seconds
native event_DelayWork(fTime);

native event_DevPrintNum(nInt);
native event_DevPrintStr(szString[]);
native event_DevPrintFloat(fFloat);

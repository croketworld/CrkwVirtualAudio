
/*++

Copyright (c) Microsoft Corporation All Rights Reserved
Modified by CroketWorld in 2026 for CrkwVirtualAudio. Licensed under the MS-PL.

Module Name:

    speakertopo.h

Abstract:

    Declaration of topology miniport for the speaker (internal).
--*/

#ifndef _CRKWVIRTUALAUDIO_SPEAKERTOPO_H_
#define _CRKWVIRTUALAUDIO_SPEAKERTOPO_H_

NTSTATUS PropertyHandler_SpeakerTopoFilter(_In_ PPCPROPERTY_REQUEST PropertyRequest);

#endif // _CRKWVIRTUALAUDIO_SPEAKERTOPO_H_

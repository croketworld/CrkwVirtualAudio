
/*++

Copyright (c) Microsoft Corporation All Rights Reserved
Modified by CroketWorld in 2026 for CrkwVirtualAudio. Licensed under the MS-PL.

Module Name:

    microphonetopo.h

Abstract:

    Declaration of topology miniport for the microphone (internal).
--*/

#ifndef _CRKWVIRTUALAUDIO_MICROPHONETOPO_H_
#define _CRKWVIRTUALAUDIO_MICROPHONETOPO_H_

NTSTATUS PropertyHandler_MicrophoneTopoFilter(_In_ PPCPROPERTY_REQUEST PropertyRequest);

#endif // _CRKWVIRTUALAUDIO_MICROPHONETOPO_H_

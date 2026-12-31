/*++

Copyright (c) Microsoft Corporation All Rights Reserved
Modified by CroketWorld in 2026 for CrkwVirtualAudio. Licensed under the MS-PL.

Module Name:

    kshelper.h

Abstract:

    Helper functions for CrkwVirtualAudio
--*/
#ifndef _CRKWVIRTUALAUDIO_KSHELPER_H_
#define _CRKWVIRTUALAUDIO_KSHELPER_H_

#include <portcls.h>
#include <ksdebug.h>

PWAVEFORMATEX
GetWaveFormatEx
(
    _In_  PKSDATAFORMAT           pDataFormat
);

NTSTATUS
ValidatePropertyParams
(
    _In_ PPCPROPERTY_REQUEST      PropertyRequest,
    _In_ ULONG                    cbValueSize,
    _In_ ULONG                    cbInstanceSize = 0
);

NTSTATUS
PropertyHandler_BasicSupport
(
    _In_  PPCPROPERTY_REQUEST     PropertyRequest,
    _In_  ULONG                   Flags,
    _In_  DWORD                   PropTypeSetId
);

#endif  // _CRKWVIRTUALAUDIO_KSHELPER_H_

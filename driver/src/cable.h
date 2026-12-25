/*++

Copyright (c) 2026 CroketWorld. Licensed under the MS-PL.

Module Name:

    cable.h

Abstract:

    The cable of the driver: one CableBuffer protected by a spin lock.
    Lock order: stream position lock first, cable lock second.

--*/

#ifndef _CRKWVIRTUALAUDIO_CABLE_H_
#define _CRKWVIRTUALAUDIO_CABLE_H_

// Called once from DriverEntry, before any stream exists.
VOID CableInitialize();

_IRQL_requires_max_(DISPATCH_LEVEL)
VOID CableWriterStart();

_IRQL_requires_max_(DISPATCH_LEVEL)
VOID CableWriterStop();

_IRQL_requires_max_(DISPATCH_LEVEL)
VOID CableReaderStart();

_IRQL_requires_max_(DISPATCH_LEVEL)
VOID CableReaderStop();

// With Source NULL it writes silence.
_IRQL_requires_max_(DISPATCH_LEVEL)
VOID CableWrite(_In_reads_bytes_opt_(Size) const BYTE *Source, _In_ ULONG Size);

_IRQL_requires_max_(DISPATCH_LEVEL)
VOID CableRead(_Out_writes_bytes_all_(Size) BYTE *Destination, _In_ ULONG Size);

#endif // _CRKWVIRTUALAUDIO_CABLE_H_

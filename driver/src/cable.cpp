/*++

Copyright (c) 2026 CroketWorld. Licensed under the MS-PL.

Module Name:

    cable.cpp

Abstract:

    Kernel side of the cable. Everything here runs at up to DISPATCH_LEVEL, so
    code and data are non-paged. The storage is part of the driver image data,
    which is never executable.

--*/

#include "definitions.h"
#include "cable.h"
#include "cablebuffer.h"

// PCM, 48 kHz, 16 bits, stereo: 192 bytes per millisecond.
#define CABLE_FRAME_SIZE        4
#define CABLE_BYTES_PER_MS      192
#define CABLE_CAPACITY          (500 * CABLE_BYTES_PER_MS)
#define CABLE_LATENCY           (20 * CABLE_BYTES_PER_MS)

static UCHAR        g_CableStorage[CABLE_CAPACITY];
static CableBuffer  g_Cable;
static KSPIN_LOCK   g_CableLock;

#pragma code_seg()

VOID CableInitialize()
{
    KeInitializeSpinLock(&g_CableLock);
    g_Cable.Initialize(g_CableStorage, CABLE_CAPACITY, CABLE_FRAME_SIZE, CABLE_LATENCY);
}

_Use_decl_annotations_
VOID CableWriterStart()
{
    KIRQL oldIrql;
    KeAcquireSpinLock(&g_CableLock, &oldIrql);
    g_Cable.WriterStart();
    KeReleaseSpinLock(&g_CableLock, oldIrql);
}

_Use_decl_annotations_
VOID CableWriterStop()
{
    KIRQL oldIrql;
    KeAcquireSpinLock(&g_CableLock, &oldIrql);
    g_Cable.WriterStop();
    KeReleaseSpinLock(&g_CableLock, oldIrql);
}

_Use_decl_annotations_
VOID CableReaderStart()
{
    KIRQL oldIrql;
    KeAcquireSpinLock(&g_CableLock, &oldIrql);
    g_Cable.ReaderStart();
    KeReleaseSpinLock(&g_CableLock, oldIrql);
}

_Use_decl_annotations_
VOID CableReaderStop()
{
    KIRQL oldIrql;
    KeAcquireSpinLock(&g_CableLock, &oldIrql);
    g_Cable.ReaderStop();
    KeReleaseSpinLock(&g_CableLock, oldIrql);
}

_Use_decl_annotations_
VOID CableWrite(const BYTE *Source, ULONG Size)
{
    KIRQL oldIrql;
    KeAcquireSpinLock(&g_CableLock, &oldIrql);
    g_Cable.Write(Source, Size);
    KeReleaseSpinLock(&g_CableLock, oldIrql);
}

_Use_decl_annotations_
VOID CableRead(BYTE *Destination, ULONG Size)
{
    KIRQL oldIrql;
    KeAcquireSpinLock(&g_CableLock, &oldIrql);
    g_Cable.Read(Destination, Size);
    KeReleaseSpinLock(&g_CableLock, oldIrql);
}

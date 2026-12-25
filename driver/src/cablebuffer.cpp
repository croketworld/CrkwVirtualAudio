/*++

Copyright (c) 2026 CroketWorld. Licensed under the MS-PL.

Module Name:

    cablebuffer.cpp

Abstract:

    Implementation of the circular buffer of the cable. No kernel dependencies.

--*/

#include "cablebuffer.h"
#include <string.h>

static unsigned int Smallest(unsigned int A, unsigned int B)
{
    return A < B ? A : B;
}

static unsigned int Largest(unsigned int A, unsigned int B)
{
    return A > B ? A : B;
}

void CableBuffer::Initialize(unsigned char *Storage, unsigned int Capacity, unsigned int FrameSize, unsigned int Latency)
{
    m_Storage = Storage;
    m_FrameSize = FrameSize;
    m_Capacity = WholeFrames(Capacity);
    m_Latency = WholeFrames(Latency);
    m_LargestWrite = 0;
    m_WriterActive = false;
    m_ReaderActive = false;
    Clear();
}

void CableBuffer::Clear()
{
    m_ReadOffset = 0;
    m_Count = 0;
    m_Filling = true;
}

void CableBuffer::Discard(unsigned int Size)
{
    m_ReadOffset = (m_ReadOffset + Size) % m_Capacity;
    m_Count -= Size;
}

void CableBuffer::WriterStart()
{
    m_WriterActive = true;
    m_LargestWrite = 0;
}

void CableBuffer::WriterStop()
{
    // What is left is still delivered: the end of a sound must not be cut off.
    m_WriterActive = false;
}

void CableBuffer::ReaderStart()
{
    // The microphone never returns sound from before it was opened.
    Clear();
    m_ReaderActive = true;
}

void CableBuffer::ReaderStop()
{
    m_ReaderActive = false;
    Clear();
}

void CableBuffer::Write(const void *Source, unsigned int Size)
{
    if (!m_ReaderActive)
    {
        return;
    }

    const unsigned char *source = static_cast<const unsigned char *>(Source);

    Size = WholeFrames(Size);
    if (Size > m_Capacity)
    {
        if (source != nullptr)
        {
            source += Size - m_Capacity;
        }
        Size = m_Capacity;
    }
    if (Size == 0)
    {
        return;
    }

    m_LargestWrite = Largest(m_LargestWrite, Size);

    unsigned int room = m_Capacity - m_Count;
    if (Size > room)
    {
        Discard(Size - room);
    }

    unsigned int offset = (m_ReadOffset + m_Count) % m_Capacity;
    unsigned int first = Smallest(Size, m_Capacity - offset);
    if (source != nullptr)
    {
        memcpy(m_Storage + offset, source, first);
        memcpy(m_Storage, source + first, Size - first);
    }
    else
    {
        memset(m_Storage + offset, 0, first);
        memset(m_Storage, 0, Size - first);
    }

    m_Count += Size;
}

unsigned int CableBuffer::Read(void *Destination, unsigned int Size)
{
    unsigned char *destination = static_cast<unsigned char *>(Destination);
    unsigned int   wanted = WholeFrames(Size);
    unsigned int   copied = 0;

    // memcpy does not accept a null pointer, not even for zero bytes.
    if (Size == 0)
    {
        return 0;
    }

    if (m_WriterActive)
    {
        // Both ends move in steps that do not coincide. The reserve covers the larger one.
        unsigned int reserve = Smallest(Largest(m_Latency, m_LargestWrite), WholeFrames(m_Capacity / 4));
        unsigned int enough = Smallest(wanted + reserve, m_Capacity);

        if (m_Filling && m_Count >= enough)
        {
            m_Filling = false;
        }

        // Too much in reserve would only be delay: skip to the most recent audio.
        if (!m_Filling && m_Count > enough + 2 * reserve)
        {
            Discard(m_Count - enough);
        }
    }

    if (!m_WriterActive || !m_Filling)
    {
        copied = Smallest(wanted, m_Count);

        unsigned int first = Smallest(copied, m_Capacity - m_ReadOffset);
        memcpy(destination, m_Storage + m_ReadOffset, first);
        memcpy(destination + first, m_Storage, copied - first);
        Discard(copied);

        if (copied < wanted || m_Count == 0)
        {
            m_Filling = copied < wanted || !m_WriterActive;
        }
    }

    memset(destination + copied, 0, Size - copied);
    return copied;
}

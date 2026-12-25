/*++

Copyright (c) 2026 CroketWorld. Licensed under the MS-PL.

Module Name:

    cablebuffer.h

Abstract:

    Circular buffer that joins the render endpoint (writer) to the capture
    endpoint (reader). It has no kernel dependencies, so it is also compiled
    and tested in user mode.

    It does not lock: the caller must serialise every call.

--*/

#ifndef _CRKWVIRTUALAUDIO_CABLEBUFFER_H_
#define _CRKWVIRTUALAUDIO_CABLEBUFFER_H_

class CableBuffer
{
public:
    // Storage must be a multiple of FrameSize. Latency is how much audio is kept in
    // reserve so that the writer and the reader need not run at the same instant.
    void Initialize(unsigned char *Storage, unsigned int Capacity, unsigned int FrameSize, unsigned int Latency);

    void WriterStart();
    void WriterStop();
    void ReaderStart();
    void ReaderStop();

    // Adds audio. With Source null it adds silence. Without a reader it does nothing.
    // When there is no room the oldest audio is lost.
    void Write(const void *Source, unsigned int Size);

    // Always fills the whole destination, with silence where there is no audio.
    // Returns the number of bytes that came from the writer.
    unsigned int Read(void *Destination, unsigned int Size);

    unsigned int Available() const { return m_Count; }

private:
    void Clear();
    void Discard(unsigned int Size);
    unsigned int WholeFrames(unsigned int Size) const { return Size - Size % m_FrameSize; }

    unsigned char  *m_Storage;
    unsigned int    m_Capacity;
    unsigned int    m_FrameSize;
    unsigned int    m_Latency;
    unsigned int    m_ReadOffset;
    unsigned int    m_Count;
    unsigned int    m_LargestWrite;     // Since the writer started.
    bool            m_WriterActive;
    bool            m_ReaderActive;
    bool            m_Filling;          // The reader waits until there is enough reserve.
};

#endif // _CRKWVIRTUALAUDIO_CABLEBUFFER_H_
